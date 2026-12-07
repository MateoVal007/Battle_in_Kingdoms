using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Kingdoms.Village.Editor
{
    /// <summary>
    /// Builds a clean, 100%-proportion-safe `GuardUp.anim` from `Guerrero_GuardiaArriba.fbx`:
    /// - Copies ONLY `m_LocalRotation.*` for all body bones (NEVER `m_LocalPosition` or `m_LocalScale` on limbs/spine/head -> ZERO stretching!).
    /// - Keeps `Hips` `m_LocalPosition` from the working `Guard` clip so the Warrior stands flush on the ground.
    /// - Normalizes `ShieldGrip` `m_LocalPosition` using the exact `Guard / Raw` spine scale ratio (0.01x when FBX_SCALE_ALL).
    /// - Preserves 100% of original meshes, textures & blue armor!
    /// </summary>
    [InitializeOnLoad]
    public static class WarriorGuardUpSetup
    {
        const string PrefKey = "BattleInKingdoms_WarriorGuardUp_v3";
        const string BaseRigPath = "Assets/05_Characters/WarriorEquipped/GuerreroArmaduraJugable.fbx";
        const string AnimFbxPath = "Assets/05_Characters/WarriorEquipped/Guerrero_GuardiaArriba.fbx";
        const string CleanClipPath = "Assets/05_Characters/WarriorEquipped/GuardUp.anim";
        const string ControllerPath = "Assets/05_Characters/WarriorPrototype/GuerreroPrueba.controller";

        static WarriorGuardUpSetup()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SetupQuiet())
                    EditorPrefs.SetBool(PrefKey, true);
            };
        }

        [MenuItem("Battle in Kingdoms/Actualizar Guardia Arriba del Guerrero")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Sal de Play Mode antes de actualizar la animación GuardiaArriba.");
                return;
            }
            if (SetupQuiet())
            {
                EditorPrefs.SetBool(PrefKey, true);
                Debug.Log("GUARDIA_ARRIBA_V3_OK · GuardUp.anim limpio (solo rotaciones en cuerpo + escala exacta en ShieldGrip).");
            }
        }

        static bool SetupQuiet()
        {
            var importer = AssetImporter.GetAtPath(AnimFbxPath) as ModelImporter;
            if (!importer) return false;

            var baseAvatar = AssetDatabase.LoadAllAssetsAtPath(BaseRigPath).OfType<Avatar>().FirstOrDefault();

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            if (baseAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = baseAvatar;
            }
            else
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }

            var defClips = importer.defaultClipAnimations;
            if (defClips != null && defClips.Length > 0)
            {
                var src = defClips[0];
                var guardUp = new ModelImporterClipAnimation
                {
                    name = "GuardUp_Raw",
                    takeName = src.takeName,
                    firstFrame = Mathf.Min(9f, src.lastFrame - 2f),
                    lastFrame = src.lastFrame,
                    loopTime = true,
                    loopPose = true,
                };
                importer.clipAnimations = new[] { guardUp };
            }

            importer.SaveAndReimport();

            var rawClip = AssetDatabase.LoadAllAssetsAtPath(AnimFbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (!rawClip) return false;

            // Inspect the working `Guard` clip from `GuerreroArmaduraJugable.fbx` to learn its EXACT bone paths & unit scale!
            var guardClip = AssetDatabase.LoadAllAssetsAtPath(BaseRigPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.name.EndsWith("Guard"));

            var validPaths = new HashSet<string>();
            string hipsTargetPath = "Guerrero_Equipo/Hips";
            string spineTargetPath = "Guerrero_Equipo/Hips/Spine";
            if (guardClip)
            {
                foreach (var b in AnimationUtility.GetCurveBindings(guardClip))
                {
                    if (string.IsNullOrEmpty(b.path)) continue;
                    if (b.propertyName.StartsWith("m_LocalScale")) continue;
                    validPaths.Add(b.path);
                    if (b.path == "Hips" || b.path.EndsWith("/Hips"))
                        hipsTargetPath = b.path;
                    if (b.path.EndsWith("/Spine"))
                        spineTargetPath = b.path;
                }
            }

            // Compute exact unit ratio between Guard clip and Raw clip (e.g. 0.01 when raw is in meters vs 0.01 rig space!)
            float posScale = 0.01f;
            if (guardClip)
            {
                var gSpineY = AnimationUtility.GetEditorCurve(guardClip, EditorCurveBinding.FloatCurve(spineTargetPath, typeof(Transform), "m_LocalPosition.y"));
                var rSpineBinding = AnimationUtility.GetCurveBindings(rawClip).FirstOrDefault(b => b.path.EndsWith("/Spine") && b.propertyName == "m_LocalPosition.y");
                var rSpineY = !string.IsNullOrEmpty(rSpineBinding.path) ? AnimationUtility.GetEditorCurve(rawClip, rSpineBinding) : null;
                if (gSpineY != null && rSpineY != null && gSpineY.length > 0 && rSpineY.length > 0)
                {
                    float gv = Mathf.Abs(gSpineY.Evaluate(0f));
                    float rv = Mathf.Abs(rSpineY.Evaluate(0f));
                    if (rv > 1e-5f && gv > 1e-6f)
                        posScale = gv / rv;
                }
            }

            var cleanClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CleanClipPath);
            if (!cleanClip)
            {
                cleanClip = new AnimationClip { name = "GuardUp" };
                AssetDatabase.CreateAsset(cleanClip, CleanClipPath);
            }
            else
            {
                cleanClip.ClearCurves();
            }

            cleanClip.frameRate = rawClip.frameRate;
            string targetPrefix = hipsTargetPath.EndsWith("/Hips")
                ? hipsTargetPath.Substring(0, hipsTargetPath.Length - "Hips".Length)
                : "";

            int copiedCurves = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(rawClip))
            {
                if (string.IsNullOrEmpty(binding.path)) continue;
                bool isRot = binding.propertyName.StartsWith("m_LocalRotation");
                bool isPos = binding.propertyName.StartsWith("m_LocalPosition");
                if (!isRot && !isPos) continue; // NEVER copy m_LocalScale!

                int hipsIdx = binding.path.IndexOf("Hips");
                if (hipsIdx < 0) continue; // NEVER touch Armature root ("Guerrero_Equipo")!
                string fromHips = binding.path.Substring(hipsIdx);
                string mappedPath = targetPrefix + fromHips;

                if (validPaths.Count > 0 && !validPaths.Contains(mappedPath))
                    continue;

                // CRITICAL: Only copy m_LocalPosition for ShieldGrip (scaled by exact posScale)!
                // Body bones keep their exact rig lengths (ZERO Slenderman stretching EVER!).
                bool isShieldGrip = mappedPath.EndsWith("/ShieldGrip") || mappedPath == "ShieldGrip";
                if (isPos && !isShieldGrip)
                    continue;

                var curve = AnimationUtility.GetEditorCurve(rawClip, binding);
                if (curve == null) continue;

                if (isPos && isShieldGrip && !Mathf.Approximately(posScale, 1f))
                {
                    var scaled = new AnimationCurve();
                    for (int k = 0; k < curve.length; k++)
                    {
                        var kf = curve[k];
                        kf.value *= posScale;
                        kf.inTangent *= posScale;
                        kf.outTangent *= posScale;
                        scaled.AddKey(kf);
                    }
                    curve = scaled;
                }

                var newBinding = binding;
                newBinding.path = mappedPath;
                AnimationUtility.SetEditorCurve(cleanClip, newBinding, curve);
                copiedCurves++;
            }

            // Copy Hips m_LocalPosition directly from the working Guard clip so the warrior stands flush on the ground!
            if (guardClip)
            {
                foreach (string axis in new[] { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" })
                {
                    var b = EditorCurveBinding.FloatCurve(hipsTargetPath, typeof(Transform), axis);
                    var gCurve = AnimationUtility.GetEditorCurve(guardClip, b);
                    if (gCurve != null && gCurve.length > 0)
                    {
                        float v = gCurve.Evaluate(0f);
                        var flat = AnimationCurve.Constant(0f, rawClip.length, v);
                        AnimationUtility.SetEditorCurve(cleanClip, b, flat);
                        copiedCurves++;
                    }
                }
            }

            var settings = AnimationUtility.GetAnimationClipSettings(cleanClip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(cleanClip, settings);
            EditorUtility.SetDirty(cleanClip);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller || controller.layers == null || controller.layers.Length == 0) return false;

            var sm = controller.layers[0].stateMachine;
            var existing = sm.states.FirstOrDefault(s => s.state && s.state.name == "GuardUp").state;
            if (!existing)
            {
                existing = sm.AddState("GuardUp");
                existing.writeDefaultValues = true;
            }
            existing.motion = cleanClip;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"GUARDIA_ARRIBA_V3 · GuardUp.anim limpio ({copiedCurves} curvas, posScale={posScale:F4}, solo rotaciones en cuerpo).");
            return true;
        }
    }
}
