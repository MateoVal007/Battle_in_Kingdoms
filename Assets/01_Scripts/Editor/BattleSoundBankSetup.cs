using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class BattleSoundBankSetup
{
    const string AutoKey = "BIK_BattleSoundBank_v7";
    const string SoundsFolder = "Assets/09_Sounds";
    const string BankPath = "Assets/Resources/BattleSoundBank.asset";

    static BattleSoundBankSetup()
    {
        if (Application.isBatchMode) return;
        if (EditorPrefs.GetBool(AutoKey, false) && File.Exists(BankPath)) return;
        EditorApplication.update += WaitAndBuild;
    }

    static void WaitAndBuild()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        EditorApplication.update -= WaitAndBuild;
        RebuildBank();
        EditorPrefs.SetBool(AutoKey, true);
    }

    static string SanitizeSoundKey(string rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return string.Empty;
        return rawName.Replace("(", "").Replace(")", "").Replace(" ", "").Replace("-", "").Replace("_", "");
    }

    [MenuItem("Battle in Kingdoms/Audio/Actualizar Banco de Sonidos (09_Sounds)")]
    public static void RebuildBank()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        // Recreate cleanly so the asset references BattleSoundBank.cs's exact script GUID!
        if (File.Exists(BankPath))
            AssetDatabase.DeleteAsset(BankPath);

        var bank = ScriptableObject.CreateInstance<BattleSoundBank>();
        AssetDatabase.CreateAsset(bank, BankPath);

        var list = new List<BattleSoundEntry>();
        var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SoundsFolder });
        var byName = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        var bySanitized = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (!clip) continue;
            string fn = Path.GetFileNameWithoutExtension(p);
            byName[fn] = clip;
            bySanitized[SanitizeSoundKey(fn)] = clip;
        }

        foreach (BattleSfx sfx in Enum.GetValues(typeof(BattleSfx)))
        {
            string key = sfx.ToString();
            if (byName.TryGetValue(key, out var clip) || bySanitized.TryGetValue(SanitizeSoundKey(key), out clip))
            {
                list.Add(new BattleSoundEntry { id = sfx, clip = clip });
            }
            else
            {
                Debug.LogWarning($"BattleSoundBank: no se encontro AudioClip para '{sfx}' en {SoundsFolder}");
            }
        }

        bank.entries = list.ToArray();
        byName.TryGetValue("MusicMenuP", out bank.menuMusic);
        byName.TryGetValue("Level1Music", out bank.level1Music);
        byName.TryGetValue("Level2Music", out bank.level2Music);
        byName.TryGetValue("Level3Music", out bank.level3Music);
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        int musicCount = (bank.menuMusic ? 1 : 0) + (bank.level1Music ? 1 : 0) + (bank.level2Music ? 1 : 0) + (bank.level3Music ? 1 : 0);
        Debug.Log($"BATTLE_SOUND_BANK_OK: {list.Count} sonidos y {musicCount} musicas registrados en {BankPath}");
    }
}
