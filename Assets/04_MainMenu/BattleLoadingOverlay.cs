using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.Menu
{
    /// <summary>
    /// Global Forged Loading & Online Reconnecting Screen (DontDestroyOnLoad):
    /// - Full-screen obsidian cinema curtain with campaign realm stepper, framed portraits of the level's 2 heroes
    ///   (highlighting YOUR hero with a golden ★ TÚ badge), tailored quick-control keycaps, glowing forged progress bar,
    ///   and crystal-clear online 2-player connection cards (hiding room code for public rooms!).
    /// </summary>
    public sealed class BattleLoadingOverlay : MonoBehaviour
    {
        static BattleLoadingOverlay instance;

        bool manualActive;
        float manualHideAt;
        float fadeAlpha;
        string title = "CARGANDO REINO...";
        string subtitle = "Preparando escenario y héroes...";
        int targetLevelIndex; // 0 = L1, 1 = L2, 2 = L3, -1 = Menu/Other
        float fakeProgress;

        Texture2D texBackdrop, texCard, texInner, texGold, texGoldDark, texCyan, texEmerald, texTrack, texFillGold, texFillCyan, texSpark;
        Texture2D portWarrior, portMage, portAnimal, portValkyrie;
        GUIStyle titleStyle, titleShadowStyle, subStyle, roomStyle, tipStyle, keyBarStyle, stageOnStyle, stageOffStyle, heroLabelStyle, badgeYouStyle, pctStyle, statusOkStyle, statusWaitStyle, btnStyle;

        static readonly string[] Tips =
        {
            "Consejo: En Nivel 1 usa <color=#FFE066><b>[L + W]</b></color> con el Guerrero para bloquear flechas desde arriba.",
            "Consejo: Acércate a tu compañero y pulsen <color=#FFE066><b>[G]</b></color> ambos para elevar al Guerrero en burbuja a zonas altas.",
            "Consejo: Si caes en combate, pulsa <color=#FFE066><b>[T]</b></color> para revivir en el mismo sitio gastando una vida.",
            "Consejo: En Nivel 3 los Escudos de Energía azules absorben el 100% del daño y <color=#FFE066><b>[C]</b></color> activa la habilidad combinada.",
            "Consejo: Puedes ajustar el volumen de Música y Efectos en cualquier momento desde Pausa <color=#FFE066><b>[Esc]</b></color>."
        };
        int tipIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            EnsureInstance();
        }

        static BattleLoadingOverlay EnsureInstance()
        {
            if (instance) return instance;
            var go = new GameObject("BattleLoadingOverlay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BattleLoadingOverlay>();
            return instance;
        }

        static int DetectLevelIndex(string nameOrTitle)
        {
            if (string.IsNullOrEmpty(nameOrTitle)) return (int)BattleMatchConfig.SelectedLevel;
            if (nameOrTitle.Contains("ShootEmUp") || nameOrTitle.Contains("Nivel 3") || nameOrTitle.Contains("NIVEL 3") || nameOrTitle.Contains("Fortaleza")) return 2;
            if (nameOrTitle.Contains("Supervivencia") || nameOrTitle.Contains("Nivel 2") || nameOrTitle.Contains("NIVEL 2") || nameOrTitle.Contains("Plaza")) return 1;
            if (nameOrTitle.Contains("Pueblo") || nameOrTitle.Contains("Nivel 1") || nameOrTitle.Contains("NIVEL 1")) return 0;
            if (nameOrTitle.Contains("Menu") || nameOrTitle.Contains("MENÚ")) return -1;
            return (int)BattleMatchConfig.SelectedLevel;
        }

        public static void ShowTransition(string customTitle, string customSubtitle, float minSeconds = 0.85f)
        {
            var inst = EnsureInstance();
            inst.title = string.IsNullOrEmpty(customTitle) ? "CARGANDO..." : customTitle;
            inst.subtitle = string.IsNullOrEmpty(customSubtitle) ? "Sincronizando escena..." : customSubtitle;
            inst.targetLevelIndex = DetectLevelIndex(inst.title);
            inst.manualActive = true;
            inst.manualHideAt = Time.unscaledTime + Mathf.Max(0.45f, minSeconds);
            inst.fakeProgress = 0.14f;
            inst.fadeAlpha = 1f;
            inst.tipIndex = Random.Range(0, Tips.Length);
        }

        void Awake()
        {
            if (instance && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name.Contains("MenuPrincipal"))
            {
                manualActive = false;
                targetLevelIndex = -1;
                return;
            }
            targetLevelIndex = DetectLevelIndex(scene.name);
            title = scene.name.Contains("ShootEmUp") ? "NIVEL 3 · FORTALEZA AÉREA SCI-FI"
                  : scene.name.Contains("Supervivencia") ? "NIVEL 2 · DEFENSA DE LA PLAZA"
                  : scene.name.Contains("Plataformas3D") ? "PROTOTIPO 3D · ISLAS CELESTES"
                  : "NIVEL 1 · PUEBLO DEL ROBLE";
            subtitle = BattleMatchConfig.IsOnline ? "Sincronizando partida cooperativa online..." : "Preparando escenario, enemigos y héroes...";
            manualActive = true;
            manualHideAt = Time.unscaledTime + 0.72f;
            fakeProgress = 0.56f;
            fadeAlpha = 1f;
            tipIndex = Random.Range(0, Tips.Length);
        }

        bool IsWaitingOnlineReconnect(out string statusLine, out string roomCode, out int playerCount)
        {
            statusLine = "";
            roomCode = BattleMatchConfig.RoomCode;
            playerCount = 0;

            string sn = SceneManager.GetActiveScene().name;
            if (sn.Contains("MenuPrincipal")) return false;

            // Level 3 waiting/reconnecting
            var shoot = FindAnyObjectByType<Kingdoms.ShootEmUp.ShootEmUpManager>();
            if (shoot && shoot.WaitingForOnlinePartner)
            {
                targetLevelIndex = 2;
                var s = Kingdoms.ShootEmUp.ShootEmUpSession.Instance;
                roomCode = s && !string.IsNullOrWhiteSpace(s.room) ? s.room : BattleMatchConfig.RoomCode;
                playerCount = s ? s.PlayerCount : 0;
                statusLine = (s && s.Connected)
                    ? "Sala activa · Esperando a que se conecte tu compañero..."
                    : $"Conectando a la Fortaleza Sci-Fi · {(s ? s.status : "Conectando...")}";
                return true;
            }

            // Level 1 online connecting/waiting for 2nd player
            if (VillageOnline.Instance && !VillageOnline.Instance.Smoke)
            {
                var vo = VillageOnline.Instance;
                var runner = FindObjectsByType<NetworkRunner>(FindObjectsInactive.Exclude).FirstOrDefault(r => r && r.IsRunning);
                playerCount = runner ? runner.ActivePlayers.Count() : 0;
                if (!vo.Connected || playerCount < 2)
                {
                    targetLevelIndex = 0;
                    roomCode = !string.IsNullOrWhiteSpace(vo.RoomName) ? vo.RoomName : BattleMatchConfig.RoomCode;
                    statusLine = vo.Connected
                        ? "Sala lista · Esperando la entrada del compañero..."
                        : "Reconectando jugadores en el Pueblo del Roble...";
                    return true;
                }
            }

            // Level 2 online connecting/waiting for 2nd player
            if (BattleMatchConfig.IsOnline && sn.Contains("Supervivencia"))
            {
                var runner = FindObjectsByType<NetworkRunner>(FindObjectsInactive.Exclude).FirstOrDefault(r => r && r.IsRunning);
                playerCount = runner ? runner.ActivePlayers.Count() : 0;
                if (!runner || playerCount < 2)
                {
                    targetLevelIndex = 1;
                    if (runner && runner.SessionInfo.IsValid && !string.IsNullOrEmpty(runner.SessionInfo.Name))
                        roomCode = runner.SessionInfo.Name;
                    statusLine = runner
                        ? "Arena lista · Esperando al compañero para iniciar la defensa..."
                        : "Reconectando jugadores a la Arena de Supervivencia...";
                    return true;
                }
            }

            return false;
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        static Texture2D MakeVerticalGrad(int h, Color top, Color bottom)
        {
            var t = new Texture2D(2, h);
            for (int y = 0; y < h; y++)
            {
                Color c = Color.Lerp(bottom, top, y / (float)(h - 1));
                t.SetPixel(0, y, c);
                t.SetPixel(1, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D LoadPortrait(string res)
        {
            var t = Resources.Load<Texture2D>("Portraits/" + res);
            if (t) t.filterMode = FilterMode.Point;
            return t;
        }

        void EnsureStyles()
        {
            if (texBackdrop) return;
            texBackdrop = MakeVerticalGrad(32, new Color(0.025f, 0.022f, 0.045f, 0.94f), new Color(0.012f, 0.012f, 0.024f, 0.97f));
            texCard     = MakeVerticalGrad(32, new Color(0.080f, 0.068f, 0.105f, 0.97f), new Color(0.038f, 0.034f, 0.058f, 0.98f));
            texInner    = MakeTex(new Color(0.035f, 0.034f, 0.058f, 0.94f));
            texGold     = MakeTex(new Color(0.95f, 0.75f, 0.26f, 0.98f));
            texGoldDark = MakeTex(new Color(0.44f, 0.30f, 0.12f, 0.92f));
            texCyan     = MakeTex(new Color(0.28f, 0.90f, 1.00f, 0.98f));
            texEmerald  = MakeTex(new Color(0.24f, 0.92f, 0.54f, 0.98f));
            texTrack    = MakeTex(new Color(0.018f, 0.018f, 0.036f, 0.98f));
            texFillGold = MakeVerticalGrad(16, new Color(1.0f, 0.88f, 0.38f, 1f), new Color(0.86f, 0.44f, 0.08f, 1f));
            texFillCyan = MakeVerticalGrad(16, new Color(0.54f, 0.98f, 1.0f, 1f), new Color(0.14f, 0.62f, 0.94f, 1f));
            texSpark    = MakeTex(new Color(1.0f, 0.98f, 0.88f, 1f));

            portWarrior  = LoadPortrait("Portrait_Guerrero_TalkSheet");
            portMage     = LoadPortrait("Portrait_Mago_TalkSheet");
            portAnimal   = LoadPortrait("Portrait_Animal_TalkSheet");
            portValkyrie = LoadPortrait("Portrait_Valkiria_TalkSheet");

            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(titleStyle, new Color(1.0f, 0.90f, 0.44f));
            titleShadowStyle = new GUIStyle(titleStyle);
            BattleUIStyles.SetTextColor(titleShadowStyle, new Color(0f, 0f, 0f, 0.95f));

            subStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(subStyle, new Color(0.90f, 0.94f, 0.99f));

            roomStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(roomStyle, new Color(0.46f, 0.94f, 1.0f));

            tipStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            BattleUIStyles.SetTextColor(tipStyle, new Color(0.86f, 0.88f, 0.94f));

            keyBarStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            BattleUIStyles.SetTextColor(keyBarStyle, new Color(0.92f, 0.94f, 0.98f));

            stageOnStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(stageOnStyle, new Color(1.0f, 0.90f, 0.42f));

            stageOffStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(stageOffStyle, new Color(0.56f, 0.58f, 0.66f));

            heroLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(heroLabelStyle, new Color(0.98f, 0.92f, 0.72f));

            badgeYouStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(badgeYouStyle, new Color(0.06f, 0.05f, 0.08f));

            pctStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            BattleUIStyles.SetTextColor(pctStyle, new Color(1.0f, 0.90f, 0.48f));

            statusOkStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(statusOkStyle, new Color(0.38f, 0.98f, 0.62f));

            statusWaitStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(statusWaitStyle, new Color(0.46f, 0.92f, 1.0f));

            var btnNorm = MakeVerticalGrad(24, new Color(0.24f, 0.12f, 0.10f, 0.96f), new Color(0.14f, 0.06f, 0.06f, 0.98f));
            var btnHov  = MakeVerticalGrad(24, new Color(0.46f, 0.16f, 0.12f, 1.00f), new Color(0.28f, 0.09f, 0.07f, 1.00f));
            btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnStyle.normal.background = btnNorm;
            btnStyle.hover.background  = btnHov;
            btnStyle.active.background = btnHov;
            BattleUIStyles.SetTextColor(btnStyle, new Color(1.0f, 0.92f, 0.74f));
        }

        void Update()
        {
            if (manualActive)
            {
                fakeProgress = Mathf.MoveTowards(fakeProgress, 1f, Time.unscaledDeltaTime * 1.15f);
                if (Time.unscaledTime >= manualHideAt)
                    manualActive = false;
            }
        }

        void DrawHeroMedallion(Rect r, Texture2D sheet, string heroName, bool isLocalPlayer, Texture2D accent)
        {
            GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), isLocalPlayer ? accent : texGoldDark);
            GUI.DrawTexture(r, texInner);
            Rect imgR = new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.width - 12f);
            if (sheet)
            {
                int frames = Mathf.Max(1, Mathf.RoundToInt((float)sheet.width / Mathf.Max(1, sheet.height)));
                GUI.DrawTextureWithTexCoords(imgR, sheet, new Rect(0f, 0f, 1f / frames, 1f), true);
            }
            if (isLocalPlayer)
            {
                Rect tagR = new Rect(r.x + 14f, r.y - 10f, r.width - 28f, 18f);
                GUI.DrawTexture(tagR, accent);
                GUI.Label(tagR, "★ TÚ", badgeYouStyle);
            }
            GUI.Label(new Rect(r.x + 2f, r.yMax - 20f, r.width - 4f, 18f), heroName, heroLabelStyle);
        }

        string QuickControlsForLevel(int lvlIdx)
        {
            if (lvlIdx == 2)
                return "<color=#FFE066><b>[W A S D]</b></color> Mover / Vuelo 360°   ·   <color=#FFE066><b>[Clic Izq / F]</b></color> Disparar   ·   <color=#FFE066><b>[C]</b></color> Combinada   ·   <color=#FFE066><b>[T]</b></color> Revivir";
            if (lvlIdx == 1)
                return "<color=#FFE066><b>[W A S D]</b></color> Mover 3D   ·   <color=#FFE066><b>[Espacio]</b></color> Saltar   ·   <color=#FFE066><b>[Clic / F]</b></color> Atacar   ·   <color=#FFE066><b>[L]</b></color> Escudo   ·   <color=#FFE066><b>[T]</b></color> Revivir";
            return "<color=#FFE066><b>[A / D]</b></color> Mover   ·   <color=#FFE066><b>[Espacio]</b></color> Saltar   ·   <color=#FFE066><b>[F / Clic]</b></color> Atacar   ·   <color=#FFE066><b>[G]</b></color> Burbuja Coop   ·   <color=#FFE066><b>[T]</b></color> Revivir";
        }

        void OnGUI()
        {
            bool waitingOnline = IsWaitingOnlineReconnect(out string onlineStatus, out string roomCode, out int players);
            bool visible = manualActive || waitingOnline;

            if (visible) fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, Time.unscaledDeltaTime * 5f);
            else fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, Time.unscaledDeltaTime * 3.5f);

            if (fadeAlpha <= 0.01f) return;
            EnsureStyles();
            BattleUIStyles.LockSkinLabels();

            const float vw = 1280f;
            const float vh = 720f;
            var prevMat = GUI.matrix;
            var prevCol = GUI.color;
            int prevDepth = GUI.depth;
            GUI.depth = -350;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / vw, Screen.height / vh, 1f));
            GUI.color = new Color(1f, 1f, 1f, fadeAlpha);

            try
            {
                bool sciFi = targetLevelIndex == 2;
                Texture2D accent = waitingOnline || sciFi ? texCyan : texGold;
                Texture2D fillTex = waitingOnline || sciFi ? texFillCyan : texFillGold;

                // Full-screen obsidian cinema curtain + top/bottom filigree trim
                GUI.DrawTexture(new Rect(0f, 0f, vw, vh), texBackdrop);
                GUI.DrawTexture(new Rect(0f, 0f, vw, 4f), accent);
                GUI.DrawTexture(new Rect(0f, vh - 4f, vw, 4f), accent);

                float cardW = 780f;
                float cardH = waitingOnline ? 430f : 386f;
                Rect card = new Rect((vw - cardW) * 0.5f, (vh - cardH) * 0.5f, cardW, cardH);

                // Sculpted card frame with double forged border & corner rivets
                GUI.DrawTexture(new Rect(card.x - 3f, card.y - 3f, card.width + 6f, card.height + 6f), accent);
                GUI.DrawTexture(card, texCard);
                GUI.DrawTexture(new Rect(card.x + 12f, card.y + 10f, card.width - 24f, 2f), texGoldDark);
                float rv = 5f;
                GUI.DrawTexture(new Rect(card.x + 6f, card.y + 6f, rv, rv), accent);
                GUI.DrawTexture(new Rect(card.xMax - 6f - rv, card.y + 6f, rv, rv), accent);
                GUI.DrawTexture(new Rect(card.x + 6f, card.yMax - 6f - rv, rv, rv), accent);
                GUI.DrawTexture(new Rect(card.xMax - 6f - rv, card.yMax - 6f - rv, rv, rv), accent);

                // 1. Top Campaign Realm Strip (I · II · III) when entering a gameplay level
                float yCursor = card.y + 18f;
                if (targetLevelIndex >= 0)
                {
                    string[] realms = { "I · PUEBLO DEL ROBLE", "II · ARENA DE LA PLAZA", "III · FORTALEZA SCI-FI" };
                    float rw = (card.width - 80f) / 3f;
                    for (int i = 0; i < 3; i++)
                    {
                        bool activeRealm = i == targetLevelIndex;
                        Rect rr = new Rect(card.x + 28f + i * (rw + 12f), yCursor, rw, 26f);
                        GUI.DrawTexture(new Rect(rr.x - 1f, rr.y - 1f, rr.width + 2f, rr.height + 2f), activeRealm ? accent : texGoldDark);
                        GUI.DrawTexture(rr, activeRealm ? texInner : texTrack);
                        GUI.Label(rr, realms[i], activeRealm ? stageOnStyle : stageOffStyle);
                    }
                    yCursor += 38f;
                }

                // 2. Hero Medallions (left & right) + Center Orbital Rune Loader & Title
                int mySlot = BattleMatchConfig.LaunchedFromMenu ? BattleMatchConfig.LocalHeroSlot : 0;
                if (targetLevelIndex >= 0)
                {
                    Texture2D p0 = targetLevelIndex == 2 ? portAnimal : portWarrior;
                    Texture2D p1 = targetLevelIndex == 2 ? portValkyrie : portMage;
                    string n0 = targetLevelIndex == 2 ? "ANIMAL ÁGIL" : "GUERRERO";
                    string n1 = targetLevelIndex == 2 ? "VALKIRIA" : "MAGO";
                    DrawHeroMedallion(new Rect(card.x + 28f, yCursor + 6f, 96f, 114f), p0, n0, mySlot == 0, accent);
                    DrawHeroMedallion(new Rect(card.xMax - 124f, yCursor + 6f, 96f, 114f), p1, n1, mySlot == 1, accent);
                }

                // Dual-ring orbiting rune sparks centered between portraits
                float cx = card.x + card.width * 0.5f;
                float cy = yCursor + 34f;
                for (int i = 0; i < 10; i++)
                {
                    float ang = Time.unscaledTime * 3.6f + i * (Mathf.PI * 2f / 10f);
                    float dx = Mathf.Cos(ang) * 22f;
                    float dy = Mathf.Sin(ang) * 22f;
                    float sz = (i == 0) ? 7.5f : Mathf.Lerp(3f, 6.5f, (10 - i) / 10f);
                    GUI.DrawTexture(new Rect(cx + dx - sz * 0.5f, cy + dy - sz * 0.5f, sz, sz), i % 2 == 0 ? texGold : texCyan);
                }
                for (int i = 0; i < 4; i++)
                {
                    float ang = -Time.unscaledTime * 5.0f + i * (Mathf.PI * 0.5f);
                    GUI.DrawTexture(new Rect(cx + Mathf.Cos(ang) * 10f - 2.5f, cy + Mathf.Sin(ang) * 10f - 2.5f, 5f, 5f), texSpark);
                }

                string head = waitingOnline ? "CONECTANDO PARTIDA COOPERATIVA" : title;
                string sub  = waitingOnline ? onlineStatus : subtitle;
                float midX = card.x + 136f;
                float midW = card.width - 272f;
                GUI.Label(new Rect(midX + 2f, yCursor + 68f, midW, 30f), head, titleShadowStyle);
                GUI.Label(new Rect(midX, yCursor + 66f, midW, 30f), head, titleStyle);
                GUI.Label(new Rect(midX, yCursor + 98f, midW, 24f), sub, subStyle);

                float barY = yCursor + 138f;

                // 3. Online 2-Player Connection Pills (cleanly hides code on Public rooms!)
                if (waitingOnline)
                {
                    string roomTxt = BattleMatchConfig.IsPublicRoom ? "SALA PÚBLICA" : $"SALA PRIVADA · {roomCode}";
                    GUI.Label(new Rect(card.x + 40f, barY - 8f, card.width - 80f, 22f),
                        $"{roomTxt}   ·   JUGADORES: {players}/2", roomStyle);

                    float pW = (card.width - 104f) * 0.5f;
                    Rect p1R = new Rect(card.x + 42f, barY + 18f, pW, 32f);
                    Rect p2R = new Rect(p1R.xMax + 20f, barY + 18f, pW, 32f);

                    bool p1Ok = players >= 1;
                    bool p2Ok = players >= 2;
                    GUI.DrawTexture(new Rect(p1R.x - 1f, p1R.y - 1f, p1R.width + 2f, p1R.height + 2f), p1Ok ? texEmerald : texCyan);
                    GUI.DrawTexture(p1R, texInner);
                    GUI.Label(p1R, p1Ok ? "JUGADOR 1 (Anfitrión)  ·  CONECTADO ✓" : "JUGADOR 1 (Anfitrión)  ·  CONECTANDO...", p1Ok ? statusOkStyle : statusWaitStyle);

                    GUI.DrawTexture(new Rect(p2R.x - 1f, p2R.y - 1f, p2R.width + 2f, p2R.height + 2f), p2Ok ? texEmerald : texCyan);
                    GUI.DrawTexture(p2R, texInner);
                    GUI.Label(p2R, p2Ok ? "JUGADOR 2 (Invitado)  ·  CONECTADO ✓" : "JUGADOR 2 (Invitado)  ·  ESPERANDO...", p2Ok ? statusOkStyle : statusWaitStyle);

                    barY += 62f;
                }

                // 4. Forged Segmented Energy Progress Bar + Comet Spark + Percentage
                Rect bar = new Rect(card.x + 42f, barY, card.width - 134f, 18f);
                GUI.DrawTexture(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), accent);
                GUI.DrawTexture(bar, texTrack);

                if (waitingOnline)
                {
                    float sweep = (Mathf.Sin(Time.unscaledTime * 2.8f) + 1f) * 0.5f;
                    float segW = bar.width * 0.30f;
                    float sx = bar.x + (bar.width - segW) * sweep;
                    GUI.DrawTexture(new Rect(sx, bar.y, segW, bar.height), fillTex);
                    GUI.DrawTexture(new Rect(sx + segW * 0.5f - 3f, bar.y - 1f, 6f, bar.height + 2f), texSpark);
                    GUI.Label(new Rect(bar.xMax + 8f, bar.y - 1f, 44f, 20f), $"{players}/2", pctStyle);
                }
                else
                {
                    float p = Mathf.Clamp01(fakeProgress);
                    float fw = bar.width * p;
                    if (fw > 1f)
                    {
                        GUI.DrawTexture(new Rect(bar.x, bar.y, fw, bar.height), fillTex);
                        GUI.DrawTexture(new Rect(bar.x + fw - 4f, bar.y - 1f, 6f, bar.height + 2f), texSpark);
                    }
                    GUI.Label(new Rect(bar.xMax + 8f, bar.y - 1f, 44f, 20f), $"{Mathf.RoundToInt(p * 100f)}%", pctStyle);
                }
                for (int n = 1; n < 10; n++)
                    GUI.DrawTexture(new Rect(bar.x + bar.width * (n / 10f), bar.y, 1f, bar.height), texTrack);

                // 5. Intuitive Quick-Controls Bar for the target level!
                if (targetLevelIndex >= 0)
                {
                    Rect ctrlBox = new Rect(card.x + 34f, bar.yMax + 18f, card.width - 68f, 34f);
                    GUI.DrawTexture(new Rect(ctrlBox.x - 1f, ctrlBox.y - 1f, ctrlBox.width + 2f, ctrlBox.height + 2f), texGoldDark);
                    GUI.DrawTexture(ctrlBox, texInner);
                    GUI.Label(ctrlBox, QuickControlsForLevel(targetLevelIndex), keyBarStyle);
                }

                // 6. Highlighted Gameplay Tip
                float tipY = targetLevelIndex >= 0 ? bar.yMax + 62f : bar.yMax + 22f;
                GUI.Label(new Rect(card.x + 38f, tipY, card.width - 76f, 36f), Tips[tipIndex % Tips.Length], tipStyle);

                // 7. Cancel button when waiting online
                if (waitingOnline)
                {
                    if (GUI.Button(new Rect(card.x + card.width * 0.5f - 135f, card.yMax - 50f, 270f, 36f), "Cancelar y volver al Menú", btnStyle))
                    {
                        manualActive = false;
                        BattleCampaignFlow.ReturnToMainMenu();
                    }
                }
            }
            finally
            {
                GUI.depth = prevDepth;
                GUI.color = prevCol;
                GUI.matrix = prevMat;
            }
        }
    }

    /// <summary>
    /// Shared Heroic Level-Transition & Campaign Victory UI (Levels 1 -> 2, 2 -> 3, and Level 3 Finale).
    /// Renders an obsidian-and-burnished-gold victory crest with a 3-stage Campaign Journey Stepper,
    /// framed hero portraits, smooth countdown progress gauge, and clean action buttons.
    /// </summary>
    public static class BattleLevelTransitionUI
    {
        static bool initialized;
        static Texture2D texDim, texCard, texInner, texGold, texGoldDark, texCyan, texEmerald, texTrack, texFillGold, texFillCyan, texSpark;
        static Texture2D portWarrior, portMage, portAnimal, portValkyrie;
        static GUIStyle titleStyle, titleShadowStyle, subStyle, stepDoneStyle, stepNextStyle, stepIdleStyle, countStyle, heroNameStyle, btnPrimaryStyle, btnSecStyle;

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        static Texture2D MakeVerticalGrad(int h, Color top, Color bottom)
        {
            var t = new Texture2D(2, h) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < h; y++)
            {
                Color c = Color.Lerp(bottom, top, y / (float)(h - 1));
                t.SetPixel(0, y, c);
                t.SetPixel(1, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D LoadPortrait(string name)
        {
            var t = Resources.Load<Texture2D>("Portraits/" + name);
            if (t) t.filterMode = FilterMode.Point;
            return t;
        }

        static void EnsureInit()
        {
            if (initialized) return;
            initialized = true;

            texDim      = MakeTex(new Color(0.015f, 0.015f, 0.030f, 0.72f));
            texCard     = MakeVerticalGrad(32, new Color(0.085f, 0.068f, 0.095f, 0.96f), new Color(0.042f, 0.034f, 0.055f, 0.98f));
            texInner    = MakeTex(new Color(0.045f, 0.040f, 0.062f, 0.92f));
            texGold     = MakeTex(new Color(0.95f, 0.75f, 0.26f, 0.98f));
            texGoldDark = MakeTex(new Color(0.45f, 0.30f, 0.12f, 0.95f));
            texCyan     = MakeTex(new Color(0.28f, 0.90f, 1.00f, 0.98f));
            texEmerald  = MakeTex(new Color(0.26f, 0.92f, 0.56f, 0.98f));
            texTrack    = MakeTex(new Color(0.02f, 0.02f, 0.04f, 0.96f));
            texFillGold = MakeVerticalGrad(16, new Color(1.0f, 0.88f, 0.40f, 1f), new Color(0.84f, 0.46f, 0.10f, 1f));
            texFillCyan = MakeVerticalGrad(16, new Color(0.55f, 0.98f, 1.0f, 1f), new Color(0.14f, 0.62f, 0.92f, 1f));
            texSpark    = MakeTex(new Color(1.0f, 0.98f, 0.85f, 1f));

            portWarrior  = LoadPortrait("Portrait_Guerrero_TalkSheet");
            portMage     = LoadPortrait("Portrait_Mago_TalkSheet");
            portAnimal   = LoadPortrait("Portrait_Animal_TalkSheet");
            portValkyrie = LoadPortrait("Portrait_Valkiria_TalkSheet");

            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(titleStyle, new Color(1.0f, 0.90f, 0.44f));
            titleShadowStyle = new GUIStyle(titleStyle);
            BattleUIStyles.SetTextColor(titleShadowStyle, new Color(0f, 0f, 0f, 0.95f));

            subStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            BattleUIStyles.SetTextColor(subStyle, new Color(0.92f, 0.94f, 0.98f));

            stepDoneStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(stepDoneStyle, new Color(0.42f, 0.98f, 0.66f));

            stepNextStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(stepNextStyle, new Color(1.0f, 0.88f, 0.36f));

            stepIdleStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(stepIdleStyle, new Color(0.58f, 0.60f, 0.68f));

            countStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            BattleUIStyles.SetTextColor(countStyle, new Color(0.98f, 0.94f, 0.76f));

            heroNameStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(heroNameStyle, new Color(0.98f, 0.90f, 0.62f));

            var btnNorm = MakeVerticalGrad(24, new Color(0.68f, 0.24f, 0.08f, 0.98f), new Color(0.40f, 0.11f, 0.04f, 0.98f));
            var btnHov  = MakeVerticalGrad(24, new Color(0.86f, 0.34f, 0.10f, 1.00f), new Color(0.56f, 0.16f, 0.06f, 1.00f));
            btnPrimaryStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnPrimaryStyle.normal.background = btnNorm;
            btnPrimaryStyle.hover.background  = btnHov;
            btnPrimaryStyle.active.background = btnHov;
            BattleUIStyles.SetTextColor(btnPrimaryStyle, new Color(1.0f, 0.95f, 0.80f));

            var secNorm = MakeVerticalGrad(24, new Color(0.16f, 0.14f, 0.20f, 0.96f), new Color(0.09f, 0.08f, 0.13f, 0.98f));
            var secHov  = MakeVerticalGrad(24, new Color(0.28f, 0.20f, 0.14f, 0.98f), new Color(0.16f, 0.11f, 0.08f, 0.98f));
            btnSecStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnSecStyle.normal.background = secNorm;
            btnSecStyle.hover.background  = secHov;
            btnSecStyle.active.background = secHov;
            BattleUIStyles.SetTextColor(btnSecStyle, new Color(0.95f, 0.90f, 0.78f));
        }

        static void DrawFrame(Rect r, Texture2D border, Texture2D bg, float bw = 2f)
        {
            GUI.DrawTexture(new Rect(r.x - bw, r.y - bw, r.width + bw * 2f, r.height + bw * 2f), border);
            GUI.DrawTexture(r, bg);
            float s = 5f;
            GUI.DrawTexture(new Rect(r.x + 5f, r.y + 5f, s, s), border);
            GUI.DrawTexture(new Rect(r.xMax - 5f - s, r.y + 5f, s, s), border);
            GUI.DrawTexture(new Rect(r.x + 5f, r.yMax - 5f - s, s, s), border);
            GUI.DrawTexture(new Rect(r.xMax - 5f - s, r.yMax - 5f - s, s, s), border);
        }

        static void DrawPortraitCard(Rect r, Texture2D sheet, string label, Texture2D accent)
        {
            GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), accent);
            GUI.DrawTexture(r, texInner);
            Rect imgR = new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.width - 12f);
            if (sheet)
            {
                int frames = Mathf.Max(1, Mathf.RoundToInt((float)sheet.width / Mathf.Max(1, sheet.height)));
                GUI.DrawTextureWithTexCoords(imgR, sheet, new Rect(0f, 0f, 1f / frames, 1f), true);
            }
            GUI.Label(new Rect(r.x + 2f, r.yMax - 20f, r.width - 4f, 18f), label, heroNameStyle);
        }

        public static void DrawLevelTransition(
            int completedLevelNumber,
            string title,
            string subtitle,
            float countdownSeconds,
            float totalCountdownSeconds,
            bool isOnline,
            System.Action onContinueNow = null,
            System.Action onSecondaryBtn = null,
            string primaryBtnLabel = null,
            string secondaryBtnLabel = null)
        {
            EnsureInit();
            BattleUIStyles.LockSkinLabels();

            const float vw = 1280f;
            const float vh = 720f;
            bool isSciFi = completedLevelNumber >= 3;
            Texture2D accent = isSciFi ? texCyan : texGold;
            Texture2D fillTex = isSciFi ? texFillCyan : texFillGold;

            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), texDim);

            float cardW = 740f;
            float cardH = 382f;
            Rect card = new Rect((vw - cardW) * 0.5f, (vh - cardH) * 0.5f, cardW, cardH);
            DrawFrame(card, accent, texCard, 2.5f);
            GUI.DrawTexture(new Rect(card.x + 14f, card.y + 12f, card.width - 28f, 2f), texGoldDark);

            Rect tRect = new Rect(card.x + 20f, card.y + 20f, card.width - 40f, 36f);
            GUI.Label(new Rect(tRect.x + 2f, tRect.y + 2f, tRect.width, tRect.height), title, titleShadowStyle);
            GUI.Label(tRect, title, titleStyle);
            GUI.DrawTexture(new Rect(card.x + 110f, card.y + 60f, card.width - 220f, 2f), accent);

            Rect stepperBox = new Rect(card.x + 28f, card.y + 72f, card.width - 56f, 54f);
            GUI.DrawTexture(new Rect(stepperBox.x - 1f, stepperBox.y - 1f, stepperBox.width + 2f, stepperBox.height + 2f), texGoldDark);
            GUI.DrawTexture(stepperBox, texInner);

            string[] stageNames = { "I · PUEBLO DEL ROBLE", "II · ARENA DE LA PLAZA", "III · FORTALEZA SCI-FI" };
            float nodeW = (stepperBox.width - 68f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                int stageNum = i + 1;
                bool done = stageNum <= completedLevelNumber;
                bool next = stageNum == completedLevelNumber + 1;
                Rect nr = new Rect(stepperBox.x + 10f + i * (nodeW + 24f), stepperBox.y + 8f, nodeW, 38f);
                Texture2D nodeBorder = done ? texEmerald : next ? accent : texGoldDark;
                GUI.DrawTexture(new Rect(nr.x - 1f, nr.y - 1f, nr.width + 2f, nr.height + 2f), nodeBorder);
                GUI.DrawTexture(nr, texTrack);

                string tag = done ? "✓ COMPLETADO" : next ? "► SIGUIENTE REINO" : "PRÓXIMO";
                GUIStyle st = done ? stepDoneStyle : next ? stepNextStyle : stepIdleStyle;
                GUI.Label(new Rect(nr.x + 4f, nr.y + 2f, nr.width - 8f, 17f), stageNames[i], st);
                GUI.Label(new Rect(nr.x + 4f, nr.y + 19f, nr.width - 8f, 16f), tag, st);

                if (i < 2)
                {
                    float ax = nr.xMax + 3f;
                    float ay = nr.y + 16f;
                    bool activeLink = stageNum == completedLevelNumber;
                    float pulse = activeLink ? (0.65f + Mathf.Sin(Time.unscaledTime * 7f) * 0.35f) : 0.45f;
                    Color oldC = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, pulse);
                    GUI.DrawTexture(new Rect(ax, ay, 18f, 4f), activeLink ? accent : texGoldDark);
                    GUI.color = oldC;
                }
            }

            bool showSciFiPair = completedLevelNumber >= 2;
            Texture2D leftPort  = showSciFiPair ? portAnimal : portWarrior;
            Texture2D rightPort = showSciFiPair ? portValkyrie : portMage;
            string leftLabel    = showSciFiPair ? "ANIMAL ÁGIL" : "GUERRERO";
            string rightLabel   = showSciFiPair ? "VALKIRIA" : "MAGO";

            DrawPortraitCard(new Rect(card.x + 30f, card.y + 142f, 96f, 114f), leftPort, leftLabel, accent);
            DrawPortraitCard(new Rect(card.xMax - 126f, card.y + 142f, 96f, 114f), rightPort, rightLabel, accent);

            float midX = card.x + 142f;
            float midW = card.width - 284f;
            GUI.Label(new Rect(midX, card.y + 144f, midW, 56f), subtitle, subStyle);

            if (totalCountdownSeconds > 0.1f && completedLevelNumber < 3)
            {
                float frac = 1f - Mathf.Clamp01(countdownSeconds / totalCountdownSeconds);
                int secLeft = Mathf.CeilToInt(Mathf.Max(0.1f, countdownSeconds));
                string nextRealm = completedLevelNumber == 1 ? "NIVEL 2 · DEFENSA DE LA PLAZA" : "NIVEL 3 · FORTALEZA SCI-FI";

                GUI.Label(new Rect(midX, card.y + 206f, midW, 22f),
                    $"Viajando a <color=#FFE066><b>{nextRealm}</b></color> en <color=#FFE066><b>{secLeft} s</b></color>...", countStyle);

                Rect barOuter = new Rect(midX + 10f, card.y + 234f, midW - 20f, 18f);
                GUI.DrawTexture(new Rect(barOuter.x - 2f, barOuter.y - 2f, barOuter.width + 4f, barOuter.height + 4f), accent);
                GUI.DrawTexture(barOuter, texTrack);
                float fw = barOuter.width * frac;
                if (fw > 1f)
                {
                    GUI.DrawTexture(new Rect(barOuter.x, barOuter.y, fw, barOuter.height), fillTex);
                    GUI.DrawTexture(new Rect(barOuter.x + fw - 4f, barOuter.y - 1f, 6f, barOuter.height + 2f), texSpark);
                }
                for (int n = 1; n < 8; n++)
                    GUI.DrawTexture(new Rect(barOuter.x + barOuter.width * (n / 8f), barOuter.y, 1f, barOuter.height), texTrack);
            }
            else if (completedLevelNumber == 3)
            {
                GUI.Label(new Rect(midX, card.y + 216f, midW, 28f),
                    "<color=#FFE066><b>★  CAMPAÑA DE LOS 3 REINOS COMPLETADA  ★</b></color>", countStyle);
            }

            float btnY = card.yMax - 64f;
            if (onContinueNow != null && onSecondaryBtn != null)
            {
                float bw = 224f;
                float gap = 20f;
                float bx = card.x + (card.width - (bw * 2f + gap)) * 0.5f;
                if (GUI.Button(new Rect(bx, btnY, bw, 42f), primaryBtnLabel ?? "CONTINUAR", btnPrimaryStyle))
                    onContinueNow();
                if (GUI.Button(new Rect(bx + bw + gap, btnY, bw, 42f), secondaryBtnLabel ?? "MENÚ PRINCIPAL", btnSecStyle))
                    onSecondaryBtn();
            }
            else if (onContinueNow != null)
            {
                float bw = 290f;
                if (GUI.Button(new Rect(card.x + (card.width - bw) * 0.5f, btnY, bw, 42f), primaryBtnLabel ?? "AVANZAR AHORA →", btnPrimaryStyle))
                    onContinueNow();
            }
            else if (onSecondaryBtn != null)
            {
                float bw = 260f;
                if (GUI.Button(new Rect(card.x + (card.width - bw) * 0.5f, btnY, bw, 42f), secondaryBtnLabel ?? "MENÚ PRINCIPAL", btnSecStyle))
                    onSecondaryBtn();
            }
            else if (isOnline)
            {
                GUI.Label(new Rect(card.x + 40f, btnY + 8f, card.width - 80f, 26f),
                    "Sincronizando el cambio de reino con tu compañero online...", countStyle);
            }
        }
    }
}
