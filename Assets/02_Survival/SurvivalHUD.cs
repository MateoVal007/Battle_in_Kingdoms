using Kingdoms.Menu;
using UnityEngine;

namespace Kingdoms.Survival
{
    public sealed class SurvivalHUD : MonoBehaviour
    {
        public SurvivalArena arena;
        readonly float[] bossLagHp = { -1f, -1f };
        float lastBossLagTime;

        void OnGUI()
        {
            if (!arena || arena.heroes == null || arena.heroes.Length != 2) return;
            arena.input?.GuiEvent(Event.current);
            if (BattlePauseMenu.IsPaused || SurvivalIntroDialogue.IsActive) return;

            BattleUIStyles.LockSkinLabels();
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));

            var warrior = arena.heroes[0];
            var mage = arena.heroes[1];
            VillageFantasyHUD.TickExternalLag(warrior ? warrior.health : 0, mage ? mage.health : 0);

            var session = SurvivalSession.Instance;
            bool isOnline = arena.OnlineModeLocked || (session && (session.Connected || session.onlineRequested));
            bool showWarrior = !isOnline || arena.activeHero == 0;
            bool showMage = !isOnline || arena.activeHero == 1;

            // 1. Forged Dark-Fantasy Hero Plates (In Online Co-op each player sees ONLY their own hero UI!)
            if (warrior && showWarrior)
            {
                VillageFantasyHUD.DrawCustomHeroPlate(
                    new Rect(14f, 14f, 344f, 114f), "GUERRERO", isMage: false,
                    warrior.health, warrior.armor, warrior.equipped,
                    0, 0f, false, warrior.stars, warrior.lives,
                    warrior.Down, Mathf.Max(0f, warrior.immuneUntil - Time.time),
                    arena.activeHero == 0, lagSlot: 0, crestOnRight: false);
            }

            if (mage && showMage)
            {
                float selCharge = mage.selectedSpell == 0 ? mage.fire : mage.selectedSpell == 1 ? mage.ice : mage.protection;
                VillageFantasyHUD.DrawCustomHeroPlate(
                    new Rect(922f, 14f, 344f, 114f), "MAGO", isMage: true,
                    mage.health, 0, false,
                    mage.selectedSpell, selCharge, mage.protectedByMagic, mage.stars, mage.lives,
                    mage.Down, Mathf.Max(0f, mage.immuneUntil - Time.time),
                    arena.activeHero == 1, lagSlot: 1, crestOnRight: true);

                // 2. Live GPU-Shader Circular Elemental Orbs right below Mago plate!
                VillageMageHUD.DrawOrbs(mage.selectedSpell, mage.fire, mage.ice, mage.protection, mage.protectedByMagic);
            }

            // 3. Forged Top-Center Wave & Countdown Timer Crest (cleanly below Esc Pause pill!)
            string phaseTitle = arena.phase switch
            {
                ArenaPhase.Preparation => "PREPARACIÓN",
                ArenaPhase.Rest => $"DESCANSO · HORDA {Mathf.Min(5, arena.wave + 1)} / 5",
                ArenaPhase.Wave => $"HORDA {arena.wave} / 5",
                ArenaPhase.Victory => "¡VICTORIA!",
                _ => "DERROTA DEL EQUIPO"
            };

            string subLine;
            float barFrac;
            bool urgent = false;
            if (arena.phase == ArenaPhase.Preparation || arena.phase == ArenaPhase.Rest)
            {
                int sec = Mathf.CeilToInt(Mathf.Max(0f, arena.countdown));
                subLine = $"{sec} s  ·  Curas +{arena.HealthRestore} HP";
                barFrac = arena.countdown / Mathf.Max(1f, arena.restSeconds);
                urgent = arena.countdown <= 5f;
            }
            else if (arena.phase == ArenaPhase.Wave)
            {
                int totalWave = (arena.wave >= 1 && arena.wave <= arena.waveSizes.Length) ? arena.waveSizes[arena.wave - 1] : 10;
                int rem = arena.Remaining;
                subLine = $"{arena.LivingEnemies} activos  ·  {arena.pending} por aparecer";
                barFrac = Mathf.Clamp01(rem / (float)Mathf.Max(1, totalWave));
                urgent = true;
            }
            else if (arena.phase == ArenaPhase.Defeat)
            {
                subLine = $"Reiniciando en {Mathf.CeilToInt(Mathf.Max(0f, arena.countdown))} s...";
                barFrac = arena.countdown / SurvivalArena.DefeatRestartSeconds;
                urgent = true;
            }
            else
            {
                subLine = $"Pasando al Nivel 3 en {Mathf.CeilToInt(Mathf.Max(0.1f, arena.countdown))} s...";
                barFrac = 1f - Mathf.Clamp01(arena.countdown / SurvivalArena.VictoryAdvanceSeconds);
            }

            VillageFantasyHUD.DrawForgedTimerCrest(new Rect(448f, 32f, 384f, 76f), phaseTitle, subLine, barFrac, urgent);

