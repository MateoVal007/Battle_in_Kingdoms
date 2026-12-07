using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.Platformer3D.Editor
{
    /// <summary>
    /// Creates and opens the playable 3D Mario-Galaxy-inspired Platformer prototype scene
    /// (`Assets/00_Scenes/Plataformas3D_Prueba.unity`) and registers it in Build Settings.
    /// </summary>
    [InitializeOnLoad]
    public static class Platformer3DSceneSetup
    {
        const string PrefKey = "BIK_Platformer3D_Scene_v1";
        public const string ScenePath = "Assets/00_Scenes/Plataformas3D_Prueba.unity";

        static Platformer3DSceneSetup()
        {
            if (Application.isBatchMode) return;
            if (EditorPrefs.GetBool(PrefKey, false) && System.IO.File.Exists(ScenePath)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                EnsureSceneExists(openScene: false);
                EditorPrefs.SetBool(PrefKey, true);
            };
        }

        [MenuItem("Battle in Kingdoms/Prueba Plataformas 3D (Mario Galaxy)")]
        public static void CreateAndOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Sal de Play Mode primero para abrir Plataformas3D_Prueba.");
                return;
            }
            EnsureSceneExists(openScene: true);
            EditorPrefs.SetBool(PrefKey, true);
        }

        static void EnsureSceneExists(bool openScene)
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                var prevScenePath = SceneManager.GetActiveScene().path;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                var mgrGo = new GameObject("Prototipo Plataformas 3D (Mario Galaxy)");
                mgrGo.AddComponent<Platformer3DManager>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                EnsureInBuildSettings(ScenePath);
                AssetDatabase.Refresh();
                Debug.Log($"PLATAFORMAS_3D_OK · Escena creada en {ScenePath}");
                if (!openScene && !string.IsNullOrEmpty(prevScenePath) && System.IO.File.Exists(prevScenePath))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
                return;
            }

            EnsureInBuildSettings(ScenePath);
            if (openScene)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        static void EnsureInBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
