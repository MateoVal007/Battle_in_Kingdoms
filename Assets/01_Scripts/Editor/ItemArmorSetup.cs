using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ItemArmorSetup
{
    static readonly (string name, float targetSize, float metallic, float smoothness)[] Props =
    {
        ("ItemArmor",    0.95f, 0.45f, 0.42f),
        ("AnimalLife",   0.85f, 0.25f, 0.55f),
        ("ValkiriaLife", 0.85f, 0.25f, 0.55f),
    };

    static ItemArmorSetup()
    {
        EditorApplication.delayCall += EnsureAllProps;
    }

    static void EnsureAllProps()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (var p in Props)
        {
            string fbxPath = $"Assets/07_Models/GameplayProps/{p.name}/{p.name}.fbx";
            string prefabPath = $"Assets/02_Prefabs/Resources/VillageProps/{p.name}.prefab";
            if (!File.Exists(fbxPath)) continue;

            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            bool needsRebuild = !AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)
                || (importer && !importer.bakeAxisConversion);
            if (needsRebuild)
                BuildProp(p.name, p.targetSize, p.metallic, p.smoothness);
        }
    }

    [MenuItem("Battle in Kingdoms/Preparar items 3D (Armadura y Vidas Nivel 3)")]
    public static void BuildAllProps()
    {
        AssetDatabase.Refresh();
        foreach (var p in Props)
            BuildProp(p.name, p.targetSize, p.metallic, p.smoothness);
    }

    static void BuildProp(string propName, float targetSize, float metallic, float smoothness)
    {
        string folder = $"Assets/07_Models/GameplayProps/{propName}/";
        string fbxPath = folder + propName + ".fbx";
        string baseTexPath = folder + propName + "_base.png";
        string normTexPath = folder + propName + "_normal.png";
        string matPath = folder + propName + "_Mat.mat";
        string prefabPath = $"Assets/02_Prefabs/Resources/VillageProps/{propName}.prefab";

        if (!File.Exists(fbxPath))
        {
            Debug.LogWarning("No se encontró " + fbxPath);
            return;
        }

        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (!importer) return;

        // bakeAxisConversion = true bakes Blender Z-up -> Unity Y-up cleanly into vertices so model stands 100% upright facing camera (-Z)!
        importer.bakeAxisConversion = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.meshCompression = ModelImporterMeshCompression.Medium;

        if (File.Exists(baseTexPath))
        {
            var ti = AssetImporter.GetAtPath(baseTexPath) as TextureImporter;
            if (ti)
            {
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
        }
        if (File.Exists(normTexPath))
        {
            var ti = AssetImporter.GetAtPath(normTexPath) as TextureImporter;
            if (ti)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (!mat)
        {
            mat = new Material(litShader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (litShader && mat.shader != litShader)
        {
            mat.shader = litShader;
        }

        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Cull", 0f);

        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
        if (baseTex) mat.SetTexture("_BaseMap", baseTex);

        var normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normTexPath);
        if (normTex)
        {
            mat.SetTexture("_BumpMap", normTex);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale", 0.65f);
        }

        EditorUtility.SetDirty(mat);
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), propName + "_Mat"), mat);
        importer.SaveAndReimport();

        var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (!fbxAsset) return;

        string dir = Path.GetDirectoryName(prefabPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var root = new GameObject(propName);
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
            model.transform.localPosition = Vector3.zero;
            // Preserve FBX upright orientation (with bakeAxisConversion = true, identity faces -Z upright!)
            model.transform.localScale = Vector3.one;

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;

            var bounds = ComputeBounds(model);
            float maxDim = Mathf.Max(0.01f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
            model.transform.localScale *= targetSize / maxDim;
            bounds = ComputeBounds(model);
            model.transform.localPosition -= bounds.center;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"{propName}.prefab generado correctamente (de pie y de frente) en {prefabPath}");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static Bounds ComputeBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
