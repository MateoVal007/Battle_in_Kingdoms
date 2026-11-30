using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kingdoms.Menu
{
    // Global Pause Menu (Esc) available automatically in Level 1, Level 2, and Level 3.
    // Lets players resume, restart (local), leave online room cleanly back to Main Menu, or quit the game.
    public sealed class BattlePauseMenu : MonoBehaviour
    {
        public static BattlePauseMenu Instance { get; private set; }
        public static bool IsPaused => Instance && Instance.isOpen;

        bool isOpen;
        MainMenuTheme theme;
        Texture2D dimTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance) return;
            var go = new GameObject("BattlePauseMenu");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<BattlePauseMenu>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SetOpen(false);
        }

        static bool IsGameplayScene()
        {
            string name = SceneManager.GetActiveScene().name;
            return !string.Equals(name, "MenuPrincipal", System.StringComparison.OrdinalIgnoreCase);
        }

        static bool HasActiveOnlineRunner(out int playerCount, out string sessionName)
        {
            playerCount = 0;
            sessionName = BattleMatchConfig.RoomCode;
            var runners = FindObjectsByType<NetworkRunner>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var r in runners)
            {
                if (r && r.IsRunning)
                {
                    playerCount = r.ActivePlayers.Count();
                    if (r.SessionInfo.IsValid && !string.IsNullOrEmpty(r.SessionInfo.Name))
                        sessionName = r.SessionInfo.Name;
                    return true;
                }
            }
            return BattleMatchConfig.IsOnline && BattleMatchConfig.LaunchedFromMenu;
        }

        public void Toggle()
        {
            if (!IsGameplayScene()) return;
            SetOpen(!isOpen);
        }

        public void SetOpen(bool open)
        {
            isOpen = open && IsGameplayScene();
            bool online = HasActiveOnlineRunner(out _, out _);
            // Pause simulation locally; keep running in online co-op so Photon Fusion never times out!
            Time.timeScale = (isOpen && !online) ? 0f : 1f;
        }

        void Update()
        {
            if (!IsGameplayScene())
            {
                if (isOpen) SetOpen(false);
                return;
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                Toggle();
        }

        void OnGUI()
        {
            if (!IsGameplayScene()) return;
            if (theme == null) theme = new MainMenuTheme();
            if (!dimTex)
            {
                dimTex = new Texture2D(2, 2);
                var c = new Color(0.02f, 0.02f, 0.04f, 0.72f);
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++) dimTex.SetPixel(x, y, c);
                dimTex.Apply();
            }

            const float vw = 1280f;
            const float vh = 720f;
            var prev = GUI.matrix;
            int prevDepth = GUI.depth;
            GUI.depth = -200;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / vw, Screen.height / vh, 1f));

            try
            {
                if (!isOpen)
                {
                    // Discrete top-center-right Pause button (never overlaps HUD panels!)
                    if (GUI.Button(new Rect(vw * 0.5f - 54f, 4f, 108f, 24f), "Pausa (Esc)", theme.SmallBtn))
                        SetOpen(true);
                    return;
                }

                // Fullscreen dim overlay
                GUI.DrawTexture(new Rect(0f, 0f, vw, vh), dimTex);

                bool online = HasActiveOnlineRunner(out int players, out string room);
                float pw = 430f;
                float ph = online ? 328f : 368f;
                Rect box = new Rect((vw - pw) * 0.5f, (vh - ph) * 0.5f, pw, ph);
                GUI.Box(box, "", theme.Panel);

                float x = box.x + 28f;
                float w = box.width - 56f;
                float y = box.y + 22f;

                var headerCenter = new GUIStyle(theme.SectionHeader) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
                GUI.Label(new Rect(x, y, w, 30f), "PAUSA", headerCenter);
                y += 34f;

                GUI.DrawTexture(new Rect(x + 20f, y, w - 40f, 2f), theme.TexAccentGold);
                y += 12f;

                var infoCenter = new GUIStyle(online ? theme.BadgeCyan : theme.Muted) { alignment = TextAnchor.MiddleCenter };
                string sub = online
                    ? $"Online · Sala {room} · Jugadores: {players}/2"
                    : "Partida local · Juego en pausa";
                GUI.Label(new Rect(x, y, w, 24f), sub, infoCenter);
                y += 36f;

                if (GUI.Button(new Rect(x, y, w, 46f), "CONTINUAR", theme.PrimaryBtn))
                    SetOpen(false);
                y += 58f;

                if (!online)
                {
                    if (GUI.Button(new Rect(x, y, w, 44f), "REINICIAR NIVEL", theme.SecondaryBtn))
                    {
                        SetOpen(false);
                        Time.timeScale = 1f;
                        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    }
                    y += 56f;
                }

                string exitMenuText = online ? "SALIR DE LA SALA (MENÚ)" : "VOLVER AL MENÚ PRINCIPAL";
                if (GUI.Button(new Rect(x, y, w, 44f), exitMenuText, theme.SecondaryBtn))
                {
                    SetOpen(false);
                    BattleCampaignFlow.ReturnToMainMenu();
                }
                y += 56f;

                if (GUI.Button(new Rect(x, y, w, 42f), "SALIR DEL JUEGO", theme.DangerBtn))
                {
                    SetOpen(false);
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }
            }
            finally
            {
                GUI.depth = prevDepth;
                GUI.matrix = prev;
            }
        }
    }
}
