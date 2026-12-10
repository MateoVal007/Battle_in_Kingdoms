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

        void DrawTechPlate(Rect r, Texture2D bg, Texture2D accent, float bw = 2f)
        {
            // Sculpted forged-tech frame matching Levels 1 & 2 proportions with neon sci-fi corner LEDs!
            GUI.DrawTexture(new Rect(r.x - bw, r.y - bw, r.width + bw * 2f, r.height + bw * 2f), accent);
            GUI.DrawTexture(r, bg);
            GUI.DrawTexture(new Rect(r.x + 10f, r.y + 3f, r.width - 20f, 1.5f), texCyan);
            float rv = 4f;
            GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, rv, rv), texCyan);
            GUI.DrawTexture(new Rect(r.xMax - 4f - rv, r.y + 4f, rv, rv), texCyan);
            GUI.DrawTexture(new Rect(r.x + 4f, r.yMax - 4f - rv, rv, rv), texGold);
            GUI.DrawTexture(new Rect(r.xMax - 4f - rv, r.yMax - 4f - rv, rv, rv), texGold);
        }

        void DrawHeroCard(Rect rect, ShootEmUpHero h, int idx, float dt, bool portraitOnRight)
        {
            bool isLocal = manager.ActiveLocalHero == idx;
            Texture2D accent = isLocal ? (h.IsAnimal ? texCyan : texGold) : texMuted;
            DrawTechPlate(rect, isLocal ? texGlass : texGlassDim, accent, isLocal ? 2f : 1.2f);

            // Smooth trailing HP
            if (h.health > heroLagHp[idx]) heroLagHp[idx] = h.health;
            else heroLagHp[idx] = Mathf.MoveTowards(heroLagHp[idx], h.health, 46f * dt);

            // Framed Character Portrait (same 68x68 proportion as Levels 1 & 2 with tech rim!)
            float avSize = 68f;
            Rect avRect = portraitOnRight
                ? new Rect(rect.xMax - avSize - 10f, rect.y + 12f, avSize, avSize)
                : new Rect(rect.x + 10f, rect.y + 12f, avSize, avSize);
            DrawGlassBox(avRect, texTrack, accent, 1.8f);
            Texture2D sheet = h.IsAnimal ? portraitAnimal : portraitValkyrie;
            if (sheet)
            {
                int frames = Mathf.Max(1, Mathf.RoundToInt((float)sheet.width / Mathf.Max(1, sheet.height)));
                GUI.DrawTextureWithTexCoords(avRect, sheet, new Rect(0f, 0f, 1f / frames, 1f), true);
            }

            float cx = portraitOnRight ? rect.x + 14f : avRect.xMax + 10f;
            float cw = rect.width - avSize - 34f;

            string stateTag = h.IsDown ? "CAÍDO"
                : h.IsFlying ? $"VUELO {Mathf.RoundToInt(h.AimAngleDeg)}°"
                : h.IsGliding ? "PLANEO"
                : h.IsClimbing ? "ESCALERA"
                : h.IsCrouching ? "AGACHADO"
                : "A PIE";

            GUI.Label(new Rect(cx, rect.y + 8f, cw * 0.62f, 20f), h.DisplayName.ToUpperInvariant(), nameStyle);
            GUI.Label(new Rect(cx + cw * 0.44f, rect.y + 9f, cw * 0.56f, 18f), stateTag, badgeStyle);

            // Sculpted HP Bar (matching Levels 1 & 2 height & feel)
            float maxHp = Mathf.Max(1f, manager.config.maxHealth);
            Rect hpRect = new Rect(cx, rect.y + 32f, cw, 20f);
            DrawSegmentedBar(hpRect, h.health / maxHp, texHp, heroLagHp[idx] / maxHp, 5);
            string hpTxt = h.IsDown
                ? (h.lives > 0 ? "CAÍDO · PULSA T" : "DERRIBADO")
                : $"{h.health} / {manager.config.maxHealth}";
            GUI.Label(new Rect(hpRect.x + 8f, hpRect.y + 1f, hpRect.width - 16f, 18f), hpTxt, hpValStyle);

            // Dual tech sub-bars: Energy Shield + Charge/Wings
            float halfW = (cw - 8f) * 0.5f;
            float armFrac = h.armor / Mathf.Max(1f, (float)manager.config.maxValkyrieArmor);
            DrawSegmentedBar(new Rect(cx, rect.y + 57f, halfW, 11f), armFrac, texArmor, -1f, 4);
            GUI.Label(new Rect(cx, rect.y + 69f, halfW, 14f), $"ESC {h.armor}/{manager.config.maxValkyrieArmor}", subStyle);

            if (h.IsAnimal)
            {
                DrawSegmentedBar(new Rect(cx + halfW + 8f, rect.y + 57f, halfW, 11f), h.ChargeProgress, texCharge, -1f, 4);
                string chTxt = h.ChargeProgress > 0.05f ? $"CARGA {Mathf.RoundToInt(h.ChargeProgress * 100f)}%" : "PERF. [R/G]";
                GUI.Label(new Rect(cx + halfW + 8f, rect.y + 69f, halfW, 14f), chTxt, subStyle);
            }
            else
            {
                float glideFrac = h.GlideEnergy / Mathf.Max(0.1f, manager.config.valkyrieGlideDuration);
                DrawSegmentedBar(new Rect(cx + halfW + 8f, rect.y + 57f, halfW, 11f), glideFrac, texGlide, -1f, 4);
                GUI.Label(new Rect(cx + halfW + 8f, rect.y + 69f, halfW, 14f), $"ALAS {h.GlideEnergy:F1}s", subStyle);
            }

            // Bottom personal stats row: Per-Player Lives (♥ xN) + Gold Stars (★) — matching Levels 1 & 2!
            int myLives = Mathf.Max(0, h.lives);
            string hearts = myLives > 0 ? new string('♥', Mathf.Min(myLives, 5)) : "✕";
            GUI.Label(new Rect(cx, rect.y + 86f, 84f, 22f), hearts, heartStyle);
            GUI.Label(new Rect(cx + 84f, rect.y + 88f, 66f, 18f), $"x{myLives}", livesStyle);
            GUI.Label(new Rect(cx + cw - 86f, rect.y + 87f, 86f, 20f), $"★ {manager.Stars}", starStyle);
        }

        void DrawCenterCommandBar(Rect r)
        {
            bool intense = manager.ComboActive || manager.BossEncounterLocked;
            DrawTechPlate(r, texGlass, intense ? texCyan : texGold, 1.8f);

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
            GUI.Label(new Rect(r.x + 10f, r.y + 6f, r.width - 20f, 16f), modeTitle, modeStyle);

            // Centered glowing [C] Combined Special Bar (no shared team lives here!)
            string comboTxt = manager.ComboActive ? $"★ ESPECIAL ACTIVA · {manager.ComboActiveLeft:F1}s"
                : manager.ComboCooldownLeft > 0f ? $"[C] RECARGANDO · {manager.ComboCooldownLeft:F0}s"
                : "[C] HABILIDAD COMBINADA LISTA";
            BattleUIStyles.SetTextColor(comboStyle, manager.ComboActive ? new Color(0.32f, 0.98f, 1.0f)
                : manager.ComboCooldownLeft > 0f ? new Color(0.70f, 0.74f, 0.82f)
                : new Color(1.0f, 0.88f, 0.32f));
            var prevAlign = comboStyle.alignment;
            comboStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(r.x + 12f, r.y + 22f, r.width - 24f, 18f), comboTxt, comboStyle);
            comboStyle.alignment = prevAlign;

            float comboFrac = manager.ComboActive
                ? Mathf.Clamp01(manager.ComboActiveLeft / Mathf.Max(0.1f, manager.config.comboDuration))
                : (manager.ComboCooldownLeft > 0f ? 1f - Mathf.Clamp01(manager.ComboCooldownLeft / Mathf.Max(0.1f, manager.config.comboCooldown)) : 1f);
            DrawSegmentedBar(new Rect(r.x + 18f, r.y + 42f, r.width - 36f, 11f), comboFrac, manager.ComboActive ? texComboActive : texGold, -1f, 8);

            // Slim level progress bar along bottom rim
            float progFrac = Mathf.Clamp01(manager.ScrollX / 840f);
            DrawSegmentedBar(new Rect(r.x + 18f, r.y + 57f, r.width - 36f, 5f), progFrac, texProgFill, -1f, 10);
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

                // 1. Sculpted Tech-Fantasy Hero Plates (344x114 matching Levels 1 & 2) — Online shows ONLY local player's hero!
                if (showAnimal && manager.heroes.Length > 0 && manager.heroes[0])
                    DrawHeroCard(new Rect(14f, 14f, 344f, 114f), manager.heroes[0], 0, dt, portraitOnRight: false);
                if (showValkyrie && manager.heroes.Length > 1 && manager.heroes[1])
                    DrawHeroCard(new Rect(vw - 358f, 14f, 344f, 114f), manager.heroes[1], 1, dt, portraitOnRight: true);

                // 2. Centered Tech-Forged Mode & [C] Combined Ability Crest (below discrete Esc pause button)
                DrawCenterCommandBar(new Rect(458f, 30f, 364f, 68f));

                // 3. Compact Online Room Pill
                if (session && (session.Connected || session.onlineRequested || manager.OnlineModeLocked))
                {
                    string code = !string.IsNullOrWhiteSpace(session.room) ? session.room : BattleMatchConfig.RoomCode;
                    string roomTag = BattleMatchConfig.IsPublicRoom ? "Sala Pública" : $"Sala {code}";
                    string onlineBadge = session.Connected
                        ? $"ONLINE · {roomTag} ({session.PlayerCount}/2)"
                        : $"ONLINE · {roomTag} · {session.status}";
                    DrawGlassBox(new Rect(458f, 102f, 364f, 22f), texGlassDim, texMuted, 1f);
                    GUI.Label(new Rect(466f, 104f, 348f, 18f), onlineBadge, modeStyle);
                }

                float bossY = 128f;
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

                // 4b. Compact pulsing [T] Revive badge right beside the hero's HUD plate (per-player lives!)
                if (manager.Mode != LevelMode.Victory && manager.Mode != LevelMode.Defeat && manager.heroes != null)
                {
                    if (isOnline)
                    {
                        var mine = manager.heroes[Mathf.Clamp(manager.ActiveLocalHero, 0, manager.heroes.Length - 1)];
                        if (mine && mine.IsDown && mine.lives > 0)
                            BattleRevivePromptUI.Draw("T", mine.lives, onRightSide: mine.IsValkyrie);
                    }
                    else
                    {
                        for (int hi = 0; hi < manager.heroes.Length; hi++)
                        {
                            var hh = manager.heroes[hi];
                            if (hh && hh.IsDown && hh.lives > 0)
                            {
                                BattleRevivePromptUI.Draw("T", hh.lives, onRightSide: hh.IsValkyrie);
                                break;
                            }
                        }
                    }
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