            // 4. Online Room Status / Waiting-for-Partner Banner
            if (session && (session.Connected || session.onlineRequested || arena.OnlineModeLocked))
            {
                string code = !string.IsNullOrWhiteSpace(session.room) ? session.room : BattleMatchConfig.RoomCode;
                string roomLabel = BattleMatchConfig.IsPublicRoom ? "Sala Pública" : $"Sala {code}";
                if (session.Connected && session.PlayerCount < 2)
                {
                    GUI.Box(new Rect(340f, 114f, 600f, 44f), "", VillageFantasyHUD.PlateStyle);
                    string waitMsg = BattleMatchConfig.IsPublicRoom
                        ? "ESPERANDO COMPAÑERO (1/2) · SALA PÚBLICA"
                        : $"ESPERANDO COMPAÑERO (1/2) · CÓDIGO: {code} · Comparte el código para reconectar";
                    GUI.Label(new Rect(350f, 118f, 580f, 36f), waitMsg, VillageFantasyHUD.NoticeStyle);
                }
                else
                {
                    string onlineText = session.Connected
                        ? $"Online · {roomLabel} · {session.PlayerCount}/2 · Esc: Pausa"
                        : $"Online · {roomLabel} · {session.status}";
                    GUI.Box(new Rect(448f, 112f, 384f, 24f), "", VillageFantasyHUD.SubPlateStyle);
                    GUI.Label(new Rect(456f, 115f, 368f, 18f), onlineText, VillageFantasyHUD.SmallMutedStyle);
                }
            }

            // 5. Forged Dark-Fantasy Boss Health Bars placed cleanly at BOTTOM-CENTER (side-by-side when 2 Giants!)
            //    so they NEVER obstruct the arena combat view!
            var bosses = arena.enemies.FindAll(e => e && e.Giant && e.health > 0);
            if (bosses.Count > 0)
            {
                float dt = Time.time > lastBossLagTime + 0.0001f ? Mathf.Min(0.05f, Time.time - lastBossLagTime) : 0f;
                if (dt > 0f) lastBossLagTime = Time.time;

                float bottomY = 664f;
                int shownCount = Mathf.Min(bosses.Count, 2);
                for (int i = 0; i < shownCount; i++)
                {
                    var boss = bosses[i];
                    if (bossLagHp[i] < 0f || boss.health > bossLagHp[i]) bossLagHp[i] = boss.health;
                    else if (dt > 0f)
                        bossLagHp[i] = Mathf.MoveTowards(bossLagHp[i], boss.health, boss.maxHealth * 0.25f * dt);

                    string title = shownCount > 1
                        ? (i == 0 ? "JEFE I · GIGANTE DE LA MAZA" : "JEFE II · GIGANTE DE REFUERZO")
                        : "JEFE · GIGANTE DE LA MAZA";

                    Rect barRect = shownCount > 1
                        ? new Rect(i == 0 ? 298f : 648f, bottomY, 334f, 44f)
                        : new Rect(420f, bottomY, 440f, 46f);

                    VillageFantasyHUD.DrawForgedBossBar(barRect, title, boss.health, boss.maxHealth, bossLagHp[i]);
                }
                for (int i = bosses.Count; i < 2; i++) bossLagHp[i] = -1f;
            }
            else
            {
                bossLagHp[0] = -1f;
                bossLagHp[1] = -1f;
            }

            // 6. Compact pulsing [T] Revive badge right beside the player's HUD plate!
            if (arena.phase != ArenaPhase.Defeat && arena.phase != ArenaPhase.Victory && !arena.TeamWiped)
            {
                if (isOnline)
                {
                    var mine = arena.Selected;
                    if (mine && mine.Down && mine.lives > 0)
                        BattleRevivePromptUI.Draw("T", mine.lives, onRightSide: mine.IsMage);
                }
                else
                {
                    if (warrior && warrior.Down && warrior.lives > 0)
                        BattleRevivePromptUI.Draw("T", warrior.lives, onRightSide: false);
                    else if (mage && mage.Down && mage.lives > 0)
                        BattleRevivePromptUI.Draw("T", mage.lives, onRightSide: true);
                }
            }

            // 7. Heroic Victory & Level 2 -> Level 3 Transition Banner
            if (arena.phase == ArenaPhase.Victory)
            {
                System.Action continueNow = !isOnline
                    ? (System.Action)(() =>
                    {
                        BattleCampaignFlow.AdvanceToLevel(BattleLevelId.Level3_ShootEmUp, false, true, BattleMatchConfig.RoomCode);
                    })
                    : null;
                BattleLevelTransitionUI.DrawLevelTransition(
                    completedLevelNumber: 2,
                    title: "¡NIVEL 2 COMPLETADO!",
                    subtitle: "¡Jefe Gigante derrotado y Plaza liberada!\n¡Kethra y Valkiria despegan hacia la Fortaleza Aérea Sci-Fi!",
                    countdownSeconds: arena.countdown,
                    totalCountdownSeconds: SurvivalArena.VictoryAdvanceSeconds,
                    isOnline: isOnline,
                    onContinueNow: continueNow,
                    primaryBtnLabel: "IR AL NIVEL 3 AHORA →");
            }

            GUI.matrix = previous;
        }
    }
}
