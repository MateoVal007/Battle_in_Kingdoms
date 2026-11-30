using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class RastanDeathSetup
{
    const string DissolveMatPath = "Assets/Resources/VFX/RastanDeathDissolve.mat";
    const string PillarMatPath = "Assets/Resources/VFX/RastanFirePillar.mat";

    static RastanDeathSetup()
    {
        EditorApplication.delayCall += EnsureMaterials;
    }

    public static void EnsureMaterials()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        string dir = "Assets/Resources/VFX";
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        bool changed = false;
        var dissolveShader = Shader.Find("Kingdoms/RastanDeathDissolve");
        if (dissolveShader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(DissolveMatPath);
            if (!mat)
            {
                mat = new Material(dissolveShader);
                AssetDatabase.CreateAsset(mat, DissolveMatPath);
                changed = true;
            }
            else if (mat.shader != dissolveShader)
            {
                mat.shader = dissolveShader;
                EditorUtility.SetDirty(mat);
                changed = true;
            }
        }

        var pillarShader = Shader.Find("Kingdoms/RastanFirePillar");
        if (pillarShader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(PillarMatPath);
            if (!mat)
            {
                mat = new Material(pillarShader);
                AssetDatabase.CreateAsset(mat, PillarMatPath);
                changed = true;
            }
            else if (mat.shader != pillarShader)
            {
                mat.shader = pillarShader;
                EditorUtility.SetDirty(mat);
                changed = true;
            }
        }

        if (changed) AssetDatabase.SaveAssets();
    }
}
