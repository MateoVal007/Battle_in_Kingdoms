using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kingdoms.Village.Editor
{
    /// <summary>
    /// Automatically builds the URP Lit material and Resources prefab for the new stylized Level 1 Mountain
    /// (`Assets/07_Models/MountainNew/MountainNew.fbx`), unit-height normalized (base at Y=0, summit at Y=1).
    /// </summary>
    [InitializeOnLoad]
    public static class MountainNewSetup
    {
        const string PrefKey    = "BIK_MountainNew_v1";
        const string FbxPath    = "Assets/07_Models/MountainNew/MountainNew.fbx";
        const string BaseTex    = "Assets/07_Models/MountainNew/Textures/MountainNew_BaseColor.png";
        const string NormTex    = "Assets/07_Models/MountainNew/Textures/MountainNew_Normal.png";
        const string MatPath    = "Assets/07_Models/MountainNew/MountainNewMat.mat";
        const string PrefabPath = "Assets/Resources/MountainNewVisual.prefab";

        static MountainNewSetup()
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

        [MenuItem("Battle in Kingdoms/Nivel 1/Actualizar Nueva Montaña (MountainNew)")]
        public static void SetupMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SetupQuiet())
            {
                EditorPrefs.SetBool(PrefKey, true);
                Debug.Log("MOUNTAIN_NEW_OK: Prefab actualizado en " + PrefabPath);
            }
        }

        static bool SetupQuiet()
        {
            if (!File.Exists(FbxPath)) return false;

            var normImp = AssetImporter.GetAtPath(NormTex) as TextureImporter;
            if (normImp && normImp.textureType != TextureImporterType.NormalMap)
            {
                normImp.textureType = TextureImporterType.NormalMap;
                normImp.SaveAndReimport();
            }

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
                mat.SetFloat("_BumpScale", 0.95f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic", 0.02f);
            mat.SetFloat("_Smoothness", 0.18f);
            EditorUtility.SetDirty(mat);

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            var root = new GameObject("MountainNewVisual");
            try
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                inst.name = "MountainMesh";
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
