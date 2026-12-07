using UnityEngine;

namespace Kingdoms.Menu
{
    // Kbron obsidian & burnished gold Main Menu UI layered cleanly over the 3D Burning Village Diorama.
    public sealed class MainMenuUI : MonoBehaviour
    {
        enum ScreenState { Home, CreateRoom, JoinCode, PublicRooms, SoloLocal, RoomLobby, Controls, Audio }

        public MenuDioramaController diorama;
        public MainMenuLobby lobby;

        MainMenuTheme theme;
        ScreenState screen = ScreenState.Home;
        int controlsTab;

        BattleLevelId draftLevel = BattleLevelId.Level1_Village;
        int draftHostHeroSlot = 0;
        bool draftIsPublic = true;
        string draftCreateCode;
        string draftJoinCode = "";
        string copyToast = "";
        float copyToastUntil;
        Vector2 publicScroll;

        void Start()
        {
            draftCreateCode = BattleMatchConfig.GenerateRoomCode();
            if (!lobby) lobby = FindAnyObjectByType<MainMenuLobby>();
            if (!diorama) diorama = FindAnyObjectByType<MenuDioramaController>();
            SyncDiorama();
        }

        void SyncDiorama()
        {
            if (!diorama) return;
            if (lobby && lobby.InRoom)
                diorama.ShowHeroesForLevel(BattleMatchConfig.SelectedLevel, BattleMatchConfig.LocalHeroSlot);
            else
                diorama.ShowHeroesForLevel(draftLevel, draftHostHeroSlot);
        }

        void OnGUI()
        {
            BattleUIStyles.LockSkinLabels();
            if (theme == null) theme = new MainMenuTheme();

            // Automatically enter RoomLobby screen once connected to a room
            if (lobby && lobby.InRoom && screen != ScreenState.RoomLobby)
                screen = ScreenState.RoomLobby;
            else if (lobby && !lobby.InRoom && screen == ScreenState.RoomLobby)
                screen = ScreenState.Home;

            SyncDiorama();

            const float vw = 1280f;
            const float vh = 720f;
            var prev = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / vw, Screen.height / vh, 1f));

