using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CofreAbiertoSetup
{
    const string Folder = "Assets/07_Models/GameplayProps/CofreAbierto/";
    const string FbxPath = Folder + "CofreAbierto.fbx";
    const string AlbedoPath = Folder + "CofreAbierto_Tex_0.png";
    const string NormalPath = Folder + "CofreAbierto_Tex_2.png";
    const string MatPath = Folder + "CofreAbierto_Mat.mat";
    const string PrefabPath = "Assets/02_Prefabs/Resources/VillageProps/CofreAbierto.prefab";
    const string GuardKey = "BIK_CofreAbiertoSetup_v1";

    static CofreAbiertoSetup()
    {
        EditorApplication.update += TryAutoSetup;
    }

    static void TryAutoSetup()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        EditorApplication.update -= TryAutoSetup;

        if (SessionState.GetBool(GuardKey, false)) return;
        if (!File.Exists(FbxPath)) return;
        SessionState.SetBool(GuardKey, true);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            BuildCofreAbierto();
    }

    [MenuItem("Battle in Kingdoms/Preparar Cofre Abierto (BoxOpen)")]
    public static void BuildCofreAbierto()
    {
        if (!File.Exists(FbxPath))
        {
            Debug.LogWarning("No se encontró " + FbxPath);
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        if (File.Exists(AlbedoPath))
        {
            var ti = AssetImporter.GetAtPath(AlbedoPath) as TextureImporter;
            if (ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        if (File.Exists(NormalPath))
        {
            var ti = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
            if (ti)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (!mat)
        {
            mat = new Material(litShader);
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        else if (litShader && mat.shader != litShader)
        {
            mat.shader = litShader;
        }

        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0.35f);
        mat.SetFloat("_Smoothness", 0.48f);
        mat.SetFloat("_Cull", 0f);
        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
        if (alb) mat.SetTexture("_BaseMap", alb);
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
        if (nrm)
        {
            mat.SetTexture("_BumpMap", nrm);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale", 0.75f);
        }
        EditorUtility.SetDirty(mat);

        var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (imp)
        {
            imp.bakeAxisConversion = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importAnimation = false;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "CofreAbierto_Mat"), mat);
            imp.SaveAndReimport();
        }

        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (!fbx) return;

        string dir = Path.GetDirectoryName(PrefabPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

        var root = new GameObject("CofreAbierto");
        try
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            inst.name = "Mesh";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("COFRE_ABIERTO_SETUP_OK: " + PrefabPath);
    }
}
