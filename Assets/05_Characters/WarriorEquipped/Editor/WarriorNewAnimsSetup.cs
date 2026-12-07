using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Kingdoms.Village.Editor
{
    /// <summary>
    /// Extracts proportion-safe `.anim` clips from `Guerrero_NewAnims.fbx` (Jump_Start, Jump, Jump_Land, Sword_Aerial_A)
    /// for BOTH armored (`Guerrero_Equipo`) and bare (`Guerrero_Humanoide`) Warrior rigs, and wires them into
    /// `GuerreroPrueba.controller` so Level 1 AND Level 2 play clean UAL Jump + Sword_Aerial_A with zero deformation.
    /// </summary>
    [InitializeOnLoad]
    public static class WarriorNewAnimsSetup
    {
        const string PrefKey = "BattleInKingdoms_WarriorNewAnims_v2";
        const string EquipRigPath = "Assets/05_Characters/WarriorEquipped/GuerreroArmaduraJugable.fbx";
        const string BareRigPath  = "Assets/05_Characters/WarriorPrototype/GuerreroSinEquipoJugable.fbx";
        const string AnimFbxPath  = "Assets/05_Characters/WarriorEquipped/Guerrero_NewAnims.fbx";
        const string OutFolder    = "Assets/05_Characters/WarriorEquipped/";
        const string ControllerPath = "Assets/05_Characters/WarriorPrototype/GuerreroPrueba.controller";

        static WarriorNewAnimsSetup()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SetupQuiet())
                    EditorPrefs.SetBool(PrefKey, true);
            };
        }

        [MenuItem("Battle in Kingdoms/Actualizar Saltos y Ataque Aéreo del Guerrero")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Sal de Play Mode antes de actualizar las animaciones del Guerrero.");
                return;
            }
            if (SetupQuiet())
            {
                EditorPrefs.SetBool(PrefKey, true);
                Debug.Log("WARRIOR_NEW_ANIMS_OK · Jump_Start, Jump, Jump_Land y Sword_Aerial_A integrados en GuerreroPrueba.controller.");
            }
        }

        static bool SetupQuiet()
        {
            var importer = AssetImporter.GetAtPath(AnimFbxPath) as ModelImporter;
            if (!importer) return false;

            var equipAvatar = AssetDatabase.LoadAllAssetsAtPath(EquipRigPath).OfType<Avatar>().FirstOrDefault();
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            if (equipAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = equipAvatar;
            }
            else
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }

            var defs = importer.defaultClipAnimations;
            if (defs != null && defs.Length > 0)
            {
                for (int i = 0; i < defs.Length; i++)
                {
                    bool isLoop = defs[i].name.Equals("Jump", StringComparison.OrdinalIgnoreCase)
                               || defs[i].name.EndsWith("|Jump", StringComparison.OrdinalIgnoreCase);
                    defs[i].loopTime = isLoop;
                    defs[i].loopPose = isLoop;
                }
                importer.clipAnimations = defs;
            }
            importer.SaveAndReimport();

            var rawClips = AssetDatabase.LoadAllAssetsAtPath(AnimFbxPath)
                .OfType<AnimationClip>()
                .Where(c => c && !c.name.StartsWith("__preview__"))
                .ToArray();
            if (rawClips.Length == 0) return false;

            AnimationClip FindRaw(string exact) =>
                rawClips.FirstOrDefault(c => c.name.Equals(exact, StringComparison.OrdinalIgnoreCase)
                    || c.name.EndsWith("|" + exact, StringComparison.OrdinalIgnoreCase));

            var rawJumpStart = FindRaw("Jump_Start");
            var rawJump      = FindRaw("Jump");
            var rawJumpLand  = FindRaw("Jump_Land");
            var rawAerial    = FindRaw("Sword_Aerial_A");
            if (!rawJump || !rawAerial) return false;

            // Inspect working reference clips for exact bone prefixes & unit ratios
            var refEquip = AssetDatabase.LoadAllAssetsAtPath(EquipRigPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c && !c.name.StartsWith("__preview__") && c.name.EndsWith("Guard"));
            var refBare = AssetDatabase.LoadAllAssetsAtPath(BareRigPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c && !c.name.StartsWith("__preview__"));

            string equipPrefix = DetectHipsPrefix(refEquip, "Guerrero_Equipo/");
            string barePrefix  = DetectHipsPrefix(refBare,  "Guerrero_Humanoide/");
            float equipScale   = DetectPosScale(refEquip, rawJump, equipPrefix + "Hips/Spine");
            float bareScale    = DetectPosScale(refBare,  rawJump, barePrefix  + "Hips/Spine");

            // Build proportion-safe clean `.anim` clips for Equipped AND Bare Warrior!
            var eqStart  = rawJumpStart ? BuildCleanClip(rawJumpStart, OutFolder + "WarriorJumpStart.anim",     "WarriorJumpStart",     equipPrefix, equipScale, loop: false, refEquip) : null;
            var eqJump   = BuildCleanClip(rawJump,                     OutFolder + "WarriorJumpLoop.anim",      "WarriorJumpLoop",      equipPrefix, equipScale, loop: true,  refEquip);
            var eqLand   = rawJumpLand  ? BuildCleanClip(rawJumpLand,  OutFolder + "WarriorJumpLand.anim",      "WarriorJumpLand",      equipPrefix, equipScale, loop: false, refEquip) : null;
            var eqAerial = BuildCleanClip(rawAerial,                   OutFolder + "SwordAerialA.anim",         "SwordAerialA",         equipPrefix, equipScale, loop: false, refEquip);

            var brStart  = rawJumpStart ? BuildCleanClip(rawJumpStart, OutFolder + "WarriorJumpStartBare.anim", "WarriorJumpStartBare", barePrefix,  bareScale,  loop: false, refBare) : null;
            var brJump   = BuildCleanClip(rawJump,                     OutFolder + "WarriorJumpLoopBare.anim",  "WarriorJumpLoopBare",  barePrefix,  bareScale,  loop: true,  refBare);
            var brLand   = rawJumpLand  ? BuildCleanClip(rawJumpLand,  OutFolder + "WarriorJumpLandBare.anim",  "WarriorJumpLandBare",  barePrefix,  bareScale,  loop: false, refBare) : null;

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller) return false;
            var sm = controller.layers[0].stateMachine;

            UpsertState(sm, "JumpStartEquipped", eqStart ? eqStart : eqJump, 1.35f);
            UpsertState(sm, "JumpEquipped",      eqJump,                     1.05f);
            UpsertState(sm, "LandEquipped",      eqLand  ? eqLand  : eqJump, 1.35f);
            UpsertState(sm, "SwordAerialA",      eqAerial,                   1.25f);

            UpsertState(sm, "JumpStart",         brStart ? brStart : brJump, 1.35f);
            UpsertState(sm, "Jump",              brJump,                     1.05f);
            UpsertState(sm, "Land",              brLand  ? brLand  : brJump, 1.35f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return true;
        }

        static string DetectHipsPrefix(AnimationClip refClip, string fallback)
        {
            if (!refClip) return fallback;
            foreach (var b in AnimationUtility.GetCurveBindings(refClip))
            {
                if (b.path == "Hips") return "";
                if (b.path.EndsWith("/Hips"))
                    return b.path.Substring(0, b.path.Length - "Hips".Length);
            }
            return fallback;
        }

        static float DetectPosScale(AnimationClip refClip, AnimationClip rawClip, string refSpinePath)
        {
            float posScale = 0.01f;
            if (!refClip || !rawClip) return posScale;
            var gSpineY = AnimationUtility.GetEditorCurve(refClip, EditorCurveBinding.FloatCurve(refSpinePath, typeof(Transform), "m_LocalPosition.y"));
            var rSpineB = AnimationUtility.GetCurveBindings(rawClip).FirstOrDefault(b => b.path.EndsWith("/Spine") && b.propertyName == "m_LocalPosition.y");
            var rSpineY = !string.IsNullOrEmpty(rSpineB.path) ? AnimationUtility.GetEditorCurve(rawClip, rSpineB) : null;
            if (gSpineY != null && rSpineY != null && gSpineY.length > 0 && rSpineY.length > 0)
            {
                float gv = Mathf.Abs(gSpineY.Evaluate(0f));
                float rv = Mathf.Abs(rSpineY.Evaluate(0f));
                if (rv > 1e-5f && gv > 1e-6f) posScale = gv / rv;
            }
            return posScale;
        }

        static AnimationClip BuildCleanClip(AnimationClip rawClip, string assetPath, string clipName, string targetPrefix, float posScale, bool loop, AnimationClip refClip)
        {
            var validPaths = new HashSet<string>();
            if (refClip)
            {
                foreach (var b in AnimationUtility.GetCurveBindings(refClip))
                    if (!string.IsNullOrEmpty(b.path) && !b.propertyName.StartsWith("m_LocalScale"))
                        validPaths.Add(b.path);
            }

            var clean = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (!clean)
            {
                clean = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clean, assetPath);
            }
            else
            {
                clean.ClearCurves();
            }

            clean.frameRate = rawClip.frameRate;
            string hipsPath = targetPrefix + "Hips";

            foreach (var binding in AnimationUtility.GetCurveBindings(rawClip))
            {
                if (string.IsNullOrEmpty(binding.path)) continue;
                bool isRot = binding.propertyName.StartsWith("m_LocalRotation");
                bool isPos = binding.propertyName.StartsWith("m_LocalPosition");
                if (!isRot && !isPos) continue; // NEVER copy m_LocalScale!

                int hipsIdx = binding.path.IndexOf("Hips", StringComparison.Ordinal);
                if (hipsIdx < 0) continue; // NEVER touch Armature root!
                string fromHips = binding.path.Substring(hipsIdx);
                string mappedPath = targetPrefix + fromHips;
                if (validPaths.Count > 0 && !validPaths.Contains(mappedPath)) continue;

                // Keep ONLY rotations on all limbs/spine/head (zero limb stretching!).
                // For Hips m_LocalPosition, keep reference ground height from refClip!
                if (isPos) continue;

                var curve = AnimationUtility.GetEditorCurve(rawClip, binding);
                if (curve == null) continue;
                var mapped = EditorCurveBinding.FloatCurve(mappedPath, binding.type, binding.propertyName);
                AnimationUtility.SetEditorCurve(clean, mapped, curve);
            }

            // Anchor Hips local position cleanly from reference clip so the Warrior never sinks or flies off-axis!
            if (refClip)
            {
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    var b = EditorCurveBinding.FloatCurve(hipsPath, typeof(Transform), "m_LocalPosition." + axis);
                    var refC = AnimationUtility.GetEditorCurve(refClip, b);
                    if (refC != null && refC.length > 0)
                    {
                        float val = refC.Evaluate(0f);
                        var flat = new AnimationCurve(new Keyframe(0f, val), new Keyframe(Mathf.Max(0.1f, rawClip.length), val));
                        AnimationUtility.SetEditorCurve(clean, b, flat);
                    }
                }
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clean);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            AnimationUtility.SetAnimationClipSettings(clean, settings);
            EditorUtility.SetDirty(clean);
            return clean;
        }

        static void UpsertState(AnimatorStateMachine sm, string stateName, AnimationClip clip, float speed)
        {
            if (!clip) return;
            var existing = sm.states.FirstOrDefault(s => s.state.name == stateName).state;
            var st = existing ? existing : sm.AddState(stateName);
            st.motion = clip;
            st.speed = speed;
        }
    }
}
