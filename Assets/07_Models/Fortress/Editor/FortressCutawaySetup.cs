using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kingdoms.Village.Editor
{
    /// <summary>
    /// Automatically builds the double-sided URP stone material and Resources prefab for the 2D Cutaway Fortress
    /// (`Assets/07_Models/Fortress/FortressCutaway.fbx`) used at the Level 1 finale!
    /// </summary>
    [InitializeOnLoad]
    public static class FortressCutawaySetup
    {
        const string PrefKey   = "BIK_FortressCutaway_v1";
        const string FbxPath   = "Assets/07_Models/Fortress/FortressCutaway.fbx";
        const string BaseTex   = "Assets/07_Models/Fortress/Textures/Fortress_BaseColor.png";
        const string NormTex   = "Assets/07_Models/Fortress/Textures/Fortress_Normal.png";
        const string MatPath   = "Assets/07_Models/Fortress/FortressCutawayMat.mat";
        const string PrefabPath = "Assets/Resources/FortressCutawayVisual.prefab";

        static FortressCutawaySetup()
        {
            if (Application.isBatchMode) return;
            if (EditorPrefs.GetBool(PrefKey, false) && File.Exists(PrefabPath)) return;
            EditorApplication.update += WaitAndSetup;
        }

        static void WaitAndSetup()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            EditorApplication.update -= WaitAndSetup;
            if (SetupQuiet())
                EditorPrefs.SetBool(PrefKey, true);
        }

        [MenuItem("Battle in Kingdoms/Nivel 1/Actualizar Fortaleza 2D (FortressCutaway)")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SetupQuiet())
            {
                EditorPrefs.SetBool(PrefKey, true);
                Debug.Log("FORTRESS_CUTAWAY_OK: Prefab actualizado en " + PrefabPath);
            }
        }

        static bool SetupQuiet()
        {
            if (!File.Exists(FbxPath)) return false;

            // Ensure Normal Map texture is imported properly
            var normImp = AssetImporter.GetAtPath(NormTex) as TextureImporter;
            if (normImp && normImp.textureType != TextureImporterType.NormalMap)
            {
                normImp.textureType = TextureImporterType.NormalMap;
                normImp.SaveAndReimport();
            }

            // Ensure FBX uses clean scale and no unwanted animation
            var fbxImp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (fbxImp)
            {
                bool dirty = false;
                if (fbxImp.animationType != ModelImporterAnimationType.None) { fbxImp.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (fbxImp.importAnimation) { fbxImp.importAnimation = false; dirty = true; }
                if (fbxImp.addCollider) { fbxImp.addCollider = false; dirty = true; }
                if (dirty) fbxImp.SaveAndReimport();
            }

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (!modelAsset) return false;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else
            {
                mat.shader = shader;
            }

            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseTex);
            var normMap = AssetDatabase.LoadAssetAtPath<Texture2D>(NormTex);

            if (baseMap)
            {
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetTexture("_MainTex", baseMap);
            }
            mat.SetColor("_BaseColor", Color.white);
            if (normMap)
            {
                mat.SetTexture("_BumpMap", normMap);
                mat.SetFloat("_BumpScale", 0.9f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic", 0.04f);
            mat.SetFloat("_Smoothness", 0.24f);
            // Render BOTH sides so the interior cutaway walls are always crisp & solid!
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            var root = new GameObject("FortressCutawayVisual");
            try
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                inst.name = "FortressMesh";
                inst.transform.SetParent(root.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            return true;
        }
    }
}
