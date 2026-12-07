using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Kingdoms.ShootEmUp.Editor
{
    /// <summary>
    /// Auto-builds the rigged & animated 3D Cyber-Cobra EnemyMachine prefab (`Resources/EnemyMachineVisual.prefab`)
    /// with full URP Lit PBR textures (Albedo, Metallic, Roughness/Smoothness, Normal) and AnimatorController
    /// (Idle, Shoot, Hit, Death) for Level 3 OnFoot ChamberSerpent enemies.
    /// </summary>
    [InitializeOnLoad]
    public static class EnemyMachineSetup
    {
        const string Folder = "Assets/05_Characters/EnemyMachine/";
        const string FbxPath = Folder + "EnemyMachine.fbx";
        const string MatPath = Folder + "Mat_EnemyMachine.mat";
        const string ControllerPath = Folder + "EnemyMachine.controller";
        const string PrefabPath = "Assets/02_Prefabs/Resources/EnemyMachineVisual.prefab";
        const string GuardKey = "BIK_EnemyMachineSetup_v1";

        static EnemyMachineSetup()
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
            if (!File.Exists(FbxPath))
                return;

            bool ready = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null
                && AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null
                && AssetDatabase.LoadAssetAtPath<Material>(MatPath) != null;

            SessionState.SetBool(GuardKey, true);
            if (!ready)
                SetupAll(silent: true);
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Preparar EnemyMachine (Cobra Mecánica)")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Sal de Play Mode antes de preparar EnemyMachine.");
                return;
            }
            SetupAll(silent: false);
        }

        public static bool SetupAll(bool silent)
        {
            if (!File.Exists(FbxPath))
            {
                if (!silent) Debug.LogError("No se encontró " + FbxPath);
                return false;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure PBR textures
            ConfigureTexture(Folder + "EnemyMachine_Albedo.jpeg", isNormal: false, srgb: true);
            ConfigureTexture(Folder + "EnemyMachine_Metallic.jpeg", isNormal: false, srgb: false);
            ConfigureTexture(Folder + "EnemyMachine_Roughness.jpeg", isNormal: false, srgb: false);
            ConfigureTexture(Folder + "EnemyMachine_Normal.jpeg", isNormal: true, srgb: false);

            // 2. Configure FBX importer (Generic rig + loop Idle clip)
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (!importer) return false;

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.bakeAxisConversion = true;

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            for (int i = 0; i < clips.Length; i++)
            {
                bool isIdle = clips[i].name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0;
                clips[i].loopTime = isIdle;
                clips[i].loopPose = isIdle;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            // 3. Build URP Lit Material
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else
            {
                mat.shader = litShader;
            }

            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "EnemyMachine_Albedo.jpeg");
            var met = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "EnemyMachine_Metallic.jpeg");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "EnemyMachine_Normal.jpeg");

            mat.SetColor("_BaseColor", Color.white);
            if (alb) mat.SetTexture("_BaseMap", alb);
            if (met)
            {
                mat.SetTexture("_MetallicGlossMap", met);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            mat.SetFloat("_Metallic", 0.72f);
            mat.SetFloat("_Smoothness", 0.58f);
            if (nrm)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 0.85f);
            }
            EditorUtility.SetDirty(mat);

            // 4. Build AnimatorController (Idle, Shoot, Hit, Death)
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = controller.layers[0].stateMachine;
            foreach (var st in sm.states.ToArray())
                sm.RemoveState(st.state);

            var allClips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .Where(c => c && !c.name.StartsWith("__preview__"))
                .ToArray();

            AnimationClip FindClip(string key) =>
                allClips.FirstOrDefault(c => c.name.Equals(key, StringComparison.OrdinalIgnoreCase))
                ?? allClips.FirstOrDefault(c => c.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                ?? allClips.FirstOrDefault();

            var stIdle  = sm.AddState("Idle");  stIdle.motion  = FindClip("Idle");  stIdle.speed  = 1.0f; sm.defaultState = stIdle;
            var stShoot = sm.AddState("Shoot"); stShoot.motion = FindClip("Shoot"); stShoot.speed = 1.25f;
            var stHit   = sm.AddState("Hit");   stHit.motion   = FindClip("Hit");   stHit.speed   = 1.15f;
            var stDeath = sm.AddState("Death"); stDeath.motion = FindClip("Death"); stDeath.speed = 1.15f;
            EditorUtility.SetDirty(controller);

            // 5. Build Prefab in Resources/
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (!src) return false;

            var root = new GameObject("EnemyMachine · Visual");
            try
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * 2.15f; // ~2.05m menacing cyber-cobra turret

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = mat;

                var anim = inst.GetComponent<Animator>();
                if (!anim) anim = inst.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                if (!silent)
                    Debug.Log("ENEMY_MACHINE_SETUP_OK -> " + PrefabPath);
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void ConfigureTexture(string path, bool isNormal, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return;
            bool dirty = false;
            var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != targetType) { ti.textureType = targetType; dirty = true; }
            if (!isNormal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
    }
}
