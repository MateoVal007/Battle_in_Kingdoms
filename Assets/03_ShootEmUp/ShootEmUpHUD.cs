using System.Linq;
using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kingdoms.ShootEmUp
{
    /// <summary>
    /// Sleek Sci-Fi / Dark-Fantasy HUD for Level 3:
    /// - Translucent obsidian glass Hero Cards with REAL framed portraits (Animal Ágil & Valkiria),
    ///   segmented HP with God-of-War damage trail, glowing Energy Shield bar, and Charge/Wings gauge.
    /// - Compact Top-Center Command Pill with big crimson Hearts (♥), Gold Stars (★), Special [C] & level progress.
    /// - Clean, unobstructed playfield (debug jump tray hidden behind F1).
    /// </summary>
    public sealed class ShootEmUpHUD : MonoBehaviour
    {
        public ShootEmUpManager manager;

        readonly float[] heroLagHp = { 100f, 100f };
        float bossLagHp = -1f;
        float lastTickTime;
        bool showDebugSections;

        Texture2D portraitAnimal, portraitValkyrie;
        Texture2D texGlass, texGlassDim, texTrack, texHp, texHpLag, texArmor, texGlide, texCharge;
        Texture2D texGold, texCyan, texMuted, texComboActive, texProgFill, texDivider, texWhite;
        GUIStyle nameStyle, badgeStyle, hpValStyle, subStyle, heartStyle, livesStyle, starStyle, modeStyle, comboStyle, alertStyle, btnStyle, modalTitleStyle;

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        void EnsureAssets()
        {
            if (texTrack) return;
            portraitAnimal   = Resources.Load<Texture2D>("Portraits/Portrait_Animal_TalkSheet");
            portraitValkyrie = Resources.Load<Texture2D>("Portraits/Portrait_Valkiria_TalkSheet");
            if (portraitAnimal) portraitAnimal.filterMode = FilterMode.Point;
            if (portraitValkyrie) portraitValkyrie.filterMode = FilterMode.Point;

            texGlass       = MakeTex(new Color(0.04f, 0.05f, 0.09f, 0.80f));
            texGlassDim    = MakeTex(new Color(0.04f, 0.05f, 0.08f, 0.64f));
            texTrack       = MakeTex(new Color(0.02f, 0.02f, 0.04f, 0.92f));
            texHp          = MakeTex(new Color(0.88f, 0.16f, 0.22f, 1.00f));
            texHpLag       = MakeTex(new Color(0.98f, 0.74f, 0.22f, 0.95f));
            texArmor       = MakeTex(new Color(0.26f, 0.78f, 1.00f, 1.00f));
            texGlide       = MakeTex(new Color(0.24f, 0.94f, 0.82f, 1.00f));
            texCharge      = MakeTex(new Color(0.98f, 0.60f, 0.14f, 1.00f));
            texGold        = MakeTex(new Color(0.92f, 0.72f, 0.26f, 0.96f));
            texCyan        = MakeTex(new Color(0.28f, 0.88f, 1.00f, 0.95f));
            texMuted       = MakeTex(new Color(0.32f, 0.34f, 0.42f, 0.72f));
            texComboActive = MakeTex(new Color(0.26f, 0.96f, 1.00f, 1.00f));
            texProgFill    = MakeTex(new Color(0.32f, 0.86f, 1.00f, 0.92f));
            texDivider     = MakeTex(new Color(0.02f, 0.02f, 0.05f, 0.60f));
            texWhite       = MakeTex(Color.white);

            nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(nameStyle, new Color(1.0f, 0.93f, 0.72f));

            badgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            BattleUIStyles.SetTextColor(badgeStyle, new Color(0.56f, 0.92f, 1.0f));

            hpValStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(hpValStyle, new Color(0.99f, 0.98f, 0.96f));

            subStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(subStyle, new Color(0.80f, 0.86f, 0.94f));

            heartStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(heartStyle, new Color(1.0f, 0.24f, 0.32f));

            livesStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(livesStyle, new Color(1.0f, 0.95f, 0.88f));

            starStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(starStyle, new Color(1.0f, 0.86f, 0.28f));

            modeStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(modeStyle, new Color(0.68f, 0.90f, 1.0f));

            comboStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            BattleUIStyles.SetTextColor(comboStyle, new Color(1.0f, 0.88f, 0.36f));

            alertStyle = new GUIStyle(VillageFantasyHUD.PlateStyle) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(alertStyle, new Color(1.0f, 0.44f, 0.22f));

            btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(btnStyle, new Color(0.98f, 0.90f, 0.68f));

            modalTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(modalTitleStyle, new Color(1.0f, 0.88f, 0.42f));
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                showDebugSections = !showDebugSections;
        }

        void DrawGlassBox(Rect r, Texture2D bg, Texture2D border, float bw = 1.5f)
        {
            GUI.DrawTexture(new Rect(r.x - bw, r.y - bw, r.width + bw * 2f, r.height + bw * 2f), border);
            GUI.DrawTexture(r, bg);
        }

        void DrawSegmentedBar(Rect r, float frac, Texture2D fill, float lagFrac = -1f, int notches = 5)
        {
            GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), texMuted);
            GUI.DrawTexture(r, texTrack);
            if (lagFrac > frac && lagFrac > 0f)
                GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(lagFrac), r.height), texHpLag);
            if (frac > 0f)
                GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(frac), r.height), fill);
            for (int i = 1; i < notches; i++)
                GUI.DrawTexture(new Rect(r.x + r.width * (i / (float)notches), r.y, 1f, r.height), texDivider);
        }

        void DrawHeroCard(Rect rect, ShootEmUpHero h, int idx, float dt, bool portraitOnRight)
        {
            bool isLocal = manager.ActiveLocalHero == idx;
            Texture2D accent = isLocal ? (h.IsAnimal ? texCyan : texGold) : texMuted;
            DrawGlassBox(rect, isLocal ? texGlass : texGlassDim, accent, isLocal ? 1.5f : 1f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2.5f), accent);

            // Smooth trailing HP
            if (h.health > heroLagHp[idx]) heroLagHp[idx] = h.health;
            else heroLagHp[idx] = Mathf.MoveTowards(heroLagHp[idx], h.health, 46f * dt);

            // Framed Character Portrait (crisp 1-frame crop from 4-frame sheet!)
            float avSize = 64f;
            Rect avRect = portraitOnRight
                ? new Rect(rect.xMax - avSize - 9f, rect.y + 10f, avSize, avSize)
                : new Rect(rect.x + 9f, rect.y + 10f, avSize, avSize);
            DrawGlassBox(avRect, texTrack, accent, 1.5f);
            Texture2D sheet = h.IsAnimal ? portraitAnimal : portraitValkyrie;
            if (sheet)
            {
                int frames = Mathf.Max(1, Mathf.RoundToInt((float)sheet.width / Mathf.Max(1, sheet.height)));
                GUI.DrawTextureWithTexCoords(avRect, sheet, new Rect(0f, 0f, 1f / frames, 1f), true);
            }

            float cx = portraitOnRight ? rect.x + 12f : avRect.xMax + 10f;
            float cw = rect.width - avSize - 31f;

            string roleTag = manager.OnlineModeLocked ? (isLocal ? "TÚ" : "ALIADO") : (isLocal ? "ACTIVO" : "TAB");
            string stateTag = h.IsDown ? "CAÍDO"
                : h.IsFlying ? $"VUELO {Mathf.RoundToInt(h.AimAngleDeg)}°"
                : h.IsGliding ? "PLANEO"
                : h.IsClimbing ? "ESCALERA"
                : h.IsCrouching ? "AGACHADO"
                : "A PIE";

            GUI.Label(new Rect(cx, rect.y + 7f, cw * 0.62f, 20f), h.DisplayName.ToUpperInvariant(), nameStyle);
            GUI.Label(new Rect(cx + cw * 0.42f, rect.y + 8f, cw * 0.58f, 18f), $"{roleTag} · {stateTag}", badgeStyle);

            // HP Bar
            float maxHp = Mathf.Max(1f, manager.config.maxHealth);
            Rect hpRect = new Rect(cx, rect.y + 30f, cw, 16f);
            DrawSegmentedBar(hpRect, h.health / maxHp, texHp, heroLagHp[idx] / maxHp, 5);
            string hpTxt = h.IsDown
                ? (manager.TeamLives > 0 ? "CAÍDO · [T] Revivir" : "CAÍDO · Sin vidas")
                : $"HP  {h.health}/{manager.config.maxHealth}";
            GUI.Label(new Rect(hpRect.x + 6f, hpRect.y - 1f, hpRect.width - 12f, 18f), hpTxt, hpValStyle);

            // Dual bottom bars: Energy Shield (BOTH heroes!) + Charge / Wings
            float halfW = (cw - 8f) * 0.5f;
            float armFrac = h.armor / Mathf.Max(1f, (float)manager.config.maxValkyrieArmor);
            DrawSegmentedBar(new Rect(cx, rect.y + 52f, halfW, 10f), armFrac, texArmor, -1f, 4);
            GUI.Label(new Rect(cx, rect.y + 64f, halfW, 14f), $"ESCUDO {h.armor}/{manager.config.maxValkyrieArmor}", subStyle);

            if (h.IsAnimal)
            {
                DrawSegmentedBar(new Rect(cx + halfW + 8f, rect.y + 52f, halfW, 10f), h.ChargeProgress, texCharge, -1f, 4);
                string chTxt = h.ChargeProgress > 0.05f ? $"CARGA {Mathf.RoundToInt(h.ChargeProgress * 100f)}%" : "ARCO PERF.";
                GUI.Label(new Rect(cx + halfW + 8f, rect.y + 64f, halfW, 14f), chTxt, subStyle);
            }
            else
            {
                float glideFrac = h.GlideEnergy / Mathf.Max(0.1f, manager.config.valkyrieGlideDuration);
                DrawSegmentedBar(new Rect(cx + halfW + 8f, rect.y + 52f, halfW, 10f), glideFrac, texGlide, -1f, 4);
                GUI.Label(new Rect(cx + halfW + 8f, rect.y + 64f, halfW, 14f), $"ALAS {h.GlideEnergy:F1}s", subStyle);
            }
        }

        void DrawCenterCommandBar(Rect r)
        {
            bool intense = manager.ComboActive || manager.BossEncounterLocked;
            DrawGlassBox(r, texGlass, intense ? texCyan : texGold, 1.5f);

            string modeTitle = manager.Mode switch
            {
                LevelMode.Flight => manager.BossEncounterLocked ? "JEFE DE LA FORTALEZA" : "VUELO 360° · FORTALEZA SCI-FI",
                LevelMode.OnFoot => "ASALTO A PIE · NIVEL 3",
                LevelMode.TransitionToFlight => "DESPEGUE 360°",
                LevelMode.TransitionToFoot => "ATERRIZAJE",
                LevelMode.Victory => "¡NIVEL 3 COMPLETADO!",
                LevelMode.Defeat => "DERROTA",
                _ => "NIVEL 3"
            };
            GUI.Label(new Rect(r.x + 8f, r.y + 4f, r.width - 16f, 16f), modeTitle, modeStyle);

            int lives = Mathf.Max(0, manager.TeamLives);
            int heartsShow = Mathf.Min(lives, 5);
            string hearts = heartsShow > 0 ? string.Join(" ", new string('♥', heartsShow).ToCharArray()) : "✕";

            GUI.Label(new Rect(r.x + 12f, r.y + 20f, 106f, 24f), hearts, heartStyle);
            GUI.Label(new Rect(r.x + 106f, r.y + 23f, 78f, 20f), $"VIDAS x{lives}", livesStyle);
            GUI.Label(new Rect(r.x + 184f, r.y + 22f, 92f, 22f), $"PTS {manager.Score}", starStyle);

            string comboTxt = manager.ComboActive ? $"ESPECIAL {manager.ComboActiveLeft:F1}s"
                : manager.ComboCooldownLeft > 0f ? $"[C] {manager.ComboCooldownLeft:F0}s"
                : "[C] ESPECIAL LISTA";
            BattleUIStyles.SetTextColor(comboStyle, manager.ComboActive ? new Color(0.32f, 0.98f, 1.0f)
                : manager.ComboCooldownLeft > 0f ? new Color(0.68f, 0.72f, 0.78f)
                : new Color(1.0f, 0.88f, 0.30f));
            GUI.Label(new Rect(r.x + 266f, r.y + 23f, r.width - 278f, 20f), comboTxt, comboStyle);

            // Sleek thin progress thread + combo meter along bottom edge
            float comboFrac = manager.ComboActive
                ? Mathf.Clamp01(manager.ComboActiveLeft / Mathf.Max(0.1f, manager.config.comboDuration))
                : (manager.ComboCooldownLeft > 0f ? 1f - Mathf.Clamp01(manager.ComboCooldownLeft / Mathf.Max(0.1f, manager.config.comboCooldown)) : 1f);
            float progFrac = Mathf.Clamp01(manager.ScrollX / 840f);
            float halfW = (r.width - 28f) * 0.5f;
            DrawSegmentedBar(new Rect(r.x + 10f, r.y + 49f, halfW, 7f), comboFrac, manager.ComboActive ? texComboActive : texGold, -1f, 5);
            DrawSegmentedBar(new Rect(r.x + 18f + halfW, r.y + 49f, halfW, 7f), progFrac, texProgFill, -1f, 8);
        }

        void OnGUI()
        {
            if (!manager || BattlePauseMenu.IsPaused || ShootEmUpIntroDialogue.IsBlockingSimulation) return;
            EnsureAssets();
            BattleUIStyles.LockSkinLabels();

            float dt = lastTickTime > 0f ? Mathf.Clamp(Time.time - lastTickTime, 0f, 0.05f) : 0.016f;
            lastTickTime = Time.time;

            const float vw = 1280f;
            const float vh = 720f;
            var prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / vw, Screen.height / vh, 1f));

            try
            {
                var session = ShootEmUpSession.Instance;
                bool isOnline = manager.IsOnlineSession || manager.OnlineModeLocked || manager.externalClientMode
                    || (session && (session.Connected || session.onlineRequested));
                bool showAnimal = !isOnline || manager.ActiveLocalHero == 0;
                bool showValkyrie = !isOnline || manager.ActiveLocalHero == 1;

                // 1. Sleek Top-Left (Animal Ágil) & Top-Right (Valkiria) Portrait Cards — Online shows ONLY local player's hero!
                if (showAnimal && manager.heroes.Length > 0 && manager.heroes[0])
                    DrawHeroCard(new Rect(14f, 12f, 368f, 84f), manager.heroes[0], 0, dt, portraitOnRight: false);
                if (showValkyrie && manager.heroes.Length > 1 && manager.heroes[1])
                    DrawHeroCard(new Rect(vw - 382f, 12f, 368f, 84f), manager.heroes[1], 1, dt, portraitOnRight: true);

                // 2. Compact Top-Center Command Pill (below discrete Esc pause button)
                DrawCenterCommandBar(new Rect(412f, 30f, 456f, 64f));

                // 3. Compact Online Room Pill
                if (session && (session.Connected || session.onlineRequested || manager.OnlineModeLocked))
                {
                    string code = !string.IsNullOrWhiteSpace(session.room) ? session.room : BattleMatchConfig.RoomCode;
                    string roomTag = BattleMatchConfig.IsPublicRoom ? "Sala Pública" : $"Sala {code}";
                    string onlineBadge = session.Connected
                        ? $"ONLINE · {roomTag} ({session.PlayerCount}/2)"
                        : $"ONLINE · {roomTag} · {session.status}";
                    DrawGlassBox(new Rect(14f, 102f, 240f, 22f), texGlassDim, texMuted, 1f);
                    GUI.Label(new Rect(22f, 104f, 224f, 18f), onlineBadge, subStyle);
                }

                float bossY = 104f;
                var activeBoss = manager.ActiveBoss && manager.ActiveBoss.Alive
                    ? manager.ActiveBoss
                    : manager.Enemies.FirstOrDefault(e => e && e.IsBoss && e.Alive && Mathf.Abs(e.transform.position.x - manager.ScrollX) < 16f);

                if (activeBoss)
                {
                    if (bossLagHp < 0f || activeBoss.Health > bossLagHp) bossLagHp = activeBoss.Health;
                    else bossLagHp = Mathf.MoveTowards(bossLagHp, activeBoss.Health, activeBoss.maxHealth * 0.25f * dt);

                    bool enraged = activeBoss.Health <= activeBoss.maxHealth / 2;
                    string bossTitle = activeBoss.kind == EnemyKind.DragonBoss
                        ? (enraged ? "JEFE FINAL · DRAGÓN INFERNAL (FASE 2 · FURIA)" : "JEFE FINAL · DRAGÓN INFERNAL")
                        : (enraged ? "REACTOR DE LA FORTALEZA (SOBRECARGA)" : "REACTOR DE LA FORTALEZA");
                    VillageFantasyHUD.DrawForgedBossBar(new Rect(370f, bossY, 540f, 56f), bossTitle, activeBoss.Health, activeBoss.maxHealth, bossLagHp);

                    if (manager.BossAlertLeft > 0f && Mathf.FloorToInt(Time.time * 5f) % 2 == 0)
                    {
                        string warn = activeBoss.kind == EnemyKind.DragonBoss
                            ? "⚠  ¡JEFE FINAL EN ARENA!  DRAGÓN INFERNAL  ⚠"
                            : "⚠  ¡ALERTA DE JEFE!  REACTOR DE LA FORTALEZA  ⚠";
                        GUI.Box(new Rect(340f, bossY + 62f, 600f, 34f), warn, alertStyle);
                    }
                }
                else
                {
                    bossLagHp = -1f;
                    if (manager.Mode == LevelMode.OnFoot && manager.RemainingChamberEnemies > 0 && !string.IsNullOrEmpty(manager.ChamberGateHint))
                    {
                        var curHero = manager.heroes[Mathf.Clamp(manager.ActiveLocalHero, 0, manager.heroes.Length - 1)];
                        if (curHero && curHero.transform.position.x >= 225f && curHero.transform.position.x <= 322f)
                        {
                            DrawGlassBox(new Rect(340f, bossY, 600f, 28f), texGlass, texCyan, 1f);
                            GUI.Label(new Rect(350f, bossY + 4f, 580f, 20f), manager.ChamberGateHint, VillageFantasyHUD.NoticeStyle);
                        }
                    }
                }

                // 4. Clean Notice Ribbon
                if (!string.IsNullOrEmpty(manager.Notice))
                {
                    Rect noticeBox = new Rect(220f, vh - 44f, 840f, 30f);
                    DrawGlassBox(noticeBox, texGlass, texGold, 1.2f);
                    GUI.Label(new Rect(noticeBox.x + 12f, noticeBox.y + 4f, noticeBox.width - 24f, 22f), manager.Notice, VillageFantasyHUD.NoticeStyle);
                }

                // 5. Debug section-jump tray (F1 in local mode)
                if (showDebugSections && !manager.externalClientMode && !manager.IsOnlineSession)
                {
                    float rx = vw - 224f;
                    float ry = 106f;
                    DrawGlassBox(new Rect(rx, ry, 210f, 216f), texGlass, texMuted, 1.2f);
                    GUI.Label(new Rect(rx + 10f, ry + 4f, 190f, 18f), "TRAMOS NIVEL 3 [F1]", VillageFantasyHUD.GoldLabelStyle);
                    if (GUI.Button(new Rect(rx + 8f, ry + 26f, 194f, 20f), "01 · Entrada a pie", btnStyle)) manager.JumpToSection(0);
                    if (GUI.Button(new Rect(rx + 8f, ry + 48f, 194f, 20f), "02 · Perímetro Sci-Fi 360°", btnStyle)) manager.JumpToSection(1);
                    if (GUI.Button(new Rect(rx + 8f, ry + 70f, 194f, 20f), "03 · Cámara escaleras", btnStyle)) manager.JumpToSection(2);
                    if (GUI.Button(new Rect(rx + 8f, ry + 92f, 194f, 20f), "04 · Cañón Orbital 360°", btnStyle)) manager.JumpToSection(3);
                    if (GUI.Button(new Rect(rx + 8f, ry + 114f, 194f, 20f), "05 · Trinchera Doble Frente", btnStyle)) manager.JumpToSection(4);
                    if (GUI.Button(new Rect(rx + 8f, ry + 136f, 194f, 20f), "06 · Reactor final", btnStyle)) manager.JumpToSection(5);
                    if (GUI.Button(new Rect(rx + 8f, ry + 158f, 194f, 20f), "07 · Puente a pie post-vuelo", btnStyle)) manager.JumpToSection(6);
                    if (GUI.Button(new Rect(rx + 8f, ry + 180f, 194f, 20f), "08 · Vuelo Final · Dragón", btnStyle)) manager.JumpToSection(7);
                }

                // 6. Heroic Victory / Defeat Modal
                if (manager.Mode == LevelMode.Victory)
                {
                    System.Action replayAct = !manager.externalClientMode ? (System.Action)(() => manager.RestartFromBeginning()) : null;
                    BattleLevelTransitionUI.DrawLevelTransition(
                        completedLevelNumber: 3,
                        title: "¡VICTORIA · FORTALEZA LIBERADA!",
                        subtitle: $"¡El Dragón Infernal ha sido derrotado!\nPuntuación final: <color=#FFE066><b>{manager.Score}</b></color>   ·   Vidas restantes: <color=#FFE066><b>{manager.TeamLives}</b></color>",
                        countdownSeconds: 0f,
                        totalCountdownSeconds: 0f,
                        isOnline: isOnline,
                        onContinueNow: replayAct,
                        onSecondaryBtn: () => BattleCampaignFlow.ReturnToMainMenu(),
                        primaryBtnLabel: "REJUGAR NIVEL 3",
                        secondaryBtnLabel: "MENÚ PRINCIPAL");
                }
                else if (manager.Mode == LevelMode.Defeat)
                {
                    Rect box = new Rect(vw * 0.5f - 240f, vh * 0.5f - 86f, 480f, 172f);
                    DrawGlassBox(box, texGlass, texGold, 2f);
                    GUI.Label(new Rect(box.x + 20f, box.y + 18f, 440f, 32f), "DERROTA · SIN VIDAS DEL EQUIPO", modalTitleStyle);
                    GUI.Label(new Rect(box.x + 20f, box.y + 60f, 440f, 24f),
                        $"Puntuación: {manager.Score}   ·   Pulsa [R] para reiniciar",
                        VillageFantasyHUD.NoticeStyle);
                    if (!manager.externalClientMode && GUI.Button(new Rect(box.x + 38f, box.y + 108f, 190f, 38f), "Rejugar Nivel 3", btnStyle))
                        manager.RestartFromBeginning();
                    if (GUI.Button(new Rect(box.x + 252f, box.y + 108f, 190f, 38f), "Menú Principal", btnStyle))
                        BattleCampaignFlow.ReturnToMainMenu();
                }
            }
            finally
            {
                GUI.matrix = prevMatrix;
            }

            // 7. Crisp small mouse aim reticle during active Level 3 combat
            if (manager.Mode != LevelMode.Victory && manager.Mode != LevelMode.Defeat && Event.current != null)
            {
                DrawMouseCrosshair(Event.current.mousePosition);
            }
        }

        void DrawMouseCrosshair(Vector2 pos)
        {
            if (!texWhite || !texTrack) return;
            var activeHero = (manager.heroes != null && manager.heroes.Length > 0)
                ? manager.heroes[Mathf.Clamp(manager.ActiveLocalHero, 0, manager.heroes.Length - 1)]
                : null;
            bool isValk = activeHero && activeHero.IsValkyrie;
            float spread = 4.5f;
            if (activeHero)
            {
                if (activeHero.AttackAge < 0.12f) spread += (1f - activeHero.AttackAge / 0.12f) * 3.5f;
                if (activeHero.IsAnimal && activeHero.ChargeProgress > 0.05f) spread += activeHero.ChargeProgress * 2.5f;
            }

            float armLen = 5.5f;
            float thick = 2f;
            Color tint = isValk ? new Color(1.0f, 0.84f, 0.28f, 0.96f) : new Color(0.26f, 0.96f, 1.0f, 0.96f);
            Color prevColor = GUI.color;

            // Subtle dark backing for readability against bright explosions or sky
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(pos.x - spread - armLen - 1f, pos.y - thick * 0.5f - 1f, armLen + 2f, thick + 2f), texWhite);
            GUI.DrawTexture(new Rect(pos.x + spread - 1f,          pos.y - thick * 0.5f - 1f, armLen + 2f, thick + 2f), texWhite);
            GUI.DrawTexture(new Rect(pos.x - thick * 0.5f - 1f,    pos.y - spread - armLen - 1f, thick + 2f, armLen + 2f), texWhite);
            GUI.DrawTexture(new Rect(pos.x - thick * 0.5f - 1f,    pos.y + spread - 1f,          thick + 2f, armLen + 2f), texWhite);
            GUI.DrawTexture(new Rect(pos.x - 2f, pos.y - 2f, 4f, 4f), texWhite);

            // Glowing colored reticle arms + crisp white center dot
            GUI.color = tint;
            GUI.DrawTexture(new Rect(pos.x - spread - armLen, pos.y - thick * 0.5f, armLen, thick), texWhite);
            GUI.DrawTexture(new Rect(pos.x + spread,          pos.y - thick * 0.5f, armLen, thick), texWhite);
            GUI.DrawTexture(new Rect(pos.x - thick * 0.5f,    pos.y - spread - armLen, thick, armLen), texWhite);
            GUI.DrawTexture(new Rect(pos.x - thick * 0.5f,    pos.y + spread,          thick, armLen), texWhite);

            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(pos.x - 1f, pos.y - 1f, 2f, 2f), texWhite);
            GUI.color = prevColor;
        }
    }
}
