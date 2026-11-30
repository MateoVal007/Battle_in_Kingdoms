using System.Linq;
using Kingdoms.Menu;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public sealed class ShootEmUpHUD : MonoBehaviour
    {
        public ShootEmUpManager manager;
        GUIStyle titleStyle, labelStyle, noticeStyle, smallStyle, bossTitleStyle, bossAlertStyle;
        Texture2D texBarBg, texBarFill, texBarEnraged, texBarBorder;

        static Texture2D SolidTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        void InitStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = Color.white;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            labelStyle.normal.textColor = Color.white;
            noticeStyle = new GUIStyle(GUI.skin.box) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            noticeStyle.normal.textColor = new Color(1f, 0.94f, 0.65f);
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            smallStyle.normal.textColor = new Color(0.9f, 0.93f, 0.98f);
            bossTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            bossTitleStyle.normal.textColor = new Color(1f, 0.92f, 0.58f);
            bossAlertStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bossAlertStyle.normal.textColor = new Color(1f, 0.36f, 0.22f);

            texBarBg = SolidTex(new Color(0.08f, 0.04f, 0.06f, 0.92f));
            texBarFill = SolidTex(new Color(0.88f, 0.16f, 0.18f, 1f));
            texBarEnraged = SolidTex(new Color(1.0f, 0.45f, 0.08f, 1f));
            texBarBorder = SolidTex(new Color(0.96f, 0.74f, 0.26f, 0.95f));
        }

        void OnGUI()
        {
            if (!manager) return;
            InitStyles();

            const float vw = 1280f;
            const float vh = 720f;
            var prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / vw, Screen.height / vh, 1f));

            try
            {
                var session = ShootEmUpSession.Instance;

                // Left panel: Animal Ágil & Valkiria (ONLY these two heroes in Level 3!)
                for (int i = 0; i < manager.heroes.Length; i++)
                {
                    var h = manager.heroes[i];
                    if (!h) continue;
                    float y = 12f + i * 76f;
                    GUI.Box(new Rect(12f, y, 316f, 70f), "");
                    string activeTag = manager.IsOnlineSession
                        ? (manager.ActiveLocalHero == i ? " [TÚ · ONLINE]" : " [COMPAÑERO]")
                        : (manager.ActiveLocalHero == i ? " [TÚ]" : " [EN ESPERA]");
                    string status = h.IsDown ? "CAÍDO"
                        : h.IsFlying ? $"VUELO {Mathf.RoundToInt(h.AimAngleDeg)}°"
                        : h.IsGliding ? "PLANEO ALADO"
                        : h.IsClimbing ? "ESCALERA"
                        : h.IsCrouching ? "AGACHADO"
                        : "A PIE";

                    GUI.Label(new Rect(20f, y + 6f, 300f, 22f), $"{h.DisplayName}{activeTag}  ·  {status}", titleStyle);

                    string line2;
                    string line3;
                    if (h.IsAnimal)
                    {
                        int pct = Mathf.RoundToInt(h.ChargeProgress * 100f);
                        line2 = $"HP: {h.health}/100  |  Doble salto · Arco ágil";
                        line3 = pct > 5 ? $"Cargando flecha: {pct}% (suelta G/Clic Der)" : "Espacio x2 doble salto · R / G flecha perforante";
                    }
                    else
                    {
                        line2 = $"HP: {h.health}/100  |  ARM: {h.armor}/{manager.config.maxValkyrieArmor}  |  3 flechas";
                        line3 = $"Vuelo alado (Espacio aire): {h.GlideEnergy:F1}s / {manager.config.valkyrieGlideDuration:F1}s";
                    }

                    GUI.Label(new Rect(20f, y + 27f, 300f, 20f), line2, labelStyle);
                    GUI.Label(new Rect(20f, y + 47f, 300f, 18f), line3, smallStyle);
                }

                // Compact online room badge only (legacy in-level room menu removed; press Esc for Pause Menu!)
                if (session && (session.Connected || session.onlineRequested))
                {
                    GUI.Box(new Rect(12f, 166f, 316f, 30f), "");
                    string onlineBadge = session.Connected
                        ? $"Online · Sala {session.room} ({session.PlayerCount}/2) · Esc: Pausa"
                        : $"Online · {session.status}";
                    GUI.Label(new Rect(20f, 171f, 300f, 20f), onlineBadge, smallStyle);
                }

                // Top-center: Mode, Team Lives, Stars, Cooperative Combined Ability
                GUI.Box(new Rect(vw * 0.5f - 220f, 28f, 440f, 64f), "");
                string modeLabel = manager.Mode switch
                {
                    LevelMode.Flight => manager.BossEncounterLocked ? "COMBATE DE JEFE · FORTALEZA SCI-FI" : "MODO VUELO 360° · Fortaleza Sci-Fi",
                    LevelMode.OnFoot => "MODO A PIE · Beat 'em up / Escaleras",
                    LevelMode.TransitionToFlight => "DESPEGUE · Activando vuelo 360°...",
                    LevelMode.TransitionToFoot => "ATERRIZAJE SEGURO...",
                    LevelMode.Victory => "¡NIVEL 3 COMPLETADO!",
                    LevelMode.Defeat => "DERROTA DEL EQUIPO",
                    _ => "NIVEL 3"
                };
                GUI.Label(new Rect(vw * 0.5f - 208f, 34f, 416f, 24f), modeLabel, titleStyle);
                string comboTxt = manager.ComboActive ? $"COMBINADA ({manager.ComboActiveLeft:F1}s)"
                    : manager.ComboCooldownLeft > 0f ? $"Combinada: {manager.ComboCooldownLeft:F0}s"
                    : "Combinada [C]: LISTA";
                GUI.Label(new Rect(vw * 0.5f - 208f, 59f, 416f, 24f),
                    $"Vidas: {manager.TeamLives}   |   Estrellas: {manager.Stars}   |   {comboTxt}",
                    labelStyle);

                if (session && session.Connected && session.PlayerCount < 2)
                {
                    GUI.Box(new Rect(vw * 0.5f - 280f, 98f, 560f, 34f),
                        $"ONLINE · Sala '{session.room}' (1/2) — Esperando al compañero ({(session.IsHost ? "Valkiria" : "Animal Ágil")})...",
                        noticeStyle);
                }

                // Dedicated Boss Battle Bar + Dramatic Entrance Alert!
                var activeBoss = manager.ActiveBoss && manager.ActiveBoss.Alive
                    ? manager.ActiveBoss
                    : manager.Enemies.FirstOrDefault(e => e && e.IsBoss && e.Alive && Mathf.Abs(e.transform.position.x - manager.ScrollX) < 16f);

                if (activeBoss)
                {
                    float bw = 600f;
                    float bx = vw * 0.5f - bw * 0.5f;
                    float by = 98f;
                    float ratio = Mathf.Clamp01((float)activeBoss.Health / Mathf.Max(1, activeBoss.maxHealth));
                    bool enraged = activeBoss.Health <= activeBoss.maxHealth / 2;

                    string bossTitle = activeBoss.kind == EnemyKind.DragonBoss
                        ? "JEFE FINAL · DRAGÓN CYBER-FORTALEZA"
                        : "REACTOR DE LA FORTALEZA";
                    if (enraged) bossTitle += " · FASE 2";

                    // Gold border + obsidian background (generous height so title & bar NEVER touch!)
                    GUI.DrawTexture(new Rect(bx - 2f, by - 2f, bw + 4f, 58f), texBarBorder);
                    GUI.DrawTexture(new Rect(bx, by, bw, 54f), texBarBg);
                    GUI.Label(new Rect(bx + 10f, by + 3f, bw - 20f, 24f), $"{bossTitle}   ({activeBoss.Health} / {activeBoss.maxHealth})", bossTitleStyle);

                    // Live health fill bar
                    Rect barTrack = new Rect(bx + 12f, by + 30f, bw - 24f, 16f);
                    GUI.DrawTexture(new Rect(barTrack.x - 1f, barTrack.y - 1f, barTrack.width + 2f, barTrack.height + 2f), texBarBorder);
                    GUI.DrawTexture(barTrack, texBarBg);
                    GUI.DrawTexture(new Rect(barTrack.x, barTrack.y, barTrack.width * ratio, barTrack.height), enraged ? texBarEnraged : texBarFill);

                    // Flashing Boss Entrance Alert Banner
                    if (manager.BossAlertLeft > 0f && Mathf.FloorToInt(Time.time * 5f) % 2 == 0)
                    {
                        string warn = activeBoss.kind == EnemyKind.DragonBoss
                            ? "⚠  ¡JEFE FINAL EN ARENA!  DRAGÓN CYBER-FORTALEZA  ⚠"
                            : "⚠  ¡ALERTA DE JEFE!  REACTOR DE LA FORTALEZA  ⚠";
                        GUI.Box(new Rect(vw * 0.5f - 310f, 162f, 620f, 38f), warn, bossAlertStyle);
                    }
                }
                else if (manager.Mode == LevelMode.OnFoot && manager.RemainingChamberEnemies > 0 && !string.IsNullOrEmpty(manager.ChamberGateHint))
                {
                    var curHero = manager.heroes[Mathf.Clamp(manager.ActiveLocalHero, 0, manager.heroes.Length - 1)];
                    if (curHero && curHero.transform.position.x >= 225f && curHero.transform.position.x <= 322f)
                    {
                        float gw = 660f;
                        GUI.Box(new Rect(vw * 0.5f - gw * 0.5f, 96f, gw, 30f), manager.ChamberGateHint, noticeStyle);
                    }
                }

                if (!string.IsNullOrEmpty(manager.Notice))
                    GUI.Box(new Rect(vw * 0.5f - 380f, vh - 78f, 760f, 30f), manager.Notice, noticeStyle);

                string controls = manager.Mode == LevelMode.Flight
                    ? "VUELO 360°: WASD mover · Ratón o J/L apuntar · Clic/F disparar · R flecha perforante · C combinada · Tab alternar"
                    : "A PIE: A/D mover · S/↓ agachar · W/S escalera · Espacio saltar/planear · Clic/F disparar · R especial · C combinada · Tab alternar";
                GUI.Box(new Rect(14f, vh - 40f, vw - 28f, 28f), controls);

                // Top-right quick review teleport buttons (Local only — hidden in Online co-op!)
                if (!manager.externalClientMode && !manager.IsOnlineSession)
                {
                    float rx = vw - 224f;
                    GUI.Box(new Rect(rx, 12f, 212f, 218f), "Tramos Nivel 3 (840 m)");
                    if (GUI.Button(new Rect(rx + 8f, 36f, 196f, 20f), "01 · Entrada a pie")) manager.JumpToSection(0);
                    if (GUI.Button(new Rect(rx + 8f, 58f, 196f, 20f), "02 · Perímetro Sci-Fi 360°")) manager.JumpToSection(1);
                    if (GUI.Button(new Rect(rx + 8f, 80f, 196f, 20f), "03 · Cámara escaleras")) manager.JumpToSection(2);
                    if (GUI.Button(new Rect(rx + 8f, 102f, 196f, 20f), "04 · Cañón Orbital 360°")) manager.JumpToSection(3);
                    if (GUI.Button(new Rect(rx + 8f, 124f, 196f, 20f), "05 · Trinchera Doble Frente")) manager.JumpToSection(4);
                    if (GUI.Button(new Rect(rx + 8f, 146f, 196f, 20f), "06 · Reactor final")) manager.JumpToSection(5);
                    if (GUI.Button(new Rect(rx + 8f, 168f, 196f, 20f), "07 · Puente a pie post-vuelo")) manager.JumpToSection(6);
                    if (GUI.Button(new Rect(rx + 8f, 190f, 196f, 20f), "08 · Vuelo Final · Dragón")) manager.JumpToSection(7);
                }

                if (manager.Mode == LevelMode.Victory || manager.Mode == LevelMode.Defeat)
                {
                    Rect box = new Rect(vw * 0.5f - 200f, vh * 0.5f - 70f, 400f, 140f);
                    GUI.Box(box, "");
                    GUI.Label(new Rect(box.x + 20f, box.y + 18f, 360f, 28f),
                        manager.Mode == LevelMode.Victory ? "¡VICTORIA · FORTALEZA LIBERADA!" : "DERROTA · SIN VIDAS DEL EQUIPO",
                        titleStyle);
                    GUI.Label(new Rect(box.x + 20f, box.y + 50f, 360f, 22f), $"Puntuación: {manager.Score}  ·  Estrellas: {manager.Stars}", labelStyle);
                    if (!manager.externalClientMode && GUI.Button(new Rect(box.x + 20f, box.y + 88f, 172f, 34f), "Rejugar Nivel 3"))
                        manager.RestartFromBeginning();
                    if (GUI.Button(new Rect(box.x + 208f, box.y + 88f, 172f, 34f), "Menú Principal"))
                        BattleCampaignFlow.ReturnToMainMenu();
                }
            }
            finally
            {
                GUI.matrix = prevMatrix;
            }
        }
    }
}
