using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Kingdoms.ShootEmUp.Editor
{
    [InitializeOnLoad]
    public static class Characters34Setup
    {
        const string AutoPrefKey = "BIK_Characters34Setup_v4";
        const string Ual1Path = "Assets/05_Characters/WarriorHumanoidTrial/UAL1_Standard.fbx";
        const string Ual2Path = "Assets/06_Animations/Quaternius2/UAL2_Standard.fbx";
        const string PrefabsResources = "Assets/02_Prefabs/Resources/";

        const string Char3Folder = "Assets/05_Characters/Character3_Animal/";
        const string Char3Model = "Character3_Animal";
        const string Char3CustomAnims = Char3Folder + "Character3_CustomAnims.fbx";
        const string Char3Prefab = PrefabsResources + "VillageAnimalVisual.prefab";

        const string Char4Folder = "Assets/05_Characters/Character4_Valkiria/";
        const string Char4Model = "Character4_Valkiria";
        const string Char4Prefab = PrefabsResources + "VillageValkyrieVisual.prefab";

        static Characters34Setup()
        {
            if (EditorPrefs.GetBool(AutoPrefKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                if (File.Exists(Char3CustomAnims) && SetupAll(silent: true))
                    EditorPrefs.SetBool(AutoPrefKey, true);
            };
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Preparar Character 3 y 4 (Universal Animation Library)")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Sal de Play Mode antes de preparar Character 3 y 4.");
                return;
            }
            SetupAll(silent: false);
        }

        public static bool SetupAll(bool silent)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(PrefabsResources.TrimEnd('/'));

            // 1. Ensure UAL1, UAL2, and Animal custom bow clips have clean Humanoid loop settings
            ConfigureLibraryLoops(Ual1Path, name => name.EndsWith("_Loop", StringComparison.OrdinalIgnoreCase));
            ConfigureLibraryLoops(Ual2Path, name => name.EndsWith("_Loop", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("|ClimbUp_1m", StringComparison.OrdinalIgnoreCase)
                || name.Equals("ClimbUp_1m", StringComparison.OrdinalIgnoreCase));
            if (File.Exists(Char3CustomAnims))
                ConfigureLibraryLoops(Char3CustomAnims, name => name.IndexOf("Bow_Aim_Neutral", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("NinjaJump_Idle", StringComparison.OrdinalIgnoreCase) >= 0,
                    rotationOffset: 180f);

            bool ok3 = BuildHeroPrefab(
                folder: Char3Folder,
                modelName: Char3Model,
                prefabPath: Char3Prefab,
                archetype: HeroArchetype.AgileAnimal,
                targetHeight: 2.02f,
                wireWings: false);

            bool ok4 = BuildHeroPrefab(
                folder: Char4Folder,
                modelName: Char4Model,
                prefabPath: Char4Prefab,
                archetype: HeroArchetype.Valkyrie,
                targetHeight: 1.92f,
                wireWings: true);

            AssetDatabase.SaveAssets();

            if (!silent)
                Debug.Log($"CHARACTERS_34_UAL_SETUP -> Character3={ok3} ({Char3Prefab}), Character4={ok4} ({Char4Prefab})");

            return ok3 && ok4;
        }

        static void ConfigureLibraryLoops(string fbxPath, Func<string, bool> shouldLoop, float rotationOffset = 0f)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (!importer)
            {
                Debug.LogWarning("Universal Animation Library FBX no encontrado: " + fbxPath);
                return;
            }

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }
            if (!importer.bakeAxisConversion)
            {
                importer.bakeAxisConversion = true;
                dirty = true;
            }

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            for (int i = 0; i < clips.Length; i++)
            {
                bool wantLoop = shouldLoop(clips[i].name);
                if (clips[i].loopTime != wantLoop || clips[i].loopPose != wantLoop || !clips[i].lockRootRotation || !clips[i].lockRootPositionXZ
                    || Mathf.Abs(clips[i].rotationOffset - rotationOffset) > 0.1f)
                {
                    clips[i].loopTime = wantLoop;
                    clips[i].loopPose = wantLoop;
                    clips[i].lockRootRotation = true;
                    clips[i].lockRootHeightY = true;
                    clips[i].lockRootPositionXZ = true;
                    clips[i].keepOriginalOrientation = true;
                    clips[i].keepOriginalPositionXZ = true;
                    clips[i].rotationOffset = rotationOffset;
                    dirty = true;
                }
            }

            if (dirty)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        static bool BuildHeroPrefab(string folder, string modelName, string prefabPath, HeroArchetype archetype, float targetHeight, bool wireWings)
        {
            string fbxPath = folder + modelName + ".fbx";
            if (!File.Exists(fbxPath))
            {
                Debug.LogWarning("Modelo FBX no encontrado todavía: " + fbxPath);
                return false;
            }

            // Apply PBR textures & URP Lit material remap from surface.json
            if (File.Exists(folder + "surface.json"))
                GameplayPresentationSetup.SurfacesFor(folder, modelName);

            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (!importer)
                throw new InvalidOperationException("No se pudo abrir ModelImporter para: " + fbxPath);

            // Reset to Generic first, then Humanoid with empty HumanDescription so Unity's built-in
            // AvatarAutoMapper automatically maps all 22 standard bones AND ENFORCES A TRUE T-POSE
            // on the skeleton (eliminating A-pose arm/elbow/shoulder deformation)!
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.optimizeGameObjects = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = new HumanDescription
            {
                armStretch = 0.05f,
                legStretch = 0.05f,
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };
            importer.SaveAndReimport();

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Avatar>().FirstOrDefault();
            if (!source || !avatar || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError($"Avatar Humanoid auto-T-pose inválido para {fbxPath}.");
                return false;
            }

            // Build AnimatorController with EXACT clip name matching (so Idle_Loop NEVER matches Crouch_Idle_Loop!)
            var controller = BuildUalController(folder + modelName + ".controller", archetype);

            var root = new GameObject(modelName + " · Visual");
            try
            {
                var visual = root.AddComponent<ShootEmUpHumanoidVisual>();
                visual.archetype = archetype;
                visual.facingYawOffset = 0f;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(source);
                inst.transform.SetParent(root.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                var bounds = ComputeExactLocalBounds(inst);
                if (bounds.size.y > 0.05f)
                {
                    float scale = targetHeight / bounds.size.y;
                    inst.transform.localScale = Vector3.one * scale;
                    inst.transform.localPosition = new Vector3(-bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);
                }

                var anim = inst.GetComponent<Animator>();
                if (!anim) anim = inst.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                visual.animator = anim;

                // Ensure rigid wooden bow on Animal Ágil keeps a clean URP Lit dark-wood material
                if (archetype == HeroArchetype.AgileAnimal)
                {
                    var bowTf = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (bowTf)
                    {
                        string bowMatPath = Char3Folder + "Animal_Bow_Mat.mat";
                        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        var bmat = AssetDatabase.LoadAssetAtPath<Material>(bowMatPath);
                        if (!bmat) { bmat = new Material(lit); AssetDatabase.CreateAsset(bmat, bowMatPath); }
                        bmat.SetColor("_BaseColor", new Color(0.32f, 0.19f, 0.09f, 1f));
                        bmat.SetFloat("_Smoothness", 0.45f);
                        bmat.SetFloat("_Metallic", 0.12f);
                        EditorUtility.SetDirty(bmat);
                        foreach (var r in bowTf.GetComponentsInChildren<Renderer>(true))
                            r.sharedMaterial = bmat;
                    }
                }

                if (wireWings)
                {
                    var all = inst.GetComponentsInChildren<Transform>(true);
                    visual.leftWing = all.FirstOrDefault(t => t.name == "LeftWing");
                    visual.rightWing = all.FirstOrDefault(t => t.name == "RightWing");
                    if (visual.leftWing) visual.leftWingRest = visual.leftWing.localRotation;
                    if (visual.rightWing) visual.rightWingRest = visual.rightWing.localRotation;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static AnimatorController BuildUalController(string controllerPath, HeroArchetype archetype)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var sm = controller.layers[0].stateMachine;
            foreach (var child in sm.states.ToArray())
                sm.RemoveState(child.state);

            // Exact UAL1 / UAL2 / Custom Animal clip names!
            bool isAnimal = archetype == HeroArchetype.AgileAnimal;
            AddState(sm, "Idle", ReadClipExact(Ual1Path, "Idle_Loop"), 1.0f, isDefault: true);
            AddState(sm, "Walk", ReadClipExact(Ual1Path, "Jog_Fwd_Loop"), 1.05f);
            AddState(sm, "Run", ReadClipExact(Ual1Path, "Sprint_Loop"), 1.05f);
            AddState(sm, "CrouchIdle", ReadClipExact(Ual1Path, "Crouch_Idle_Loop"), 1.0f);
            AddState(sm, "CrouchWalk", ReadClipExact(Ual1Path, "Crouch_Fwd_Loop"), 1.1f);
            if (isAnimal)
            {
                AddState(sm, "JumpStart", ReadClipExact(Ual2Path, "NinjaJump_Start", fallbackPath: Ual1Path, fallbackName: "Jump_Start"), 1.35f);
                AddState(sm, "Jump", ReadClipExact(Ual2Path, "NinjaJump_Idle_Loop", fallbackPath: Ual1Path, fallbackName: "Jump_Loop"), 1.0f);
                AddState(sm, "Land", ReadClipExact(Ual2Path, "NinjaJump_Land", fallbackPath: Ual1Path, fallbackName: "Jump_Land"), 1.30f);
                var bowAim = FindClipExact(Char3CustomAnims, "Bow_Aim_Neutral") ?? ReadClipExact(Ual1Path, "Pistol_Idle_Loop", fallbackPath: Ual1Path, fallbackName: "Idle_Loop");
                var bowShoot = FindClipExact(Char3CustomAnims, "Bow_Shoot") ?? ReadClipExact(Ual1Path, "Pistol_Shoot", fallbackPath: Ual1Path, fallbackName: "Spell_Simple_Shoot");
                AddState(sm, "BowAim", bowAim, 1.0f);
                AddState(sm, "FlightIdle", bowAim, 1.0f);
                AddState(sm, "Shoot", bowShoot, 1.40f);
                AddState(sm, "ChargedShoot", bowShoot, 1.20f);
            }
            else
            {
                AddState(sm, "JumpStart", ReadClipExact(Ual1Path, "Jump_Start", fallbackPath: Ual1Path, fallbackName: "Jump_Loop"), 1.30f);
                AddState(sm, "Jump", ReadClipExact(Ual1Path, "Jump_Loop"), 1.0f);
                AddState(sm, "Land", ReadClipExact(Ual1Path, "Jump_Land"), 1.2f);
                AddState(sm, "FlightIdle", ReadClipExact(Ual1Path, "Pistol_Idle_Loop", fallbackPath: Ual1Path, fallbackName: "Idle_Loop"), 1.0f);
                AddState(sm, "Shoot", ReadClipExact(Ual1Path, "Pistol_Shoot", fallbackPath: Ual1Path, fallbackName: "Spell_Simple_Shoot"), 1.35f);
                AddState(sm, "ChargedShoot", ReadClipExact(Ual1Path, "Spell_Simple_Shoot", fallbackPath: Ual1Path, fallbackName: "Pistol_Shoot"), 1.25f);
            }
            AddState(sm, "Climb", ReadClipExact(Ual2Path, "ClimbUp_1m", fallbackPath: Ual1Path, fallbackName: "Jog_Fwd_Loop"), 1.15f);
            AddState(sm, "Glide", ReadClipExact(Ual2Path, "NinjaJump_Idle_Loop", fallbackPath: Ual1Path, fallbackName: "Jump_Loop"), 1.0f);
            AddState(sm, "Hit", ReadClipExact(Ual1Path, "Hit_Chest", fallbackPath: Ual1Path, fallbackName: "Idle_Loop"), 1.15f);
            AddState(sm, "Down", ReadClipExact(Ual1Path, "Death01", fallbackPath: Ual1Path, fallbackName: "Crouch_Idle_Loop"), 1.0f);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void AddState(AnimatorStateMachine sm, string stateName, AnimationClip clip, float speed, bool isDefault = false)
        {
            var st = sm.AddState(stateName);
            st.motion = clip;
            st.speed = speed;
            if (isDefault) sm.defaultState = st;
        }

        static AnimationClip ReadClipExact(string fbxPath, string exactClipName, string fallbackPath = null, string fallbackName = null)
        {
            var clip = FindClipExact(fbxPath, exactClipName);
            if (clip) return clip;
            if (!string.IsNullOrEmpty(fallbackPath))
            {
                clip = FindClipExact(fallbackPath, fallbackName);
                if (clip) return clip;
            }
            throw new InvalidOperationException($"No se encontró el clip Humanoid exacto '{exactClipName}' en {fbxPath}");
        }

        static AnimationClip FindClipExact(string fbxPath, string exactName)
        {
            string suffixed = "|" + exactName;
            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c && !c.name.StartsWith("__preview__") && c.humanMotion
                    && (c.name.Equals(exactName, StringComparison.OrdinalIgnoreCase)
                        || c.name.EndsWith(suffixed, StringComparison.OrdinalIgnoreCase)));
        }

        static Bounds ComputeExactLocalBounds(GameObject go)
        {
            Bounds b = default;
            bool has = false;
            var rootInv = go.transform.worldToLocalMatrix;

            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh();
                try
                {
                    smr.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    var toRoot = rootInv * smr.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 p = toRoot.MultiplyPoint3x4(verts[i]);
                        if (!has) { b = new Bounds(p, Vector3.zero); has = true; }
                        else b.Encapsulate(p);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(baked);
                }
            }

            if (!has)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
            }

            return b;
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
