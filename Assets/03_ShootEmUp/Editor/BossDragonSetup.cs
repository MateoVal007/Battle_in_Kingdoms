using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Kingdoms.ShootEmUp.Editor
{
    /// <summary>
    /// Configures BossDragon.fbx (Generic rig + 5 clips), PBR material, AnimatorController,
    /// Resources/BossDragonVisual.prefab, and pre-built Inferno Breath / Molten Aura shader materials.
    /// </summary>
    [InitializeOnLoad]
    public static class BossDragonSetup
    {
        const string AutoKey = "BIK_BossDragonSetup_v4";
        const string Folder = "Assets/05_Characters/BossDragon";
        const string FbxPath = Folder + "/BossDragon.fbx";
        const string AlbedoPath = Folder + "/BossDragon_Albedo.png";
        const string NormalPath = Folder + "/BossDragon_Normal.png";
        const string MatPath = Folder + "/BossDragon_Mat.mat";
        const string CtrlPath = Folder + "/BossDragon_Controller.controller";
        const string PrefabPath = "Assets/Resources/BossDragonVisual.prefab";

        static BossDragonSetup()
        {
            if (Application.isBatchMode) return;
            if (EditorPrefs.GetBool(AutoKey, false)) return;
            EditorApplication.update += WaitAndRun;
        }

        static void WaitAndRun()
        {
            if (EditorPrefs.GetBool(AutoKey, false)) { EditorApplication.update -= WaitAndRun; return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.update -= WaitAndRun;
            if (File.Exists(FbxPath))
            {
                SetupAll();
                EditorPrefs.SetBool(AutoKey, true);
            }
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Configurar Jefe Dragón 3D y Shaders")]
        public static void SetupAll()
        {
            if (!File.Exists(FbxPath))
            {
                Debug.LogWarning("BossDragon.fbx no encontrado en " + FbxPath);
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure Normal map texture
            var normImp = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
            if (normImp && normImp.textureType != TextureImporterType.NormalMap)
            {
                normImp.textureType = TextureImporterType.NormalMap;
                normImp.maxTextureSize = 1024;
                normImp.SaveAndReimport();
            }

            // 2. Build Dragon PBR Material (rich crimson scales + subtle fiery inner glow)
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, MatPath); }
            else if (shader && mat.shader != shader) mat.shader = shader;

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            if (albedo)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.9f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.14f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.38f);
            // Subtle warm molten emission so the dragon glows fiercely in the dark space arena
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0.24f, 0.06f, 0.02f));
            EditorUtility.SetDirty(mat);

            // 3. Configure FBX importer (Generic Rig + all 5 animation clips cleanly named & looped!)
            var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (imp)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.importAnimation = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.bakeAxisConversion = true;
                imp.globalScale = 1.0f;

                var defaults = imp.defaultClipAnimations;
                if (defaults != null && defaults.Length > 0)
                {
                    var clips = new ModelImporterClipAnimation[defaults.Length];
                    for (int i = 0; i < defaults.Length; i++)
                    {
                        var c = defaults[i];
                        // Clean Blender NLA prefix (e.g. "BossDragon_Armature|Fly_Idle" -> "Fly_Idle")
                        int pipe = c.name.LastIndexOf('|');
                        if (pipe >= 0 && pipe + 1 < c.name.Length)
                            c.name = c.name.Substring(pipe + 1);
                        c.loopTime = c.name == "Fly_Idle";
                        clips[i] = c;
                    }
                    imp.clipAnimations = clips;
                }
                imp.SaveAndReimport();
            }

            // 4. Create AnimatorController with all 5 Dragon clips
            var loadedClips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
            var sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = null;
            foreach (var clipName in new[] { "Fly_Idle", "Attack_FireBreath", "Attack_RoarBarrage", "Hit_Hurt", "Death" })
            {
                var clip = loadedClips.FirstOrDefault(c => c.name == clipName)
                        ?? loadedClips.FirstOrDefault(c => c.name.Contains(clipName));
                var st = sm.AddState(clipName);
                st.motion = clip;
                if (clipName == "Fly_Idle") idleState = st;
            }
            if (idleState) sm.defaultState = idleState;
            EditorUtility.SetDirty(ctrl);

            // 5. Ensure pre-built Dragon VFX Shader Materials in Assets/Resources/VFX/ + AlwaysIncludedShaders!
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/VFX")) AssetDatabase.CreateFolder("Assets/Resources", "VFX");
            EnsureShaderMat("Assets/Resources/VFX/DragonInfernoBreath.mat", "BattleInKingdoms/Dragon Inferno Breath");
            EnsureShaderMat("Assets/Resources/VFX/DragonMoltenAura.mat", "BattleInKingdoms/Dragon Molten Aura");
            EnsureShaderMat("Assets/Resources/VFX/ShootEmUpHexShield.mat", "BattleInKingdoms/ShootEmUp Hex Shield");
            EnsureAlwaysIncluded("BattleInKingdoms/Dragon Inferno Breath");
            EnsureAlwaysIncluded("BattleInKingdoms/Dragon Molten Aura");
            EnsureAlwaysIncluded("BattleInKingdoms/ShootEmUp Hex Shield");

            // Clean up any stray temporary BossDragonVisual left in the open scene
            var stray = GameObject.Find("BossDragonVisual");
            if (stray && stray.transform.parent == null)
                Object.DestroyImmediate(stray);

            // 6. Build Assets/Resources/BossDragonVisual.prefab ready for Level 3!
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset)
            {
                var root = new GameObject("BossDragonVisual");
                try
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
                    model.name = "DragonModel";
                    // +102° around Y faces LEFT (-X) toward the heroes with a heroic 3/4 view of wings & jaws!
                    // Scale x15.5 makes the 0.45m FBX into a massive ~7.0m tall Final Boss Dragon!
                    model.transform.localPosition = new Vector3(0.4f, -3.2f, 0f);
                    model.transform.localRotation = Quaternion.Euler(0f, 102f, 0f);
                    model.transform.localScale = Vector3.one * 15.5f;

                    foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterial = mat;

                    var anim = model.GetComponent<Animator>();
                    if (!anim) anim = model.AddComponent<Animator>();
                    anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                    root.AddComponent<ShootEmUpDragonVFX>();

                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                }
                finally
                {
                    if (root) Object.DestroyImmediate(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"BOSS_DRAGON_SETUP_OK: {loadedClips.Count} clips, prefab={PrefabPath}, shaders=DragonInfernoBreath+DragonMoltenAura");
        }

        static void EnsureShaderMat(string matPath, string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (!sh) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;
            EditorUtility.SetDirty(mat);
        }

        static void EnsureAlwaysIncluded(string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (!sh) return;
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return;
            for (int i = 0; i < prop.arraySize; i++)
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == sh) return;
            prop.InsertArrayElementAtIndex(prop.arraySize);
            prop.GetArrayElementAtIndex(prop.arraySize - 1).objectReferenceValue = sh;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
