using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.Menu
{
    // Coordinates clean campaign scene transitions (Level 1 -> Level 2 -> Level 3 -> Menu)
    // across BOTH local singleplayer and 2-player Photon Fusion online co-op sessions.
    public sealed class BattleCampaignFlow : MonoBehaviour
    {
        public static bool IsTransitioning { get; private set; }

        public static void AdvanceToLevel(BattleLevelId nextLevel, bool isOnline, bool isHost, string roomCode, int hostHeroSlot = -1)
        {
            if (IsTransitioning) return;
            IsTransitioning = true;

            BattleMatchConfig.SelectedLevel = nextLevel;
            BattleMatchConfig.IsOnline = isOnline;
            BattleMatchConfig.IsHost = isHost;
            if (isOnline)
            {
                BattleMatchConfig.LaunchedFromMenu = true;
                if (!string.IsNullOrWhiteSpace(roomCode))
                    BattleMatchConfig.RoomCode = roomCode.Trim();
                else if (string.IsNullOrWhiteSpace(BattleMatchConfig.RoomCode))
                    BattleMatchConfig.RoomCode = "BK-1001";
            }
            if (hostHeroSlot >= 0)
                BattleMatchConfig.HostHeroSlot = Mathf.Clamp(hostHeroSlot, 0, 1);

            string targetScene = BattleMatchConfig.SceneName(nextLevel, isOnline);
            BattleLoadingOverlay.ShowTransition(
                $"CARGANDO {BattleMatchConfig.LevelShort(nextLevel).ToUpperInvariant()}...",
                isOnline
                    ? (BattleMatchConfig.IsPublicRoom ? "Sincronizando sala pública..." : $"Sincronizando sala privada {BattleMatchConfig.RoomCode}...")
                    : "Preparando escenario y héroes...",
                1.2f);
            RunAsyncTransition(targetScene);
        }

        public static void ReturnToMainMenu()
        {
            if (IsTransitioning) return;
            IsTransitioning = true;
            BattleMatchConfig.LaunchedFromMenu = false;
            BattleMatchConfig.IsOnline = false;
            BattleLoadingOverlay.ShowTransition("VOLVIENDO AL MENÚ PRINCIPAL", "Cerrando sesión...", 0.7f);
            RunAsyncTransition("MenuPrincipal");
        }

        static void RunAsyncTransition(string sceneName)
        {
            var go = new GameObject("BattleCampaignFlow");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<BattleCampaignFlow>();
            _ = runner.ExecuteTransition(sceneName);
        }

        async Task ExecuteTransition(string sceneName)
        {
            try
            {
                // Cleanly shut down every active Photon Fusion NetworkRunner so the next level can start fresh.
                var runners = FindObjectsByType<NetworkRunner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var r in runners)
                {
                    if (!r) continue;
                    try
                    {
                        if (r.IsRunning)
                            await r.Shutdown();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[BattleCampaignFlow] Shutdown warning: {e.Message}");
                    }
                    if (r) Destroy(r.gameObject);
                }

                // Destroy persistent per-level online session managers so the destination scene initializes cleanly.
                DestroyAllByTypeName("VillageOnline");
                DestroyAllByTypeName("Kingdoms.Survival.SurvivalSession");
                DestroyAllByTypeName("Kingdoms.ShootEmUp.ShootEmUpSession");

                await Task.Delay(120);
                Time.timeScale = 1f;
                SceneManager.LoadScene(sceneName);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                IsTransitioning = false;
                if (this && gameObject) Destroy(gameObject);
            }
        }

        static void DestroyAllByTypeName(string fullTypeName)
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!mb) continue;
                if (mb.GetType().FullName == fullTypeName || mb.GetType().Name == fullTypeName)
                    Destroy(mb.gameObject);
            }
        }
    }
}
