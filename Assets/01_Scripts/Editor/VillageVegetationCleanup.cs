using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class VillageVegetationCleanup
{
    static readonly string[] TargetScenes =
    {
        "Assets/00_Scenes/Pueblo_01_Blockout.unity",
        "Assets/00_Scenes/Pueblo_Online.unity",
    };

    const string NatureRoot = "Assets/07_Models/NaturalezaModular/Prefabs/";
    const string GeneratedRootName = "Vegetación 3D · Nivel 1";

    // Primitive Unity placeholder props to remove (sheep, sphere bushes, stick flowers, oval pebbles, capsule clouds, etc.)
    static readonly HashSet<string> ExactRemoveNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Arbusto",
        "Oveja / cuerpo",
        "Oveja / cabeza",
        "Pata oveja",
        "Flor",
        "Tallo flor",
        "Piedra",
        "Nube",
        "Hortaliza",
        "Surco huerto",
    };

    [MenuItem("Battle in Kingdoms/Nivel 1/Limpiar primitivos y poblar vegetación 3D")]
    public static void CleanAndPopulateLevel1()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Sal de Play Mode antes de limpiar y poblar la vegetación del Nivel 1.");
            return;
        }

        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();

        var bushPrefabs = LoadPrefabs(NatureRoot + "Vegetacion/", "Clump2", "Clump3", "Clump4", "Clump5", "Clump6", "GrassClump1");
        var treePrefabs = LoadPrefabs(NatureRoot + "Arboles/", "TreeV1", "TreeV2", "TreeV3", "TreeD1", "TreeD2", "TreeO1", "TreeO2");

        if (bushPrefabs.Length == 0 && treePrefabs.Length == 0)
        {
            Debug.LogError("No se encontraron prefabs en " + NatureRoot);
            return;
        }

        string activeScene = EditorSceneManager.GetActiveScene().path;
        try
        {
            foreach (string scenePath in TargetScenes)
            {
                if (!File.Exists(scenePath))
                {
                    Debug.LogWarning("Escena no encontrada: " + scenePath);
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int removed = 0;
                int placed = 0;

                // Remove previous generated vegetation folder for clean idempotent rebuild
                var prevRoot = GameObject.Find(GeneratedRootName);
                if (prevRoot) UnityEngine.Object.DestroyImmediate(prevRoot);

                var vegRoot = new GameObject(GeneratedRootName).transform;

                // 1) Scan and remove unnecessary primitive Unity placeholders (never touching gameplay scripts/colliders!)
                var allObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var toDelete = new List<GameObject>();

                foreach (var go in allObjects)
                {
                    if (!go || !go.scene.IsValid()) continue;
                    string n = go.name.Trim();
                    bool match = ExactRemoveNames.Contains(n)
                              || n.StartsWith("Oveja", StringComparison.OrdinalIgnoreCase)
                              || n.StartsWith("Arbusto", StringComparison.OrdinalIgnoreCase)
                              || n.StartsWith("Pata oveja", StringComparison.OrdinalIgnoreCase);

                    if (!match) continue;
                    if (HasGameplayComponent(go)) continue;
                    toDelete.Add(go);
                }

                foreach (var go in toDelete)
                {
                    if (go)
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                        removed++;
                    }
                }

                var rng = new System.Random(2026);

                // 2) Tasteful, sparse 3D background vegetation ONLY behind/around the burned houses (Z >= +4.8..+12.5)!
                // ZERO rocks, ZERO flowers on the road, ZERO foreground props blocking the playable lane (Z = 0).
                for (float x = 2f; x <= 228f; x += 10.5f)
                {
                    // Subtle bush/grass clump tucked back alongside the burned houses (Z = +4.8..+6.8)
                    if (bushPrefabs.Length > 0 && rng.NextDouble() < 0.72)
                    {
                        float bx = x + RandRange(rng, -1.8f, 1.8f);
                        float bz = RandRange(rng, 4.8f, 6.8f);
                        PlaceDecor(bushPrefabs[rng.Next(bushPrefabs.Length)], vegRoot, $"Arbusto fondo {x:F0}",
                            new Vector3(bx, -0.05f, bz), RandRange(rng, 1.05f, 1.45f), RandRange(rng, 0f, 360f));
                        placed++;
                    }

                    // Occasional 3D background tree framing behind the houses & forest backdrop (Z = +8.5..+13.5)
                    if (treePrefabs.Length > 0 && ((int)x % 18 == 0 || (x >= 135f && rng.NextDouble() < 0.45)))
                    {
                        float tx = x + RandRange(rng, -2.5f, 2.5f);
                        float tz = RandRange(rng, 8.8f, 13.5f);
                        PlaceDecor(treePrefabs[rng.Next(treePrefabs.Length)], vegRoot, $"Árbol fondo {x:F0}",
                            new Vector3(tx, -0.15f, tz), RandRange(rng, 1.25f, 1.75f), RandRange(rng, 0f, 360f));
                        placed++;
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log($"NIVEL1_VEGETACION_PASS {scenePath}: eliminados={removed} primitivos innecesarios, colocados={placed} elementos discretos solo en el fondo (Z >= 4.8).");
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(activeScene) && File.Exists(activeScene))
                EditorSceneManager.OpenScene(activeScene, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
    }

    static GameObject[] LoadPrefabs(string folder, params string[] names)
    {
        var list = new List<GameObject>();
        foreach (string n in names)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(folder + n + ".prefab");
            if (p) list.Add(p);
        }
        return list.ToArray();
    }

    static bool HasGameplayComponent(GameObject go)
    {
        foreach (var comp in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (comp) return true;
        string n = go.name;
        if (n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("Plataforma", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("Suelo", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("Puente", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    static Vector3 PushOutOfHeroLane(Vector3 pos, float minAbsZ)
    {
        if (Mathf.Abs(pos.z) < minAbsZ)
            pos.z = pos.z < 0f ? -minAbsZ : minAbsZ;
        return pos;
    }

    static float FindGroundY(float x, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(x, 6f, 0f), Vector3.down, out RaycastHit hit, 12f))
        {
            if (hit.point.y >= -0.6f && hit.point.y <= 3.5f)
                return hit.point.y;
        }
        return Mathf.Clamp(fallbackY, -0.1f, 0.2f);
    }

    static void PlaceDecor(GameObject prefab, Transform parent, string label, Vector3 bottomPos, float uniformScale, float yaw)
    {
        if (!prefab) return;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = label;
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        inst.transform.localScale = Vector3.one * uniformScale;

        foreach (var c in inst.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(c);

        var renderers = inst.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            inst.transform.position = bottomPos - new Vector3(b.center.x, b.min.y, b.center.z);
        }
        else
        {
            inst.transform.position = bottomPos;
        }
    }

    static float RandRange(System.Random rng, float min, float max)
        => min + (float)rng.NextDouble() * (max - min);
}
