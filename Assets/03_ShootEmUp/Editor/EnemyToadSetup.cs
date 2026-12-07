using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.ShootEmUp.Editor
{
    [InitializeOnLoad]
    public static class EnemyToadSetup
    {
        const string Folder = "Assets/05_Characters/EnemyToad/";
        const string TexFolder = Folder + "Textures/";
        const string MatFolder = Folder + "Materials/";
        const string ControllerPath = Folder + "EnemyToad.controller";
        const string PrefabFolder = "Assets/02_Prefabs/Resources/";
        const string ScenePath = "Assets/00_Scenes/ShootEmUp_03.unity";
        const string GuardKey = "BIK_EnemyToadSetup_v2";

        public static readonly string[] VariantNames =
        {
            "Principal",
            "AzulCobre",
            "PurpuraAcero",
            "CarmesiElite"
        };

        static EnemyToadSetup()
        {
            EditorApplication.update += TryAutoSetup;
        }

        static void TryAutoSetup()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            EditorApplication.update -= TryAutoSetup;

            if (SessionState.GetBool(GuardKey, false))
                return;

            if (!File.Exists(Folder + "EnemyToad_Principal.fbx"))
                return;

            bool allPrefabsReady = VariantNames.All(v => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "EnemyToad_" + v + ".prefab") != null);
            bool controllerReady = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null;
            bool burnMatReady = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/VFX/ToadArcadeBurnDeath.mat") != null;

            SessionState.SetBool(GuardKey, true);
            if (!allPrefabsReady || !controllerReady || !burnMatReady)
                SetupAllAndPatchScene();
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Preparar Enemy Toad (4 Variantes)")]
        public static void SetupAllAndPatchScene()
        {
            SetupAll(silent: false);
            PatchLevel3SceneWithToads();
        }

        public static void SetupAll(bool silent = false)
        {
            if (!File.Exists(Folder + "EnemyToad_Principal.fbx"))
            {
                if (!silent) Debug.LogError("No se encontró " + Folder + "EnemyToad_Principal.fbx");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(MatFolder.TrimEnd('/'));
            EnsureFolder(PrefabFolder.TrimEnd('/'));

            // 1) Configure shared & variant PBR textures
            ConfigureTexture(TexFolder + "Toad_Normal.png", isNormal: true, srgb: false);
            ConfigureTexture(TexFolder + "Toad_RoughMetal.png", isNormal: false, srgb: false);
            foreach (string v in VariantNames)
                ConfigureTexture(TexFolder + $"Toad_{v}_Albedo.png", isNormal: false, srgb: true);

            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "Toad_Normal.png");

            // 2) Create URP Lit body + accessory materials (zero magenta in builds!)
            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            var bodyMats = new Material[VariantNames.Length];
            float[] bodyMetallics = { 0.22f, 0.30f, 0.50f, 0.45f };
            float[] bodySmoothness = { 0.46f, 0.50f, 0.56f, 0.58f };

            for (int i = 0; i < VariantNames.Length; i++)
            {
                string v = VariantNames[i];
                var mat = EnsureMaterial(MatFolder + $"Mat_EnemyToad_{v}.mat", litShader);
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + $"Toad_{v}_Albedo.png");
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", bodyMetallics[i]);
                mat.SetFloat("_Smoothness", bodySmoothness[i]);
                mat.SetFloat("_Cull", 0f);
                if (alb) mat.SetTexture("_BaseMap", alb);
                if (normalTex)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetFloat("_BumpScale", 0.75f);
                }
                EditorUtility.SetDirty(mat);
                bodyMats[i] = mat;
            }

            // Variant 1 (AzulCobre) accessory materials
            var mAzulFin    = MakeSolidMat("Azul_Fin",    new Color(0.14f, 0.30f, 0.78f), 0.08f, 0.55f);
            var mAzulCopper = MakeSolidMat("Azul_Copper", new Color(0.84f, 0.40f, 0.14f), 0.68f, 0.66f);
            var mAzulNavy   = MakeSolidMat("Azul_Navy",   new Color(0.10f, 0.14f, 0.24f), 0.18f, 0.45f);
            var mAzulSteel  = MakeSolidMat("Azul_Steel",  new Color(0.24f, 0.26f, 0.31f), 0.82f, 0.70f);

            // Variant 2 (PurpuraAcero) accessory materials
            var mPurpSkin   = MakeSolidMat("Purp_Skin",   new Color(0.32f, 0.15f, 0.41f), 0.06f, 0.48f);
            var mPurpIron   = MakeSolidMat("Purp_Iron",   new Color(0.38f, 0.40f, 0.46f), 0.85f, 0.72f);
            var mPurpRivet  = MakeSolidMat("Purp_Rivet",  new Color(0.66f, 0.69f, 0.74f), 0.92f, 0.78f);
            var mPurpTrim   = MakeSolidMat("Purp_Trim",   new Color(0.30f, 0.15f, 0.39f), 0.45f, 0.60f);

            // Variant 3 (CarmesiElite) accessory materials (with emissive emerald visor & plasma coils!)
            var mEliteObs   = MakeSolidMat("Elite_Obsidian", new Color(0.10f, 0.11f, 0.15f), 0.84f, 0.74f);
            var mEliteGold  = MakeSolidMat("Elite_Gold",     new Color(0.96f, 0.76f, 0.20f), 0.92f, 0.80f);
            var mEliteEm    = MakeEmissiveMat("Elite_Emerald", new Color(0.18f, 1.00f, 0.64f), new Color(0.20f, 1.45f, 0.88f) * 2.2f);

            // Pre-build Arcade Flame-Burn Death material in Resources/VFX so it is ALWAYS bundled in standalone builds!
            EnsureFolder("Assets/Resources/VFX");
            var burnShader = Shader.Find("BattleInKingdoms/ToadArcadeBurnDeath");
            if (burnShader)
            {
                var burnMat = EnsureMaterial("Assets/Resources/VFX/ToadArcadeBurnDeath.mat", burnShader);
                burnMat.SetFloat("_BurnProgress", 0f);
                burnMat.SetFloat("_WaveFreq", 20f);
                burnMat.SetFloat("_WaveAmp", 0.22f);
                EditorUtility.SetDirty(burnMat);
            }
            var miniBlastShader = Shader.Find("BattleInKingdoms/ArcadeMiniExplosion");
            if (miniBlastShader)
            {
                var miniMat = EnsureMaterial("Assets/Resources/VFX/ArcadeMiniExplosion.mat", miniBlastShader);
                miniMat.SetFloat("_Progress", 0f);
                EditorUtility.SetDirty(miniMat);
            }

            // 3) Configure all 4 FBX ModelImporters (Generic rig + embedded Idle/Shoot/Hit/Death clips + remapped URP materials)
            for (int i = 0; i < VariantNames.Length; i++)
            {
                string v = VariantNames[i];
                string fbxPath = Folder + $"EnemyToad_{v}.fbx";
                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (!imp) continue;

                imp.bakeAxisConversion = true;
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.importAnimation = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.meshCompression = ModelImporterMeshCompression.Medium;

                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), $"Mat_EnemyToad_{v}"), bodyMats[i]);
                if (v == "AzulCobre")
                {
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Azul_Fin"), mAzulFin);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Azul_Copper"), mAzulCopper);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Azul_Navy"), mAzulNavy);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Azul_Steel"), mAzulSteel);
                }
                else if (v == "PurpuraAcero")
                {
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Purp_Skin"), mPurpSkin);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Purp_Iron"), mPurpIron);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Purp_Rivet"), mPurpRivet);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Purp_Trim"), mPurpTrim);
                }
                else if (v == "CarmesiElite")
                {
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Elite_Obsidian"), mEliteObs);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Elite_Gold"), mEliteGold);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Elite_Emerald"), mEliteEm);
                }

                var clips = imp.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    for (int c = 0; c < clips.Length; c++)
                    {
                        bool isIdle = clips[c].name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0;
                        clips[c].loopTime = isIdle;
                    }
                    imp.clipAnimations = clips;
                }
                imp.SaveAndReimport();
            }

            // 4) Build shared AnimatorController (Idle, Shoot, Hit, Death) from Principal's clips (identical 19-bone skeleton across all 4!)
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = controller.layers[0].stateMachine;
            foreach (var child in sm.states.ToArray()) sm.RemoveState(child.state);

            var animClips = AssetDatabase.LoadAllAssetsAtPath(Folder + "EnemyToad_Principal.fbx")
                .OfType<AnimationClip>()
                .Where(c => c && !c.name.StartsWith("__preview__"))
                .ToArray();

            AnimationClip FindClip(string token) =>
                animClips.FirstOrDefault(c => c.name.EndsWith(token, StringComparison.OrdinalIgnoreCase))
                ?? animClips.FirstOrDefault(c => c.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);

            AddState(sm, "Idle",  FindClip("Idle"),  1.05f, isDefault: true);
            AddState(sm, "Shoot", FindClip("Shoot"), 1.35f, isDefault: false);
            AddState(sm, "Hit",   FindClip("Hit"),   1.25f, isDefault: false);
            AddState(sm, "Death", FindClip("Death"), 1.25f, isDefault: false);
            EditorUtility.SetDirty(controller);

            // 5) Build 4 Resources prefabs oriented so +Z is ALWAYS the forward blaster-aiming direction!
            foreach (string v in VariantNames)
            {
                string fbxPath = Folder + $"EnemyToad_{v}.fbx";
                string prefabPath = PrefabFolder + $"EnemyToad_{v}.prefab";
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (!fbx) continue;

                var root = new GameObject($"EnemyToad_{v}");
                try
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
                    model.name = "Model";
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = Vector3.one;

                    // Verify actual forward direction from Chest -> Gun bone in Unity space so +Z is guaranteed forward!
                    Transform chest = FindDeepChild(model.transform, "Chest");
                    Transform gun = FindDeepChild(model.transform, "Gun");
                    if (chest && gun && (gun.position.z - chest.position.z) < 0f)
                        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                    // Normalize visual center vertically around Y = 0 so aerial Center matches torso cleanly
                    model.transform.localPosition = new Vector3(0f, -0.98f, 0f);

                    foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        smr.updateWhenOffscreen = true;
                    foreach (var col in model.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(col);

                    var anim = model.GetComponentInChildren<Animator>(true) ?? model.AddComponent<Animator>();
                    anim.runtimeAnimatorController = controller;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (!silent)
                Debug.Log($"ENEMY_TOAD_SETUP_OK: 4 prefabs creados en {PrefabFolder} (clips={animClips.Length})");
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Asignar los 4 Enemy Toad en Escena Nivel 3")]
        public static void PatchLevel3SceneWithToads()
        {
            if (EditorApplication.isPlaying || !File.Exists(ScenePath)) return;

            var activeScene = SceneManager.GetActiveScene();
            bool wasAlreadyOpen = activeScene.path == ScenePath;
            Scene targetScene = wasAlreadyOpen
                ? activeScene
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            int patchedGunners = 0;
            int patchedDrones = 0;

            var enemies = targetScene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<ShootEmUpEnemy>(true))
                .OrderBy(e => e.transform.position.x)
                .ThenBy(e => e.transform.position.y)
                .ToArray();

            int gunnerIdx = 0;
            int droneIdx = 0;

            foreach (var e in enemies)
            {
                if (!e) continue;
                if (e.kind == EnemyKind.SkyGunner)
                {
                    // Rotate all 4 iconic Enemy Toad designs across the level's heavy aerial gunners!
                    string variant = PickGunnerToadVariant(e.transform.position.x, e.attackFromBehind, gunnerIdx++);
                    e.visualResource = variant;
                    e.maxHealth = variant.Contains("CarmesiElite") ? 135
                                : variant.Contains("PurpuraAcero") ? 115
                                : 95;
                    e.fireInterval = variant.Contains("CarmesiElite") ? 1.85f : 2.15f;
                    EditorUtility.SetDirty(e);
                    patchedGunners++;
                }
                else if (e.kind == EnemyKind.SkyDrone)
                {
                    // Turn half the aerial patrol & rear-ambush squadrons into agile flying Enemy Toad troopers!
                    bool makeToad = (droneIdx % 2 == 0);
                    if (makeToad)
                    {
                        string variant = PickDroneToadVariant(e.transform.position.x, e.attackFromBehind, droneIdx);
                        e.visualResource = variant;
                        e.maxHealth = variant.Contains("CarmesiElite") ? 55
                                    : variant.Contains("PurpuraAcero") ? 46
                                    : 38;
                        EditorUtility.SetDirty(e);
                        patchedDrones++;
                    }
                    droneIdx++;
                }
            }

            EditorSceneManager.MarkSceneDirty(targetScene);
            EditorSceneManager.SaveScene(targetScene);
            if (!wasAlreadyOpen)
                EditorSceneManager.CloseScene(targetScene, true);

            Debug.Log($"ENEMY_TOAD_SCENE_PATCHED: ShootEmUp_03.unity actualizada (gunners={patchedGunners}, droneToads={patchedDrones})");
        }

        public static string PickGunnerToadVariant(float x, bool rear, int index)
        {
            if (x >= 700f) return "EnemyToad_CarmesiElite";   // Final elite dragon escort
            if (x >= 470f) return rear ? "EnemyToad_PurpuraAcero" : "EnemyToad_CarmesiElite"; // Trench elites
            if (x >= 320f) return rear ? "EnemyToad_AzulCobre" : "EnemyToad_PurpuraAcero";    // Canyon gunners
            if (rear) return "EnemyToad_AzulCobre";
            return index == 0 ? "EnemyToad_Principal" : "EnemyToad_PurpuraAcero";
        }

        public static string PickDroneToadVariant(float x, bool rear, int index)
        {
            if (x >= 580f) return (index % 4 == 0) ? "EnemyToad_CarmesiElite" : "EnemyToad_PurpuraAcero";
            if (x >= 468f) return rear ? "EnemyToad_AzulCobre" : "EnemyToad_CarmesiElite";
            if (x >= 320f) return rear ? "EnemyToad_AzulCobre" : "EnemyToad_PurpuraAcero";
            return rear ? "EnemyToad_AzulCobre" : "EnemyToad_Principal";
        }

        static void ConfigureTexture(string path, bool isNormal, bool srgb)
        {
            if (!File.Exists(path)) return;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return;
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        static Material EnsureMaterial(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (shader && m.shader != shader)
            {
                m.shader = shader;
            }
            return m;
        }

        static Material MakeSolidMat(string name, Color color, float metallic, float smoothness)
        {
            var m = EnsureMaterial(MatFolder + name + ".mat", Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MakeEmissiveMat(string name, Color baseColor, Color emission)
        {
            var m = MakeSolidMat(name, baseColor, 0.12f, 0.82f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void AddState(AnimatorStateMachine sm, string name, AnimationClip clip, float speed, bool isDefault)
        {
            if (!clip) return;
            var st = sm.AddState(name);
            st.motion = clip;
            st.speed = speed;
            if (isDefault) sm.defaultState = st;
        }

        static Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform c in parent)
            {
                if (c.name == name) return c;
                var found = FindDeepChild(c, name);
                if (found) return found;
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
