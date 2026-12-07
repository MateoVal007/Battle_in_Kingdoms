using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class BattleBuildTool
{
    const string AutoBuildKey = "BIK_AutoBuildWin64_v7";

    static readonly string[] CampaignScenes =
    {
        "Assets/00_Scenes/MenuPrincipal.unity",
        "Assets/00_Scenes/Pueblo_Online.unity",
        "Assets/00_Scenes/Pueblo_01_Blockout.unity",
        "Assets/00_Scenes/Supervivencia_02.unity",
        "Assets/00_Scenes/ShootEmUp_03.unity"
    };

    static BattleBuildTool()
    {
        if (Application.isBatchMode) return;
        if (EditorPrefs.GetBool(AutoBuildKey, false)) return;
        EditorApplication.update += WaitAndRunAutoBuild;
    }

    static void WaitAndRunAutoBuild()
    {
        if (EditorPrefs.GetBool(AutoBuildKey, false))
        {
            EditorApplication.update -= WaitAndRunAutoBuild;
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= WaitAndRunAutoBuild;
        EditorPrefs.SetBool(AutoBuildKey, true);
        BuildWin64();
    }

    [MenuItem("Battle in Kingdoms/Compilar Build Windows (Win64)")]
    public static void BuildWin64()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Sal de Play Mode antes de compilar la build.");
            return;
        }

        // 1. Apply latest Level 1 upright walkable RockRamps + enemy animations (including EnemyDagger & GiantEnemy)
        try { VillageNightAndFortressSetup.ApplyAll(); }
        catch (Exception e) { Debug.LogWarning("[BattleBuildTool] Aviso en VillageNightAndFortressSetup: " + e.Message); }

        try { EnemyAnimationsRefreshSetup.RefreshAllFourEnemies(); }
        catch (Exception e) { Debug.LogWarning("[BattleBuildTool] Aviso en EnemyAnimationsRefreshSetup: " + e.Message); }

        try { Kingdoms.ShootEmUp.Editor.EnemyToadSetup.SetupAll(silent: true); }
        catch (Exception e) { Debug.LogWarning("[BattleBuildTool] Aviso en EnemyToadSetup: " + e.Message); }

        try { CofreAbiertoSetup.BuildCofreAbierto(); }
        catch (Exception e) { Debug.LogWarning("[BattleBuildTool] Aviso en CofreAbiertoSetup: " + e.Message); }

        AssetDatabase.SaveAssets();

        // 2. Sync EditorBuildSettings with all 5 campaign scenes in exact order
        var validScenes = CampaignScenes.Where(File.Exists).ToArray();
        EditorBuildSettings.scenes = validScenes
            .Select(p => new EditorBuildSettingsScene(p, true))
            .ToArray();

        string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "BattleInKingdoms_Win64"));
        Directory.CreateDirectory(buildDir);
        string dataDir = Path.Combine(buildDir, "Battle in Kingdoms_Data");
        if (Directory.Exists(dataDir))
        {
            // Remove stale level* binaries so Unity writes 100% fresh, uncorrupted scene files!
            foreach (var oldLvl in Directory.GetFiles(dataDir, "level*"))
            {
                try { File.Delete(oldLvl); } catch { }
            }
        }
        string exePath = Path.Combine(buildDir, "Battle in Kingdoms.exe");

        var opts = new BuildPlayerOptions
        {
            scenes = validScenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CleanBuildCache
        };

        Debug.Log($"[BattleBuildTool] Compilando {validScenes.Length} escenas en: {exePath}");
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"BATTLE_BUILD_SUCCESS: {exePath} ({summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalTime.TotalSeconds:F1}s, warnings={summary.totalWarnings})");
            if (!Application.isBatchMode)
                EditorUtility.RevealInFinder(exePath);
        }
        else
        {
            Debug.LogError($"BATTLE_BUILD_FAILED: result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
        }
    }
}