            try
            {
                // Atmospheric left shadow vignette so the UI pops while keeping the right 3D burning village crystal clear!
                GUI.DrawTexture(new Rect(0f, 0f, 700f, vh), theme.TexVignetteLeft);

                // Rastan-style chiseled 3-layer bronze/gold/crimson title crest (zero top clipping!)
                GUI.Label(new Rect(44f, 30f, 650f, 52f), "BATTLE IN KINGDOMS", theme.TitleShadow);
                GUI.Label(new Rect(42f, 28f, 650f, 52f), "BATTLE IN KINGDOMS", theme.TitleBevel);
                GUI.Label(new Rect(40f, 25f, 650f, 52f), "BATTLE IN KINGDOMS", theme.TitleMain);
                GUI.DrawTexture(new Rect(40f, 79f, 492f, 3f), theme.TexAccentGold);
                GUI.DrawTexture(new Rect(40f, 83f, 320f, 2f), theme.TexAccentCrimson);
                GUI.Label(new Rect(42f, 90f, 540f, 22f), "COOPERATIVO 2 JUGADORES  ·  EDICIÓN MULTIJUGADOR", theme.Subtitle);

                // Left-side forged iron/gold main menu panel
                Rect panel = new Rect(36f, 122f, 504f, 542f);
                GUI.Box(panel, "", theme.Panel);

                switch (screen)
                {
                    case ScreenState.Home:
                        DrawHome(panel);
                        break;
                    case ScreenState.CreateRoom:
                        DrawCreateRoom(panel);
                        break;
                    case ScreenState.JoinCode:
                        DrawJoinCode(panel);
                        break;
                    case ScreenState.PublicRooms:
                        DrawPublicRooms(panel);
                        break;
                    case ScreenState.SoloLocal:
                        DrawSoloLocal(panel);
                        break;
                    case ScreenState.RoomLobby:
                        DrawRoomLobby(panel);
                        break;
                    case ScreenState.Controls:
                        BattleControlsPanel.Draw(panel, theme, ref controlsTab, () => screen = ScreenState.Home);
                        break;
                    case ScreenState.Audio:
                        BattleAudioSettingsPanel.Draw(panel, theme, () => screen = ScreenState.Home);
                        break;
                }

                // Bottom-right sleek floating badge showing the 3D heroes currently on stage
                DrawStageHeroCaption(vw, vh);

                // Bottom-left status footer
                if (lobby && !string.IsNullOrEmpty(lobby.Status))
                {
                    GUI.Box(new Rect(36f, 672f, 496f, 32f), "", theme.SubPanel);
                    GUI.Label(new Rect(48f, 678f, 472f, 22f), lobby.Status, theme.Muted);
                }
            }
            finally
            {
                GUI.matrix = prev;
            }
        }

        void DrawHome(Rect p)
        {
            float x = p.x + 22f;
            float w = p.width - 44f;
            float y = p.y + 22f;

            GUI.Label(new Rect(x, y, w, 26f), "MENÚ PRINCIPAL", theme.SectionHeader);
            GUI.Label(new Rect(x, y + 28f, w, 36f), "El pueblo arde bajo el asedio. Forma equipo con un compañero en línea o entrena en modo local.", theme.Muted);
            y += 82f;

            if (GUI.Button(new Rect(x, y, w, 56f), "CREAR SALA ONLINE", theme.PrimaryBtn))
            {
                draftCreateCode = BattleMatchConfig.GenerateRoomCode();
                screen = ScreenState.CreateRoom;
            }
            y += 70f;

            if (GUI.Button(new Rect(x, y, w, 50f), "UNIRSE CON CÓDIGO", theme.SecondaryBtn))
                screen = ScreenState.JoinCode;
            y += 64f;

            if (GUI.Button(new Rect(x, y, w, 50f), "UNIRSE A SALAS PÚBLICAS", theme.SecondaryBtn))
            {
                screen = ScreenState.PublicRooms;
                if (lobby) lobby.OpenPublicBrowser();
            }
            y += 64f;

            if (GUI.Button(new Rect(x, y, w, 48f), "JUGAR SOLO / PRUEBA LOCAL", theme.SecondaryBtn))
                screen = ScreenState.SoloLocal;
            y += 74f;

            // Quick level roster summary card (generous height so ZERO line wraps clip!)
            GUI.Box(new Rect(x, y, w, 108f), "", theme.SubPanel);
            GUI.Label(new Rect(x + 12f, y + 8f, w - 24f, 20f), "HÉROES POR NIVEL (2 JUGADORES):", theme.BadgeGold);
            GUI.Label(new Rect(x + 12f, y + 32f, w - 24f, 36f), "• Nivel 1 (Pueblo) y Nivel 2 (Supervivencia):\n   Guerrero y Mago", theme.Label);
            GUI.Label(new Rect(x + 12f, y + 72f, w - 24f, 24f), "• Nivel 3 (Fortaleza Sci-Fi):  Animal Ágil y Valkiria", theme.BadgeCyan);

            float footW = (w - 16f) / 3f;
            if (GUI.Button(new Rect(x, p.yMax - 48f, footW, 36f), "Salir", theme.DangerBtn))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            if (GUI.Button(new Rect(x + footW + 8f, p.yMax - 48f, footW, 36f), "AUDIO", theme.SecondaryBtn))
                screen = ScreenState.Audio;
            if (GUI.Button(new Rect(x + (footW + 8f) * 2f, p.yMax - 48f, footW, 36f), "CONTROLES", theme.SecondaryBtn))
                screen = ScreenState.Controls;
        }

        void DrawCreateRoom(Rect p)
        {
            float x = p.x + 20f;
            float w = p.width - 40f;
            float y = p.y + 16f;

            GUI.Label(new Rect(x, y, w, 26f), "CREAR SALA ONLINE", theme.SectionHeader);
            y += 32f;

            // 1. Level selector
            GUI.Label(new Rect(x, y, w, 20f), "1. ELIGE EL NIVEL:", theme.BadgeGold);
            y += 24f;
            DrawLevelPicker(x, ref y, w);
            y += 8f;

            // 2. Character split selector (strictly 2 heroes for the selected level!)
            GUI.Label(new Rect(x, y, w, 20f), "2. ELIGE TU PERSONAJE (TU COMPAÑERO USARÁ EL OTRO):", theme.BadgeGold);
            y += 24f;
            DrawCharacterSplitCards(x, ref y, w, draftLevel, ref draftHostHeroSlot);
            y += 10f;

            // 3. Visibility (Public needs NO code; Private uses a shareable code!)
            GUI.Label(new Rect(x, y, w, 20f), "3. TIPO DE SALA:", theme.BadgeGold);
            y += 24f;
            float halfW = (w - 10f) * 0.5f;
            if (GUI.Button(new Rect(x, y, halfW, 34f), "SALA PÚBLICA", draftIsPublic ? theme.TabBtnActive : theme.TabBtn))
                draftIsPublic = true;
            if (GUI.Button(new Rect(x + halfW + 10f, y, halfW, 34f), "PRIVADA (CON CÓDIGO)", !draftIsPublic ? theme.TabBtnActive : theme.TabBtn))
                draftIsPublic = false;
            y += 42f;

            if (draftIsPublic)
            {
                GUI.Label(new Rect(x, y + 2f, w, 34f), "Aparecerá automáticamente en «Salas públicas» sin necesidad de compartir código.", theme.Muted);
            }
            else
            {
                GUI.Label(new Rect(x, y + 4f, 70f, 24f), "Código:", theme.Label);
                draftCreateCode = GUI.TextField(new Rect(x + 68f, y, w - 184f, 32f), draftCreateCode, 16, theme.InputField).ToUpperInvariant();
                if (GUI.Button(new Rect(x + w - 108f, y, 108f, 32f), "Aleatorio", theme.SmallBtn))
                    draftCreateCode = BattleMatchConfig.GenerateRoomCode();
            }
            y += 46f;

            GUI.enabled = !lobby || !lobby.Busy;
            if (GUI.Button(new Rect(x, p.yMax - 54f, w - 126f, 40f), draftIsPublic ? "CREAR SALA PÚBLICA" : "CREAR SALA PRIVADA", theme.PrimaryBtn))
            {
                string roomId = draftIsPublic ? BattleMatchConfig.GenerateRoomCode() : draftCreateCode;
                if (lobby) lobby.CreateRoom(roomId, draftLevel, draftIsPublic, draftHostHeroSlot);
            }
            GUI.enabled = true;

            if (GUI.Button(new Rect(x + w - 116f, p.yMax - 54f, 116f, 40f), "Volver", theme.SecondaryBtn))
                screen = ScreenState.Home;
        }

        void DrawJoinCode(Rect p)
        {
            float x = p.x + 22f;
            float w = p.width - 44f;
            float y = p.y + 24f;

            GUI.Label(new Rect(x, y, w, 28f), "UNIRSE CON CÓDIGO", theme.SectionHeader);
            GUI.Label(new Rect(x, y + 32f, w, 40f), "Escribe el código que te compartió el anfitrión (ej. BK-4821) para entrar directo a su sala y ver qué personaje te toca.", theme.Muted);
            y += 96f;

            GUI.Label(new Rect(x, y, w, 22f), "CÓDIGO DE SALA:", theme.BadgeGold);
            y += 26f;
            draftJoinCode = GUI.TextField(new Rect(x, y, w, 44f), draftJoinCode, 20, theme.InputField).ToUpperInvariant();
            y += 62f;

            GUI.enabled = !lobby || !lobby.Busy;
            if (GUI.Button(new Rect(x, y, w, 50f), "ENTRAR A LA SALA", theme.PrimaryBtn))
            {
                if (lobby) lobby.JoinRoom(draftJoinCode);
            }
            GUI.enabled = true;

            if (GUI.Button(new Rect(x, p.yMax - 54f, 140f, 40f), "Volver", theme.SecondaryBtn))
                screen = ScreenState.Home;
        }

        void DrawPublicRooms(Rect p)
        {
            float x = p.x + 20f;
            float w = p.width - 40f;
            float y = p.y + 18f;

            GUI.Label(new Rect(x, y, w - 128f, 26f), "SALAS PÚBLICAS DISPONIBLES", theme.SectionHeader);
            GUI.enabled = !lobby || !lobby.Busy;
            if (GUI.Button(new Rect(x + w - 122f, y - 2f, 122f, 30f), "Actualizar", theme.SmallBtn))
            {
                if (lobby) lobby.OpenPublicBrowser();
            }
            GUI.enabled = true;
            y += 38f;

            Rect listBox = new Rect(x, y, w, p.height - 126f);
            GUI.Box(listBox, "", theme.SubPanel);

            if (!lobby || lobby.PublicRooms.Count == 0)
            {
                GUI.Label(new Rect(x + 16f, y + 26f, w - 32f, 60f),
                    lobby && lobby.Busy
                        ? "Buscando partidas públicas en Photon Fusion..."
                        : "No hay salas públicas abiertas en este momento.\n\nPuedes crear una sala pública y aparecerá aquí al instante para otros jugadores.",
                    theme.Muted);
            }
            else
            {
                float contentH = lobby.PublicRooms.Count * 80f + 12f;
                publicScroll = GUI.BeginScrollView(new Rect(listBox.x + 6f, listBox.y + 6f, listBox.width - 12f, listBox.height - 12f),
                    publicScroll, new Rect(0f, 0f, listBox.width - 30f, contentH));

                for (int i = 0; i < lobby.PublicRooms.Count; i++)
                {
                    var r = lobby.PublicRooms[i];
                    Rect card = new Rect(4f, 4f + i * 78f, listBox.width - 38f, 72f);
                    GUI.Box(card, "", theme.Card);
                    string freeHero = BattleMatchConfig.HeroName(r.Level, 1 - r.HostHeroSlot);
                    GUI.Label(new Rect(card.x + 12f, card.y + 6f, card.width - 124f, 24f), $"Sala Pública #{i + 1}  ·  {BattleMatchConfig.LevelShort(r.Level)}", theme.LabelSingleLine);
                    GUI.Label(new Rect(card.x + 12f, card.y + 28f, card.width - 124f, 22f), $"Jugadores: {r.PlayerCount}/{r.MaxPlayers}  |  Libre: {freeHero}", theme.BadgeCyan);
                    GUI.Label(new Rect(card.x + 12f, card.y + 49f, card.width - 124f, 20f), BattleMatchConfig.LevelSubtitle(r.Level), theme.Muted);

                    GUI.enabled = r.IsOpen && !lobby.Busy;
                    if (GUI.Button(new Rect(card.xMax - 110f, card.y + 18f, 100f, 36f), "ENTRAR", theme.PrimaryBtn))
                        lobby.JoinRoom(r.Code, isPublicEntry: true);
                    GUI.enabled = true;
                }
                GUI.EndScrollView();
            }

            if (GUI.Button(new Rect(x, p.yMax - 52f, 140f, 38f), "Volver", theme.SecondaryBtn))
            {
                if (lobby) lobby.LeaveRoomOrLobby();
                screen = ScreenState.Home;
            }
            if (GUI.Button(new Rect(x + w - 216f, p.yMax - 52f, 216f, 38f), "Crear sala pública", theme.PrimaryBtn))
            {
                draftIsPublic = true;
                draftCreateCode = BattleMatchConfig.GenerateRoomCode();
                screen = ScreenState.CreateRoom;
            }
        }

        void DrawSoloLocal(Rect p)
        {
            float x = p.x + 20f;
            float w = p.width - 40f;
            float y = p.y + 18f;

            GUI.Label(new Rect(x, y, w, 26f), "JUGAR SOLO / PRUEBA LOCAL", theme.SectionHeader);
            GUI.Label(new Rect(x, y + 28f, w, 24f), "Prueba cualquier nivel al instante (Tab alterna entre ambos héroes).", theme.Muted);
            y += 62f;

            GUI.Label(new Rect(x, y, w, 20f), "1. ELIGE EL NIVEL:", theme.BadgeGold);
            y += 24f;
            DrawLevelPicker(x, ref y, w);
            y += 12f;

            GUI.Label(new Rect(x, y, w, 20f), "2. PERSONAJE INICIAL:", theme.BadgeGold);
            y += 24f;
            DrawCharacterSplitCards(x, ref y, w, draftLevel, ref draftHostHeroSlot);

            if (GUI.Button(new Rect(x, p.yMax - 102f, w, 38f), "PROBAR PROTOTIPO 3D · ISLAS CELESTES (MARIO GALAXY)", theme.SecondaryBtn))
            {
                BattleMatchConfig.LaunchedFromMenu = true;
                BattleMatchConfig.IsOnline = false;
                BattleMatchConfig.IsHost = true;
                BattleMatchConfig.HostHeroSlot = 0;
                UnityEngine.SceneManagement.SceneManager.LoadScene("Plataformas3D_Prueba");
            }

            if (GUI.Button(new Rect(x, p.yMax - 54f, w - 126f, 40f), "INICIAR PARTIDA LOCAL", theme.PrimaryBtn))
            {
                if (lobby) lobby.LaunchSoloLocal(draftLevel, draftHostHeroSlot);
            }
            if (GUI.Button(new Rect(x + w - 116f, p.yMax - 54f, 116f, 40f), "Volver", theme.SecondaryBtn))
                screen = ScreenState.Home;
        }

        void DrawRoomLobby(Rect p)
        {
            float x = p.x + 20f;
            float w = p.width - 40f;
            float y = p.y + 18f;

            bool isHost = lobby && lobby.IsHost;
            var lvl = BattleMatchConfig.SelectedLevel;
            int hostSlot = BattleMatchConfig.HostHeroSlot;
            int count = lobby ? lobby.PlayerCount : 1;

            GUI.Label(new Rect(x, y, w, 26f), isHost ? "SALA DE ESPERA · ANFITRIÓN" : "SALA DE ESPERA · INVITADO", theme.SectionHeader);
            y += 32f;

            // Room banner: Public rooms hide the internal room code completely; Private rooms show the shareable code + Copy button!
            GUI.Box(new Rect(x, y, w, 62f), "", theme.SubPanel);
            if (BattleMatchConfig.IsPublicRoom)
            {
                GUI.Label(new Rect(x + 12f, y + 7f, w - 24f, 24f),
                    "SALA PÚBLICA  ·  VISIBLE EN EL LISTADO",
                    theme.BadgeGold);
                GUI.Label(new Rect(x + 12f, y + 32f, w - 24f, 24f),
                    $"{BattleMatchConfig.LevelShort(lvl)}  ·  Jugadores: {count}/2",
                    theme.LabelSingleLine);
            }
            else
            {
                GUI.Label(new Rect(x + 12f, y + 7f, w - 144f, 24f),
                    $"CÓDIGO PRIVADO: {BattleMatchConfig.RoomCode}",
                    theme.BadgeGold);
                GUI.Label(new Rect(x + 12f, y + 32f, w - 144f, 24f),
                    $"{BattleMatchConfig.LevelShort(lvl)}  ·  Jugadores: {count}/2",
                    theme.LabelSingleLine);
                if (GUI.Button(new Rect(x + w - 126f, y + 14f, 116f, 34f), "Copiar código", theme.SmallBtn))
                {
                    GUIUtility.systemCopyBuffer = BattleMatchConfig.RoomCode;
                    copyToast = "¡Copiado!";
                    copyToastUntil = Time.time + 2.2f;
                }
                if (Time.time < copyToastUntil)
                    GUI.Label(new Rect(x + w - 126f, y + 63f, 118f, 20f), copyToast, theme.BadgeCyan);
            }
            y += 72f;

            // Host can still change the level right in the lobby!
            if (isHost)
            {
                GUI.Label(new Rect(x, y, w, 22f), "NIVEL DE LA PARTIDA:", theme.BadgeGold);
                y += 23f;
                float bw = (w - 12f) / 3f;
                for (int i = 0; i < 3; i++)
                {
                    var id = (BattleLevelId)i;
                    string lbl = i == 0 ? "Nivel 1" : i == 1 ? "Nivel 2" : "Nivel 3";
                    if (GUI.Button(new Rect(x + i * (bw + 6f), y, bw, 32f), lbl, lvl == id ? theme.TabBtnActive : theme.TabBtn))
                        lobby.UpdateHostRoomSelection(id, hostSlot);
                }
                y += 40f;
            }

            // Character assignment cards (Repartirse los 2 personajes del nivel!)
            GUI.Label(new Rect(x, y, w, 22f), "REPARTO DE PERSONAJES:", theme.BadgeGold);
            y += 23f;

            string p1Hero = BattleMatchConfig.HeroName(lvl, hostSlot);
            string p2Hero = BattleMatchConfig.HeroName(lvl, 1 - hostSlot);

            GUI.Box(new Rect(x, y, w, 68f), "", isHost ? theme.CardSelected : theme.Card);
            GUI.Label(new Rect(x + 12f, y + 7f, w - 24f, 24f), $"JUGADOR 1 (Anfitrión){(isHost ? " [TÚ]" : "")} → {p1Hero}", theme.LabelSingleLine);
            GUI.Label(new Rect(x + 12f, y + 32f, w - 24f, 32f), BattleMatchConfig.HeroRoleDesc(lvl, hostSlot), theme.Muted);
            y += 74f;

            GUI.Box(new Rect(x, y, w, 68f), "", !isHost ? theme.CardSelected : theme.Card);
            string p2State = count >= 2 ? (isHost ? "CONECTADO" : "[TÚ]") : "Esperando...";
            GUI.Label(new Rect(x + 12f, y + 7f, w - 24f, 24f), $"JUGADOR 2 (Invitado) {p2State} → {p2Hero}", theme.LabelSingleLine);
            GUI.Label(new Rect(x + 12f, y + 32f, w - 24f, 32f), BattleMatchConfig.HeroRoleDesc(lvl, 1 - hostSlot), theme.Muted);
            y += 76f;

            if (isHost)
            {
                if (GUI.Button(new Rect(x, y, w, 34f), "INTERCAMBIAR PERSONAJES (J1 ↔ J2)", theme.SecondaryBtn))
                    lobby.UpdateHostRoomSelection(lvl, 1 - hostSlot);
            }

            // Bottom action buttons
            if (isHost)
            {
                bool ready = count >= 2;
                GUI.enabled = ready && !lobby.Busy;
                string launchLbl = ready ? "INICIAR PARTIDA (2/2)" : "ESPERANDO COMPAÑERO (1/2)...";
                if (GUI.Button(new Rect(x, p.yMax - 54f, w - 146f, 42f), launchLbl, theme.PrimaryBtn))
                    lobby.HostLaunchOnlineMatch();
                GUI.enabled = true;
            }
            else
            {
                GUI.Box(new Rect(x, p.yMax - 54f, w - 146f, 42f), "", theme.SubPanel);
                GUI.Label(new Rect(x + 12f, p.yMax - 44f, w - 166f, 24f), "Esperando que el anfitrión inicie...", theme.BadgeCyan);
            }

            if (GUI.Button(new Rect(x + w - 136f, p.yMax - 54f, 136f, 42f), "Salir sala", theme.DangerBtn))
            {
                if (lobby) lobby.LeaveRoomOrLobby();
                screen = ScreenState.Home;
            }
        }

        void DrawLevelPicker(float x, ref float y, float w)
        {
            for (int i = 0; i < 3; i++)
            {
                var id = (BattleLevelId)i;
                bool sel = draftLevel == id;
                Rect r = new Rect(x, y, w, 54f);
                if (GUI.Button(r, "", sel ? theme.CardSelected : theme.Card))
                    draftLevel = id;

                string rosterTag = id == BattleLevelId.Level3_ShootEmUp ? "[Animal Ágil + Valkiria]" : "[Guerrero + Mago]";
                GUI.Label(new Rect(r.x + 12f, r.y + 6f, r.width - 24f, 24f), $"{BattleMatchConfig.LevelShort(id)}  {rosterTag}", sel ? theme.BadgeGold : theme.LabelSingleLine);
                GUI.Label(new Rect(r.x + 12f, r.y + 30f, r.width - 24f, 22f), BattleMatchConfig.LevelSubtitle(id), theme.Muted);
                y += 60f;
            }
        }

        void DrawCharacterSplitCards(float x, ref float y, float w, BattleLevelId level, ref int chosenSlot)
        {
            float half = (w - 10f) * 0.5f;
            for (int slot = 0; slot < 2; slot++)
            {
                bool sel = chosenSlot == slot;
                Rect c = new Rect(x + slot * (half + 10f), y, half, 78f);
                if (GUI.Button(c, "", sel ? theme.CardSelected : theme.Card))
                    chosenSlot = slot;

                GUI.Label(new Rect(c.x + 10f, c.y + 7f, c.width - 20f, 24f),
                    BattleMatchConfig.HeroName(level, slot) + (sel ? " ★ TÚ" : " (J2)"),
                    sel ? theme.BadgeGold : theme.LabelSingleLine);
                GUI.Label(new Rect(c.x + 10f, c.y + 32f, c.width - 20f, 44f),
                    BattleMatchConfig.HeroRoleDesc(level, slot),
                    theme.Muted);
            }
            y += 84f;
        }

        void DrawStageHeroCaption(float vw, float vh)
        {
            var lvl = (lobby && lobby.InRoom) ? BattleMatchConfig.SelectedLevel : draftLevel;
            int mySlot = (lobby && lobby.InRoom) ? BattleMatchConfig.LocalHeroSlot : draftHostHeroSlot;
            Rect box = new Rect(vw - 392f, vh - 88f, 360f, 60f);
            GUI.Box(box, "", theme.SubPanel);
            GUI.Label(new Rect(box.x + 14f, box.y + 7f, box.width - 28f, 24f),
                $"EQUIPO · {BattleMatchConfig.HeroName(lvl, 0)}  &  {BattleMatchConfig.HeroName(lvl, 1)}",
                theme.BadgeGold);
            GUI.Label(new Rect(box.x + 14f, box.y + 32f, box.width - 28f, 22f),
                $"Tu personaje resaltado: {BattleMatchConfig.HeroName(lvl, mySlot)}",
                theme.Muted);
        }
    }
}
