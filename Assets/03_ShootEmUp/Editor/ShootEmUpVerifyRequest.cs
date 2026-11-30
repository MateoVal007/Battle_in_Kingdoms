using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kingdoms.ShootEmUp.Editor
{
    [InitializeOnLoad]
    public static class ShootEmUpVerifyRequest
    {
        const string RequestFile = "Docs/shootemup-verify.request";
        const string KeyActive = "ShootEmUpVerifyActive";
        const string KeyReport = "ShootEmUpVerifyReport";
        const string KeyShots = "ShootEmUpVerifyShots";

        static double nextPoll;

        static ShootEmUpVerifyRequest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.delayCall += CheckPending;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll
                || EditorApplication.isCompiling
                || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            CheckPending();
        }

        static void CheckPending()
        {
            if (!File.Exists(RequestFile)) return;
            string[] lines = File.ReadAllLines(RequestFile);
            File.Delete(RequestFile);

            string report = lines.Length > 0 ? lines[0].Trim() : "";
            string shots = lines.Length > 1 ? lines[1].Trim() : "";

            ShootEmUpBuilder.BuildInternal();
            EditorSceneManager.OpenScene(ShootEmUpBuilder.ScenePath, OpenSceneMode.Single);

            SessionState.SetString(KeyReport, report);
            SessionState.SetString(KeyShots, shots);
            SessionState.SetBool(KeyActive, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Verificar Nivel 3 en Play Mode")]
        public static void RunMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ShootEmUpBuilder.BuildInternal();
            EditorSceneManager.OpenScene(ShootEmUpBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetString(KeyReport, "");
            SessionState.SetString(KeyShots, "");
            SessionState.SetBool(KeyActive, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(KeyActive, false))
            {
                SessionState.SetBool(KeyActive, false);
                var go = new GameObject("Nivel3 · Verificación Automática");
                var smoke = go.AddComponent<ShootEmUpSmoke>();
                smoke.reportPath = SessionState.GetString(KeyReport, "");
                smoke.shotsFolder = SessionState.GetString(KeyShots, "");
            }
        }
    }
}
