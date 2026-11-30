using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

[InitializeOnLoad]
public static class EnemyWhipSetup
{
    const string Folder = "Assets/05_Characters/EnemyWhip/";
    const string FbxPath = Folder + "Enemy_Whip_Animado.fbx";
    const string BaseTexPath = Folder + "EnemyWhip_base.png";
    const string NormTexPath = Folder + "EnemyWhip_normal.png";
    const string BodyMatPath = Folder + "EnemyWhip_Mat.mat";
    const string WhipMatPath = Folder + "WhipLeatherChain_Mat.mat";
    const string ControllerPath = Folder + "EnemyWhip.controller";
    const string PrefabPath = "Assets/02_Prefabs/Resources/VillageWhipVisual.prefab";

    static EnemyWhipSetup()
    {
        EditorApplication.delayCall += EnsureWhipPrefab;
    }

    static void EnsureWhipPrefab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FbxPath)) return;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing
            && AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            && existing.transform.Find("WhipModelGrounded_v2") != null)
            return;
        BuildEnemyWhip();
    }

    [MenuItem("Battle in Kingdoms/Preparar Caballero del Látigo (Enemy_Whip)")]
    public static void BuildEnemyWhip()
    {
        if (!File.Exists(FbxPath))
        {
            Debug.LogError("No se encontró " + FbxPath);
            return;
        }

        AssetDatabase.Refresh();

        // 1) Configure textures
        if (File.Exists(BaseTexPath))
        {
            var ti = AssetImporter.GetAtPath(BaseTexPath) as TextureImporter;
            if (ti)
            {
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
        }
        if (File.Exists(NormTexPath))
        {
            var ti = AssetImporter.GetAtPath(NormTexPath) as TextureImporter;
            if (ti)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        // 2) Create URP Lit materials for armored body and 24-link leather-chain whip
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        var bodyMat = EnsureMaterial(BodyMatPath, litShader);
        bodyMat.SetColor("_BaseColor", Color.white);
        bodyMat.SetFloat("_Metallic", 0.55f);
        bodyMat.SetFloat("_Smoothness", 0.52f);
        bodyMat.SetFloat("_Cull", 0f);
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseTexPath);
        if (baseTex) bodyMat.SetTexture("_BaseMap", baseTex);
        var normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormTexPath);
        if (normTex)
        {
            bodyMat.SetTexture("_BumpMap", normTex);
            bodyMat.EnableKeyword("_NORMALMAP");
            bodyMat.SetFloat("_BumpScale", 0.7f);
        }
        EditorUtility.SetDirty(bodyMat);

        var whipMat = EnsureMaterial(WhipMatPath, litShader);
        whipMat.SetColor("_BaseColor", new Color(0.28f, 0.16f, 0.09f));
        whipMat.SetFloat("_Metallic", 0.38f);
        whipMat.SetFloat("_Smoothness", 0.45f);
        whipMat.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(whipMat);

        // 3) Configure FBX ModelImporter as Generic (preserves all 24 animated whip chain bones!)
        var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (!importer) return;

        importer.bakeAxisConversion = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.meshCompression = ModelImporterMeshCompression.Medium;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "EnemyWhip_Mat"), bodyMat);
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "WhipLeatherChain_Mat"), whipMat);

        var defaultClips = importer.defaultClipAnimations;
        if (defaultClips != null && defaultClips.Length > 0)
        {
            for (int i = 0; i < defaultClips.Length; i++)
            {
                bool loop = defaultClips[i].name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0
                         || defaultClips[i].name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0;
                defaultClips[i].loopTime = loop;
            }
            importer.clipAnimations = defaultClips;
        }
        importer.SaveAndReimport();

        // 4) Build AnimatorController with exact VillageEnemyVisual state names
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        foreach (var child in sm.states.ToArray()) sm.RemoveState(child.state);

        var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
            .OfType<AnimationClip>()
            .Where(c => c && !c.name.StartsWith("__preview__"))
            .ToArray();

        AnimationClip FindClip(string token) =>
            clips.FirstOrDefault(c => c.name.EndsWith(token, StringComparison.OrdinalIgnoreCase))
            ?? clips.FirstOrDefault(c => c.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);

        AddState(sm, "Idle",   FindClip("Whip_Idle"),   1.0f, true);
        AddState(sm, "Walk",   FindClip("Whip_Walk"),   1.15f, false);
        AddState(sm, "Attack", FindClip("Whip_Attack"), 1.15f, false);
        AddState(sm, "Hit",    FindClip("Whip_Hit"),    1.0f, false);
        AddState(sm, "Fall",   FindClip("Whip_Fall"),   1.0f, false);
        EditorUtility.SetDirty(controller);

        // 5) Build VillageWhipVisual.prefab in Resources
        var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (!fbxAsset) return;

        string dir = Path.GetDirectoryName(PrefabPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

        var root = new GameObject("Caballero del Látigo · Visual");
        try
        {
            var visual = root.AddComponent<VillageEnemyVisual>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
            model.name = "WhipModelGrounded_v2";
            model.transform.localPosition = Vector3.zero;
            // Blender FBX faces -Y -> -Z in Unity; rotate 180 deg so front faces +Z matching VillageEnemyVisual!
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.transform.localScale = Vector3.one;

            // Compute exact local bounds across skinned/mesh renderers to normalize height (2.28m) and ground boots at Y = 0
            Bounds localBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                foreach (var v in baked.vertices)
                {
                    Vector3 lp = root.transform.InverseTransformPoint(smr.transform.TransformPoint(v));
                    if (!hasBounds) { localBounds = new Bounds(lp, Vector3.zero); hasBounds = true; }
                    else localBounds.Encapsulate(lp);
                }
                UnityEngine.Object.DestroyImmediate(baked);
            }
            if (hasBounds && localBounds.size.y > 0.1f)
            {
                float targetHeight = 2.28f;
                float s = targetHeight / localBounds.size.y;
                model.transform.localScale = Vector3.one * s;
                model.transform.localPosition = new Vector3(0f, -localBounds.min.y * s, 0f);
            }
            else
            {
                model.transform.localScale = Vector3.one * 1.05f;
            }

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.IndexOf("Whip", StringComparison.OrdinalIgnoreCase) >= 0
                    && r.name.IndexOf("Flexible", StringComparison.OrdinalIgnoreCase) >= 0)
                    r.sharedMaterial = whipMat;
                else
                    r.sharedMaterial = bodyMat;
            }

            var anim = model.GetComponent<Animator>();
            if (!anim) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            visual.animator = anim;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("VillageWhipVisual.prefab generado correctamente con 5 clips y látigo de 24 huesos.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static Material EnsureMaterial(string path, Shader shader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader && mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    static void AddState(AnimatorStateMachine sm, string name, AnimationClip clip, float speed, bool isDefault)
    {
        var st = sm.AddState(name);
        st.motion = clip;
        st.speed = speed;
        if (isDefault) sm.defaultState = st;
    }
}
