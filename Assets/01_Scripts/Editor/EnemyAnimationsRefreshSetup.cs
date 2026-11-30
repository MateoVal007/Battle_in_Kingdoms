using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Valeriano.CharacterPreview;

// One-click & one-shot auto-safe refresher ensuring ALL 4 upgraded enemies (Goblin, Enemy1, Bomber + BomberEnemy1, Archer)
// have exact loop flags, bound AnimatorControllers, clean URP materials, and updated Resources prefabs shared by BOTH Level 1 & Level 2!
[InitializeOnLoad]
public static class EnemyAnimationsRefreshSetup
{
    const string PrefabRes = "Assets/02_Prefabs/Resources/";
    const string AutoRunKey = "BIK_EnemiesAnimRefresh_DaggerV7";

    static EnemyAnimationsRefreshSetup()
    {
        if (Application.isBatchMode) return;
        if (EditorPrefs.GetBool(AutoRunKey, false)) return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (EditorPrefs.GetBool(AutoRunKey, false)) return;
            EditorPrefs.SetBool(AutoRunKey, true);
            RefreshAllFourEnemies();
        };
    }

    [MenuItem("Battle in Kingdoms/Actualizar animaciones de los 4 enemigos (Nivel 1 y 2)")]
    public static void RefreshAllFourEnemies()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Sal de Play Mode antes de actualizar las animaciones de los enemigos.");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 1. Goblin (Duende -> Level 1 & Level 2 via VillageGoblinVisual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/Goblin/Goblin_Animado.fbx",
            "Assets/05_Characters/Goblin/Goblin.controller",
            n => n.EndsWith("GoblinIdle", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("GoblinWalk", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "GoblinIdle"), ("Walk", "GoblinWalk"), ("Attack", "GoblinAttack"), ("Hit", "GoblinHit"), ("Fall", "GoblinFall") });

        // 2. Enemy1 (Primer enemigo con maza · malla hermética 1-componente -> Level 1 & Level 2 via VillageEnemy1Visual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/Enemy1/Enemy1_Animado.fbx",
            "Assets/05_Characters/Enemy1/Enemy1.controller",
            n => n.EndsWith("Idle", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("Walk", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "Idle"), ("Walk", "Walk"), ("Attack", "Attack"), ("Hit", "Hit"), ("Fall", "Fall") });

        // 3. Bomber (La bombera -> Level 1 & Level 2 via VillageBomberVisual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/Bomber/Bomber_Animado.fbx",
            "Assets/05_Characters/Bomber/Bomber.controller",
            n => n.EndsWith("BomberIdle", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("BomberWalk", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("BomberWalkBack", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "BomberIdle"), ("Walk", "BomberWalk"), ("WalkBack", "BomberWalkBack"), ("Attack", "BomberAttack"), ("Hit", "BomberHit"), ("Fall", "BomberFall") });

        // 3b. Bomber_Enemy1 (Variante bomber -> Level 1 & Level 2 via VillageBomber1Visual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/BomberEnemy1/Bomber_Enemy1.fbx",
            "Assets/05_Characters/BomberEnemy1/BomberEnemy1.controller",
            n => n.EndsWith("BomberIdle", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("BomberWalk", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("BomberWalkBack", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "BomberIdle"), ("Walk", "BomberWalk"), ("WalkBack", "BomberWalkBack"), ("Attack", "BomberAttack"), ("Hit", "BomberHit"), ("Fall", "BomberFall") });

        // 4. Archer (Arquero con ballesta + virote animado -> Level 1 via VillageArcherVisual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/Arquer/Arquer_Reparado.fbx",
            "Assets/05_Characters/Arquer/Arquer.controller",
            n => n.EndsWith("ArquerIdle", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "ArquerIdle"), ("Shoot", "ArquerShoot"), ("Hit", "ArquerHit"), ("Fall", "ArquerFall") });

        // 5. GiantEnemy (Gigante Jefe Nivel 2 con maza unida · malla hermética -> VillageGiantVisual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/GiantEnemy/GiantEnemy_Animado.fbx",
            "Assets/05_Characters/GiantEnemy/GiantEnemy.controller",
            n => n.EndsWith("GiantIdle", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("GiantWalk", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "GiantIdle"), ("Walk", "GiantWalk"), ("Attack", "GiantAttack"), ("Hit", "GiantHit"), ("Fall", "GiantFall") });

        // 6. EnemyDagger (Enemigo de escudo y daga · animaciones renovadas -> Level 1 & Level 2 via VillageDaggerVisual.prefab)
        RefreshEnemyClips(
            "Assets/05_Characters/EnemyDagger/EnemyDagger.fbx",
            "Assets/05_Characters/EnemyDagger/EnemyDagger.controller",
            n => n.EndsWith("DaggerGuard", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("DaggerWalk", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "DaggerGuard"), ("Walk", "DaggerWalk"), ("Throw", "DaggerThrow"), ("ShieldImpact", "DaggerImpact"), ("Hit", "DaggerHit"), ("Fall", "DaggerFall") });

        // Rebuild ALL shared enemy visual prefabs cleanly preserving existing GUIDs & URP materials
        GoblinJogSetup.BuildGoblin();
        RebuildStandardEnemyVisualPrefab("Assets/05_Characters/Enemy1/", "Enemy1_Animado", "Enemy1.controller", "VillageEnemy1Visual", "VillageEnemy1Visual.prefab");
        RebuildStandardEnemyVisualPrefab("Assets/05_Characters/Bomber/", "Bomber_Animado", "Bomber.controller", "Bomber · retirada y lanzamiento", "VillageBomberVisual.prefab");
        RebuildStandardEnemyVisualPrefab("Assets/05_Characters/BomberEnemy1/", "Bomber_Enemy1", "BomberEnemy1.controller", "Bomber_Enemy1 · retirada y lanzamiento", "VillageBomber1Visual.prefab");
        RebuildArcherPrefab();
        RebuildGiantEnemyVisualPrefab();

        EditorPrefs.SetBool(AutoRunKey, true);
        AssetDatabase.SaveAssets();
        Debug.Log("ENEMIES_ANIM_REFRESH_PASS: Enemigo 1, Duende, Bombera (+ variante), Arquero, GiantEnemy y EnemyDagger integrados y sincronizados para Nivel 1 y Nivel 2.");
    }

    static void RefreshEnemyClips(string fbxPath, string controllerPath, Func<string, bool> shouldLoop, (string stateName, string clipName)[] bindings)
    {
        if (!File.Exists(fbxPath))
        {
            Debug.LogWarning("FBX no encontrado: " + fbxPath);
            return;
        }

        WarriorPreviewSetup.ImportGenericAtPath(fbxPath, shouldLoop);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        var sm = controller.layers[0].stateMachine;

        var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .Where(c => c && !c.name.StartsWith("__preview__"))
            .ToArray();

        foreach (var (stateName, clipName) in bindings)
        {
            var clip = clips.FirstOrDefault(c => c.name.Split('|').Last().Equals(clipName, StringComparison.OrdinalIgnoreCase))
                    ?? clips.FirstOrDefault(c => c.name.EndsWith(clipName, StringComparison.OrdinalIgnoreCase));
            if (!clip)
            {
                Debug.LogWarning($"Clip '{clipName}' no encontrado en {fbxPath}");
                continue;
            }

            var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (!st) st = sm.AddState(stateName);
            st.motion = clip;
            st.speed = 1f;
            if (stateName == "Idle") sm.defaultState = st;
            EditorUtility.SetDirty(st);
        }
        EditorUtility.SetDirty(controller);
    }

    static void RebuildStandardEnemyVisualPrefab(string folder, string modelName, string controllerFile, string rootName, string prefabFile)
    {
        string fbxPath = folder + modelName + ".fbx";
        string ctrlPath = folder + controllerFile;
        if (!File.Exists(fbxPath)) return;

        if (File.Exists(folder + "surface.json"))
            GameplayPresentationSetup.SurfacesFor(folder, modelName);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (!source || !controller) return;

        var mat = AssetDatabase.FindAssets("t:Material", new[] { folder.TrimEnd('/') })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            .Select(AssetDatabase.LoadAssetAtPath<Material>)
            .FirstOrDefault(m => m);

        var root = new GameObject(rootName);
        try
        {
            var visual = root.AddComponent<VillageEnemyVisual>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            visual.animator = model.GetComponent<Animator>();
            if (!visual.animator) visual.animator = model.AddComponent<Animator>();
            visual.animator.runtimeAnimatorController = controller;
            visual.animator.applyRootMotion = false;
            visual.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (mat)
            {
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    smr.sharedMaterial = mat;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabRes + prefabFile);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static void RebuildArcherPrefab()
    {
        const string folder = "Assets/05_Characters/Arquer/";
        string fbxPath = folder + "Arquer_Reparado.fbx";
        string ctrlPath = folder + "Arquer.controller";
        if (!File.Exists(fbxPath)) return;

        if (File.Exists(folder + "surface.json"))
            GameplayPresentationSetup.SurfacesFor(folder, "Arquer_Reparado");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (!source || !controller) return;

        var root = new GameObject("Arquero · ballesta reparada");
        try
        {
            var visual = root.AddComponent<VillageArcherVisual>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            visual.animator = model.GetComponent<Animator>();
            if (!visual.animator) visual.animator = model.AddComponent<Animator>();
            visual.animator.runtimeAnimatorController = controller;
            visual.animator.applyRootMotion = false;
            visual.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var chest = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Chest");
            var muzzle = new GameObject("Salida de virote");
            if (chest) muzzle.transform.SetParent(chest, false);
            else muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.position = new Vector3(.102f, .505f, .455f) * (1.9f / .9193041f);
            visual.muzzle = muzzle.transform;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabRes + "VillageArcherVisual.prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [MenuItem("Battle in Kingdoms/Integrar GiantEnemy (Nivel 2)")]
    public static void RebuildGiantEnemyVisualPrefab()
    {
        const string folder = "Assets/05_Characters/GiantEnemy/";
        string fbxPath = folder + "GiantEnemy_Animado.fbx";
        string ctrlPath = folder + "GiantEnemy.controller";
        if (!File.Exists(fbxPath))
        {
            Debug.LogWarning("GiantEnemy_Animado.fbx no encontrado en " + fbxPath);
            return;
        }

        // Ensure clips & controller exist even when invoked standalone
        RefreshEnemyClips(
            fbxPath,
            ctrlPath,
            n => n.EndsWith("GiantIdle", StringComparison.OrdinalIgnoreCase)
              || n.EndsWith("GiantWalk", StringComparison.OrdinalIgnoreCase),
            new[] { ("Idle", "GiantIdle"), ("Walk", "GiantWalk"), ("Attack", "GiantAttack"), ("Hit", "GiantHit"), ("Fall", "GiantFall") });

        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (!source || !controller) return;

        var bodyMat = CreateOrUpdateUrpMat(folder + "GiantEnemy_Mat.mat", folder + "GiantEnemy_Albedo.png", 0.08f, 0.24f);
        var wepMat  = CreateOrUpdateUrpMat(folder + "WeaponGiant_Mat.mat", folder + "WeaponGiant_Albedo.png", 0.55f, 0.45f);

        var root = new GameObject("VillageGiantVisual");
        try
        {
            var visual = root.AddComponent<VillageEnemyVisual>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            visual.animator = model.GetComponent<Animator>();
            if (!visual.animator) visual.animator = model.AddComponent<Animator>();
            visual.animator.runtimeAnimatorController = controller;
            visual.animator.applyRootMotion = false;
            visual.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                bool isWeapon = r.name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0;
                var targetMat = isWeapon ? wepMat : bodyMat;
                if (targetMat) r.sharedMaterial = targetMat;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabRes + "VillageGiantVisual.prefab");
            Debug.Log("GIANT_ENEMY_PREFAB_READY: Assets/02_Prefabs/Resources/VillageGiantVisual.prefab creado con GiantEnemy_Mat + WeaponGiant_Mat.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static Material CreateOrUpdateUrpMat(string matPath, string texPath, float metallic, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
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

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
