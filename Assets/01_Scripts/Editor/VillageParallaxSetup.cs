using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Imports the 3 seamless 1920x1080 parallax PNGs with exact URP settings (U=Repeat, V=Clamp,
/// AlphaIsTransparency on transparent layers, URP/Unlit Opaque & Transparent materials) and installs
/// the 3-layer VillageParallaxBackdrop into both Level 1 scenes (Pueblo_01_Blockout & Pueblo_Online).
/// </summary>
[InitializeOnLoad]
public static class VillageParallaxSetup
{
    const string TexDir = "Assets/04_Textures/Parallax/";
    const string MatDir = "Assets/03_Materials/Parallax/";
    const string AutoRunKey = "BIK_VillageParallaxInstalled_v1";

    static readonly string[] Scenes =
    {
        "Assets/00_Scenes/Pueblo_01_Blockout.unity",
        "Assets/00_Scenes/Pueblo_Online.unity"
    };

    static readonly string[] ObsoleteBackdropNames =
    {
        "Colina lejana",
        "Montana distante",
        "Colina camino real"
    };

    static VillageParallaxSetup()
    {
        if (Application.isBatchMode) return;
        if (EditorPrefs.GetBool(AutoRunKey, false)) return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (EditorPrefs.GetBool(AutoRunKey, false)) return;
            if (!File.Exists(TexDir + "Parallax_01_Sky.png")) return;
            EditorPrefs.SetBool(AutoRunKey, true);
            InstallParallax();
        };
    }

    [MenuItem("Battle in Kingdoms/Nivel 1/Instalar fondo parallax panorámico (3 capas)")]
    public static void InstallParallax()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Sal de Play Mode antes de instalar el fondo parallax del Nivel 1.");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var texSky = ConfigureTexture(TexDir + "Parallax_01_Sky.png", transparent: false);
        var texFar = ConfigureTexture(TexDir + "Parallax_02_FarMountains.png", transparent: true);
        var texMid = ConfigureTexture(TexDir + "Parallax_03_MidgroundForest.png", transparent: true);

        if (!texSky || !texFar || !texMid)
        {
            Debug.LogError("Faltan las texturas Parallax_01..03 en " + TexDir);
            return;
        }

        Directory.CreateDirectory(MatDir);
        var matSky = CreateOrUpdateUnlitMaterial(MatDir + "Mat_Parallax_01_Sky.mat", texSky, transparent: false, renderQueue: 2000);
        var matFar = CreateOrUpdateUnlitMaterial(MatDir + "Mat_Parallax_02_FarMountains.mat", texFar, transparent: true, renderQueue: 2990);
        var matMid = CreateOrUpdateUnlitMaterial(MatDir + "Mat_Parallax_03_MidgroundForest.mat", texMid, transparent: true, renderQueue: 2995);

        string activeScene = EditorSceneManager.GetActiveScene().path;
        try
        {
            foreach (var scenePath in Scenes)
            {
                if (!File.Exists(scenePath))
                {
                    Debug.LogWarning("Escena no encontrada: " + scenePath);
                    continue;
                }
                ApplyToScene(scenePath, matSky, matFar, matMid);
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(activeScene) && File.Exists(activeScene))
                EditorSceneManager.OpenScene(activeScene, OpenSceneMode.Single);
        }

        EditorPrefs.SetBool(AutoRunKey, true);
        AssetDatabase.SaveAssets();
        Debug.Log("VILLAGE_PARALLAX_PASS: Fondo panorámico de 3 capas instalado en Pueblo_01_Blockout y Pueblo_Online.");
    }

    static Texture2D ConfigureTexture(string assetPath, bool transparent)
    {
        if (!File.Exists(assetPath))
        {
            Debug.LogError("No se encontró textura parallax: " + assetPath);
            return null;
        }

        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;

            // Per-axis wrap: U = Repeat (seamless 240m horizontal scroll), V = Clamp (zero top/bottom bleed)
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.wrapModeW = TextureWrapMode.Clamp;

            importer.alphaSource = transparent ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = transparent;

            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    static Material CreateOrUpdateUnlitMaterial(string matPath, Texture2D tex, bool transparent, int renderQueue)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (shader && mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);

        if (transparent)
        {
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
        }
        else
        {
            mat.SetFloat("_Surface", 0f); // Opaque
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Opaque");
        }

        mat.renderQueue = renderQueue;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void ApplyToScene(string scenePath, Material matSky, Material matFar, Material matMid)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // 1. Hide obsolete distant primitive green spheres blocking the parallax horizon (without touching archer perches!)
        int hiddenCount = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (!tr) continue;
                foreach (var targetName in ObsoleteBackdropNames)
                {
                    if (tr.name.Equals(targetName, StringComparison.OrdinalIgnoreCase) && tr.position.z > 14f)
                    {
                        if (tr.gameObject.activeSelf)
                        {
                            tr.gameObject.SetActive(false);
                            hiddenCount++;
                        }
                        break;
                    }
                }
            }
        }

        // 2. Tune Level 1 camera background color & far clip plane to complement the starry night parallax
        var game = UnityEngine.Object.FindAnyObjectByType<VillageGame>();
        var cam = game && game.view ? game.view : Camera.main;
        if (cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.13f, 0.25f, 1f);
            if (cam.farClipPlane < 200f) cam.farClipPlane = 250f;
            EditorUtility.SetDirty(cam);
        }

        // 3. Create or update the 3-layer VillageParallaxBackdrop object
        var existing = UnityEngine.Object.FindAnyObjectByType<VillageParallaxBackdrop>(FindObjectsInactive.Include);
        GameObject host = existing ? existing.gameObject : new GameObject("Fondo Parallax · 3 Capas");
        host.SetActive(true);
        var backdrop = host.GetComponent<VillageParallaxBackdrop>() ?? host.AddComponent<VillageParallaxBackdrop>();
        backdrop.targetCamera = cam;
        backdrop.referenceCameraY = 5.8f;

        // Exact perspective-fitted heights for FOV=34, cam Z=-22..-26, pitch=6 deg down:
        // Keeps 1920x1080 (16:9) aspect ratio unstretched with 2.6x horizontal tiling & zero top/bottom gaps.
        backdrop.layers = new[]
        {
            new VillageParallaxBackdrop.LayerConfig
            {
                name = "Capa_01_CieloEstrellado",
                material = matSky,
                depthZ = 55f,
                parallaxX = 0.05f,
                followY = 0.12f,
                baseY = 11.5f,
                height = 58f,
                horizontalTiles = 2.6f,
                aspect = 16f / 9f,
                tint = Color.white
            },
            new VillageParallaxBackdrop.LayerConfig
            {
                name = "Capa_02_MontanasLejanas",
                material = matFar,
                depthZ = 36f,
                parallaxX = 0.20f,
                followY = 0.22f,
                baseY = 10.5f,
                height = 44f,
                horizontalTiles = 2.6f,
                aspect = 16f / 9f,
                tint = Color.white
            },
            new VillageParallaxBackdrop.LayerConfig
            {
                name = "Capa_03_BosqueIntermedio",
                material = matMid,
                depthZ = 20f,
                parallaxX = 0.45f,
                followY = 0.34f,
                baseY = 8.8f,
                height = 34f,
                horizontalTiles = 2.6f,
                aspect = 16f / 9f,
                tint = Color.white
            }
        };

        backdrop.RebuildLayers();
        EditorUtility.SetDirty(backdrop);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"{Path.GetFileName(scenePath)}: Parallax 3 capas aplicado (Z=+55/+36/+20), {hiddenCount} colinas primitivas ocultadas.");
    }
}
