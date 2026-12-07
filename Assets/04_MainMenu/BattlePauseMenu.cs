using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kingdoms.Menu
{
    /// <summary>
    /// Global Pause Menu (Esc) available automatically in Level 1, Level 2, and Level 3:
    /// - Resume, Audio Volume Sliders (Master / Music / SFX), Controls by level, Restart from Checkpoint,
    ///   Return to Main Menu, and Quit.
    /// - Enforces Online Co-op DOUBLE CONFIRMATION (Paso 1/2 -> Paso 2/2) before restarting from checkpoint,
    ///   leaving the online room, or quitting the game so nobody accidentally discards a co-op session!
    /// </summary>
    public sealed class BattlePauseMenu : MonoBehaviour
    {
        enum PauseSubView { Main, Controls, Audio, ConfirmOnline }
        enum PendingAction { None, RestartCheckpoint, ExitToMenu, QuitGame }

        public static BattlePauseMenu Instance { get; private set; }
        public static bool IsPaused => Instance && Instance.isOpen;

        bool isOpen;
        PauseSubView subView = PauseSubView.Main;
        PendingAction pendingAction = PendingAction.None;
        int confirmStep; // 1 = first confirmation, 2 = final confirmation
        int controlsTab;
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
            subView = PauseSubView.Main;
            pendingAction = PendingAction.None;
            confirmStep = 0;
            if (isOpen)
            {
                string sn = SceneManager.GetActiveScene().name;
                controlsTab = sn.Contains("ShootEmUp") ? 2 : sn.Contains("Supervivencia") ? 1 : 0;
            }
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
            if (VillageIntroDialogue.IsActive
                || Kingdoms.Survival.SurvivalIntroDialogue.IsActive
                || Kingdoms.ShootEmUp.ShootEmUpIntroDialogue.IsActive)
                return;

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (isOpen && subView != PauseSubView.Main)
                {
                    subView = PauseSubView.Main;
                    pendingAction = PendingAction.None;
                    confirmStep = 0;
                }
                else
                {
                    Toggle();
                }
            }
        }

        void RequestAction(PendingAction action, bool online)
        {
            if (online)
            {
                pendingAction = action;
                confirmStep = 1;
                subView = PauseSubView.ConfirmOnline;
                return;
            }
            ExecuteAction(action);
        }

        void ExecuteAction(PendingAction action)
        {
            SetOpen(false);
            Time.timeScale = 1f;
            switch (action)
            {
                case PendingAction.RestartCheckpoint:
                    RestartCurrentLevelAtCheckpoint();
                    break;
                case PendingAction.ExitToMenu:
                    BattleCampaignFlow.ReturnToMainMenu();
                    break;
                case PendingAction.QuitGame:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        static void RestartCurrentLevelAtCheckpoint()
        {
            var village = FindAnyObjectByType<VillageGame>();
            if (village)
            {
                if (VillageOnline.CanSimulate)
                {
                    village.warrior.Revive(village.SafeSpawn(village.checkpoint), 100);
                    village.mage.Revive(village.SafeSpawn(village.checkpoint + 2f), 100);
                    village.notice = "Reiniciado desde el último checkpoint.";
                    return;
                }
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            var shoot = FindAnyObjectByType<Kingdoms.ShootEmUp.ShootEmUpManager>();
            if (shoot && !shoot.externalClientMode)
            {
                shoot.RestartFromBeginning();
                return;
            }

            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void DrawOnlineDoubleConfirm(Rect box, string room, int players)
        {
            GUI.Box(box, "", theme.Panel);
            float x = box.x + 26f;
            float w = box.width - 52f;
            float y = box.y + 22f;

            string actionName = pendingAction switch
            {
                PendingAction.RestartCheckpoint => "REINICIAR DESDE CHECKPOINT",
                PendingAction.ExitToMenu => "VOLVER AL MENÚ PRINCIPAL",
                PendingAction.QuitGame => "SALIR DEL JUEGO",
                _ => "ACCIÓN"
            };

            var hdr = new GUIStyle(theme.SectionHeader) { alignment = TextAnchor.MiddleCenter, fontSize = 19 };
            BattleUIStyles.SetTextColor(hdr, new Color(1.0f, 0.78f, 0.28f));
            GUI.Label(new Rect(x, y, w, 28f), $"CONFIRMACIÓN ONLINE ({confirmStep}/2)", hdr);
            y += 32f;
            GUI.DrawTexture(new Rect(x + 16f, y, w - 32f, 2f), theme.TexAccentCrimson);
            y += 14f;

            var sub = BattleUIStyles.NoHover(new GUIStyle(theme.BadgeCyan) { alignment = TextAnchor.MiddleCenter });
            string roomLabel = BattleMatchConfig.IsPublicRoom ? "Sala Pública" : $"Sala {room}";
            GUI.Label(new Rect(x, y, w, 22f), $"{roomLabel} · {players}/2 jugadores conectados", sub);
            y += 30f;

            var body = BattleUIStyles.NoHover(new GUIStyle(theme.Label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 14, richText = true });
            string msg = confirmStep == 1
                ? $"Vas a ejecutar:\n<b>{actionName}</b>\n\nEsto descartará el progreso actual de la sesión cooperativa online. ¿Deseas continuar?"
                : $"SEGUNDA CONFIRMACIÓN (2/2):\n¿Seguro que quieres <b>{actionName}</b> ahora mismo? Esta acción no se puede deshacer.";
            GUI.Label(new Rect(x, y, w, 96f), msg, body);
            y += 108f;

            string confirmLabel = confirmStep == 1 ? "CONFIRMAR (1/2) →" : "SÍ, EJECUTAR AHORA (2/2)";
            if (GUI.Button(new Rect(x, y, w, 46f), confirmLabel, confirmStep == 1 ? theme.PrimaryBtn : theme.DangerBtn))
            {
                if (confirmStep == 1)
                {
                    confirmStep = 2;
                    BattleSoundManager.Play(BattleSfx.ShieldImpact, 0.65f, 0.02f, 0f);
                }
                else
                {
                    ExecuteAction(pendingAction);
                }
            }
            y += 56f;

            if (GUI.Button(new Rect(x, y, w, 40f), "CANCELAR Y VOLVER A PAUSA", theme.SecondaryBtn))
            {
                subView = PauseSubView.Main;
                pendingAction = PendingAction.None;
                confirmStep = 0;
            }
        }

        void OnGUI()
        {
            if (!IsGameplayScene()) return;
            BattleUIStyles.LockSkinLabels();
            if (theme == null) theme = new MainMenuTheme();
            if (!dimTex)
            {
                dimTex = new Texture2D(2, 2);
                var c = new Color(0.02f, 0.02f, 0.04f, 0.74f);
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
                    if (GUI.Button(new Rect(vw * 0.5f - 54f, 4f, 108f, 24f), "Pausa (Esc)", theme.SmallBtn))
                        SetOpen(true);
                    return;
                }

                GUI.DrawTexture(new Rect(0f, 0f, vw, vh), dimTex);

                if (subView == PauseSubView.Controls)
                {
                    Rect cbox = new Rect((vw - 680f) * 0.5f, (vh - 510f) * 0.5f, 680f, 510f);
                    GUI.Box(cbox, "", theme.Panel);
                    BattleControlsPanel.Draw(cbox, theme, ref controlsTab, () => subView = PauseSubView.Main);
                    return;
                }

                if (subView == PauseSubView.Audio)
                {
                    Rect abox = new Rect((vw - 560f) * 0.5f, (vh - 496f) * 0.5f, 560f, 496f);
                    GUI.Box(abox, "", theme.Panel);
                    BattleAudioSettingsPanel.Draw(abox, theme, () => subView = PauseSubView.Main);
                    return;
                }

                bool online = HasActiveOnlineRunner(out int players, out string room);
                if (subView == PauseSubView.ConfirmOnline)
                {
                    Rect cfBox = new Rect((vw - 470f) * 0.5f, (vh - 332f) * 0.5f, 470f, 332f);
                    DrawOnlineDoubleConfirm(cfBox, room, players);
                    return;
                }

                float pw = 444f;
                float ph = 472f;
                Rect box = new Rect((vw - pw) * 0.5f, (vh - ph) * 0.5f, pw, ph);
                GUI.Box(box, "", theme.Panel);

                float x = box.x + 28f;
                float w = box.width - 56f;
                float y = box.y + 22f;

                var headerCenter = BattleUIStyles.NoHover(new GUIStyle(theme.SectionHeader) { alignment = TextAnchor.MiddleCenter, fontSize = 22 });
                GUI.Label(new Rect(x, y, w, 30f), "PAUSA", headerCenter);
                y += 34f;

                GUI.DrawTexture(new Rect(x + 20f, y, w - 40f, 2f), theme.TexAccentGold);
                y += 12f;

                var infoCenter = BattleUIStyles.NoHover(new GUIStyle(online ? theme.BadgeCyan : theme.Muted) { alignment = TextAnchor.MiddleCenter });
                string roomLabel = BattleMatchConfig.IsPublicRoom ? "Sala Pública" : $"Sala {room}";
                string sub = online
                    ? $"Online · {roomLabel} · Jugadores: {players}/2"
                    : "Partida local · Juego en pausa";
                GUI.Label(new Rect(x, y, w, 24f), sub, infoCenter);
                y += 34f;

                if (GUI.Button(new Rect(x, y, w, 46f), "CONTINUAR", theme.PrimaryBtn))
                    SetOpen(false);
                y += 56f;

                float halfW = (w - 10f) * 0.5f;
                if (GUI.Button(new Rect(x, y, halfW, 44f), "AUDIO / VOLUMEN", theme.SecondaryBtn))
                    subView = PauseSubView.Audio;
                if (GUI.Button(new Rect(x + halfW + 10f, y, halfW, 44f), "CONTROLES", theme.SecondaryBtn))
                    subView = PauseSubView.Controls;
                y += 56f;

                string restartLabel = online ? "REINICIAR CHECKPOINT (ONLINE)" : "REINICIAR DESDE CHECKPOINT";
                if (GUI.Button(new Rect(x, y, w, 44f), restartLabel, theme.SecondaryBtn))
                    RequestAction(PendingAction.RestartCheckpoint, online);
                y += 56f;

                string exitMenuText = online ? "SALIR DE LA SALA (MENÚ)" : "VOLVER AL MENÚ PRINCIPAL";
                if (GUI.Button(new Rect(x, y, w, 44f), exitMenuText, theme.SecondaryBtn))
                    RequestAction(PendingAction.ExitToMenu, online);
                y += 56f;

                if (GUI.Button(new Rect(x, y, w, 42f), "SALIR DEL JUEGO", theme.DangerBtn))
                    RequestAction(PendingAction.QuitGame, online);
            }
            finally
            {
                GUI.depth = prevDepth;
                GUI.matrix = prev;
            }
        }
    }
}
