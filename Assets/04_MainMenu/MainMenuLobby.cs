using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.Menu
{
    public sealed class PublicRoomSummary
    {
        public string Code;
        public BattleLevelId Level;
        public int HostHeroSlot;
        public int PlayerCount;
        public int MaxPlayers;
        public bool IsOpen;
    }

    // Real Photon Fusion Lobby & Room Matchmaker for the Main Menu:
    // supports Create Public/Private Room, Join by Code, Public Session Browser, Role Split, and synchronized launch!
    public sealed class MainMenuLobby : MonoBehaviour, INetworkRunnerCallbacks
    {
        public const string LobbyAppVersion = "kingdoms-menu-lobby-v1";
        public static MainMenuLobby Instance { get; private set; }

        public NetworkRunner runner;
        public bool InRoom => runner && runner.IsRunning && (runner.GameMode == GameMode.Host || runner.GameMode == GameMode.Client);
        public bool IsHost => InRoom && runner.IsServer;
        public bool InBrowserLobby { get; private set; }
        public bool Busy { get; private set; }
        public int PlayerCount => InRoom ? runner.ActivePlayers.Count() : 0;
        public string Status { get; private set; } = "Listo · Selecciona un modo para empezar";

        public readonly List<PublicRoomSummary> PublicRooms = new List<PublicRoomSummary>();

        bool launching;
        float nextPollProps;

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.runInBackground = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!InRoom || launching || Time.time < nextPollProps) return;
            nextPollProps = Time.time + 0.10f;

            // Synchronize room properties (chosen level, character split, and match start trigger!)
            var info = runner.SessionInfo;
            if (!info.IsValid || info.Properties == null) return;

            if (!IsHost)
            {
                if (info.Properties.TryGetValue("lvl", out var lvlProp))
                    BattleMatchConfig.SelectedLevel = (BattleLevelId)Mathf.Clamp((int)lvlProp, 0, 2);
                if (info.Properties.TryGetValue("hslot", out var slotProp))
                    BattleMatchConfig.HostHeroSlot = Mathf.Clamp((int)slotProp, 0, 1);

                if (info.Properties.TryGetValue("go", out var goProp) && (int)goProp == 1)
                {
                    _ = TransitionToGameScene(isOnline: true);
                }
            }
        }

        Fusion.Photon.Realtime.FusionAppSettings BuildSettings(string appVersion = null)
        {
            var settings = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.GetCopy();
            settings.AppVersion = string.IsNullOrEmpty(appVersion) ? LobbyAppVersion : appVersion;
            settings.FixedRegion = "us";
            return settings;
        }

        async Task ShutdownRunner()
        {
            InBrowserLobby = false;
            if (runner)
            {
                var r = runner;
                runner = null;
                try { await r.Shutdown(); } catch { }
                if (r && r.gameObject) Destroy(r.gameObject);
            }
        }

        NetworkRunner CreateFreshRunner(string label)
        {
            var go = new GameObject(label);
            var r = go.AddComponent<NetworkRunner>();
            r.ProvideInput = false;
            r.AddCallbacks(this);
            return r;
        }

        // ---------------- PUBLIC ROOM BROWSER ----------------
        public async void OpenPublicBrowser()
        {
            if (Busy) return;
            Busy = true;
            Status = "Buscando salas públicas activas...";
            PublicRooms.Clear();
            try
            {
                await ShutdownRunner();
                runner = CreateFreshRunner("Fusion · Explorador Salas Públicas");
                var res = await runner.JoinSessionLobby(SessionLobby.ClientServer, customAppSettings: BuildSettings());
                if (res.Ok)
                {
                    InBrowserLobby = true;
                    Status = "Conectado al listado de salas públicas (región US)";
                }
                else
                {
                    Status = "No se pudo consultar salas públicas: " + res.ShutdownReason;
                    await ShutdownRunner();
                }
            }
            catch (Exception e)
            {
                Status = "Error consultando salas: " + e.Message;
                await ShutdownRunner();
            }
            Busy = false;
        }

        // ---------------- CREATE ROOM (PUBLIC OR PRIVATE WITH CODE) ----------------
        public async void CreateRoom(string code, BattleLevelId level, bool isPublic, int hostHeroSlot)
        {
            if (Busy) return;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length < 3)
            {
                Status = "El código de sala debe tener al menos 3 caracteres";
                return;
            }

            Busy = true;
            Status = isPublic ? "Creando sala pública..." : $"Creando sala privada {code}...";
            try
            {
                await ShutdownRunner();
                runner = CreateFreshRunner("Fusion · Sala Host");

                var props = new Dictionary<string, SessionProperty>
                {
                    ["lvl"] = (int)level,
                    ["hslot"] = Mathf.Clamp(hostHeroSlot, 0, 1),
                    ["pub"] = isPublic ? 1 : 0,
                    ["go"] = 0
                };

                var res = await runner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Host,
                    SessionName = code,
                    PlayerCount = 2,
                    IsVisible = isPublic,
                    IsOpen = true,
                    SessionProperties = props,
                    CustomPhotonAppSettings = BuildSettings()
                });

                if (res.Ok)
                {
                    BattleMatchConfig.LaunchedFromMenu = true;
                    BattleMatchConfig.IsOnline = true;
                    BattleMatchConfig.IsHost = true;
                    BattleMatchConfig.IsPublicRoom = isPublic;
                    BattleMatchConfig.RoomCode = code;
                    BattleMatchConfig.SelectedLevel = level;
                    BattleMatchConfig.HostHeroSlot = Mathf.Clamp(hostHeroSlot, 0, 1);
                    Status = isPublic
                        ? "Sala pública creada · Esperando compañero (1/2)"
                        : $"Sala privada {code} creada · Esperando compañero (1/2)";
                }
                else
                {
                    Status = "No se pudo crear la sala: " + res.ShutdownReason;
                    await ShutdownRunner();
                }
            }
            catch (Exception e)
            {
                Status = "Error creando sala: " + e.Message;
                await ShutdownRunner();
            }
            Busy = false;
        }

        // ---------------- JOIN ROOM BY CODE OR FROM PUBLIC LIST ----------------
        public async void JoinRoom(string code, bool isPublicEntry = false)
        {
            if (Busy) return;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length < 3)
            {
                Status = "Ingresa un código de sala válido (mín. 3 caracteres)";
                return;
            }

            Busy = true;
            Status = isPublicEntry ? "Uniéndose a la sala pública..." : $"Uniéndose a la sala {code}...";
            try
            {
                await ShutdownRunner();
                runner = CreateFreshRunner("Fusion · Sala Cliente");

                var res = await runner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Client,
                    SessionName = code,
                    PlayerCount = 2,
                    EnableClientSessionCreation = false,
                    CustomPhotonAppSettings = BuildSettings()
                });

                if (res.Ok)
                {
                    BattleMatchConfig.LaunchedFromMenu = true;
                    BattleMatchConfig.IsOnline = true;
                    BattleMatchConfig.IsHost = false;
                    BattleMatchConfig.IsPublicRoom = isPublicEntry;
                    BattleMatchConfig.RoomCode = code;

                    var info = runner.SessionInfo;
                    if (info.IsValid && info.Properties != null)
                    {
                        if (info.Properties.TryGetValue("lvl", out var lvlProp))
                            BattleMatchConfig.SelectedLevel = (BattleLevelId)Mathf.Clamp((int)lvlProp, 0, 2);
                        if (info.Properties.TryGetValue("hslot", out var slotProp))
                            BattleMatchConfig.HostHeroSlot = Mathf.Clamp((int)slotProp, 0, 1);
                        if (info.Properties.TryGetValue("pub", out var pubProp))
                            BattleMatchConfig.IsPublicRoom = (int)pubProp == 1;
                    }
                    Status = BattleMatchConfig.IsPublicRoom
                        ? "Conectado a sala pública · Esperando que el anfitrión inicie"
                        : $"Conectado a {code} · Esperando que el anfitrión inicie";
                }
                else
                {
                    await ShutdownRunner();
                    // If the room is already running live in Level 3, 2, or 1 (e.g., partner waiting to rejoin), jump straight into it!
                    if (resultAllowsLiveRejoin(res.ShutdownReason))
                    {
                        bool rejoined = await TryRejoinActiveLevel(code);
                        if (rejoined) { Busy = false; return; }
                    }
                    Status = "No se encontró la sala '" + code + "' (" + res.ShutdownReason + ")";
                }
            }
            catch (Exception e)
            {
                Status = "Error al unirse: " + e.Message;
                await ShutdownRunner();
            }
            Busy = false;
        }

        static bool resultAllowsLiveRejoin(ShutdownReason reason)
            => reason == ShutdownReason.GameNotFound || reason == ShutdownReason.GameClosed;

        async Task<bool> TryRejoinActiveLevel(string code)
        {
            (BattleLevelId lvl, string appVer, string label)[] liveLevels =
            {
                (BattleLevelId.Level3_ShootEmUp, "kingdoms-nivel3-v1",          "Nivel 3"),
                (BattleLevelId.Level2_Survival,  "kingdoms-survival-v8-bomber", "Nivel 2"),
                (BattleLevelId.Level1_Village,   "pueblo-v15-bomber",           "Nivel 1"),
            };

            foreach (var entry in liveLevels)
            {
                Status = $"Buscando partida activa '{code}' en {entry.label}...";
                var probe = CreateFreshRunner("Fusion · Rejoin " + entry.label);
                var res = await probe.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Client,
                    SessionName = code,
                    PlayerCount = 2,
                    EnableClientSessionCreation = false,
                    CustomPhotonAppSettings = BuildSettings(entry.appVer)
                });
                bool found = res.Ok;
                try { await probe.Shutdown(); } catch { }
                if (probe && probe.gameObject) Destroy(probe.gameObject);

                if (found)
                {
                    BattleMatchConfig.LaunchedFromMenu = true;
                    BattleMatchConfig.IsOnline = true;
                    BattleMatchConfig.IsHost = false;
                    BattleMatchConfig.RoomCode = code;
                    BattleMatchConfig.SelectedLevel = entry.lvl;
                    Status = $"¡Sala '{code}' encontrada en {entry.label}! Reconectando...";
                    // Allow Photon Cloud relay 550ms to release the probe peer slot before loading into the level!
                    await Task.Delay(550);
                    await TransitionToGameScene(isOnline: true);
                    return true;
                }
            }
            return false;
        }

        // Host updates character split or level inside the waiting room
        public void UpdateHostRoomSelection(BattleLevelId level, int hostHeroSlot)
        {
            BattleMatchConfig.SelectedLevel = level;
            BattleMatchConfig.HostHeroSlot = Mathf.Clamp(hostHeroSlot, 0, 1);
            if (!IsHost || !runner || !runner.SessionInfo.IsValid) return;

            runner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty>
            {
                ["lvl"] = (int)level,
                ["hslot"] = BattleMatchConfig.HostHeroSlot,
                ["go"] = 0
            });
        }

        // Host starts the match for BOTH players!
        public async void HostLaunchOnlineMatch()
        {
            if (!IsHost || launching || !runner) return;
            launching = true;
            Status = "Iniciando partida para ambos jugadores...";

            if (runner.SessionInfo.IsValid)
            {
                runner.SessionInfo.IsOpen = false;
                runner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty>
                {
                    ["lvl"] = (int)BattleMatchConfig.SelectedLevel,
                    ["hslot"] = BattleMatchConfig.HostHeroSlot,
                    ["go"] = 1
                });
            }

            // Wait until the Client actually receives 'go=1' and leaves the lobby (fast on low ping, safe up to 2.6s on high ping!)
            float waitElapsed = 0f;
            while (waitElapsed < 2.6f && runner && runner.IsRunning && runner.ActivePlayers.Count() >= 2)
            {
                await Task.Delay(80);
                waitElapsed += 0.08f;
            }
            await TransitionToGameScene(isOnline: true);
        }

        public async void LaunchSoloLocal(BattleLevelId level, int heroSlot)
        {
            if (Busy || launching) return;
            launching = true;
            BattleMatchConfig.LaunchedFromMenu = true;
            BattleMatchConfig.IsOnline = false;
            BattleMatchConfig.IsHost = true;
            BattleMatchConfig.SelectedLevel = level;
            BattleMatchConfig.HostHeroSlot = Mathf.Clamp(heroSlot, 0, 1);
            await TransitionToGameScene(isOnline: false);
        }

        public async void LeaveRoomOrLobby()
        {
            if (Busy) return;
            Busy = true;
            await ShutdownRunner();
            Status = "Saliste de la sala";
            Busy = false;
        }

        async Task TransitionToGameScene(bool isOnline)
        {
            launching = true;
            await ShutdownRunner();
            string sceneName = BattleMatchConfig.SceneName(BattleMatchConfig.SelectedLevel, isOnline);
            SceneManager.LoadScene(sceneName);
        }

        // ---------------- PHOTON FUSION CALLBACKS ----------------
        public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> sessionList)
        {
            PublicRooms.Clear();
            foreach (var s in sessionList)
            {
                if (!s.IsVisible || !s.IsOpen) continue;
                int lvl = 0;
                int hslot = 0;
                if (s.Properties != null)
                {
                    if (s.Properties.TryGetValue("lvl", out var lp)) lvl = (int)lp;
                    if (s.Properties.TryGetValue("hslot", out var sp)) hslot = (int)sp;
                }
                PublicRooms.Add(new PublicRoomSummary
                {
                    Code = s.Name,
                    Level = (BattleLevelId)Mathf.Clamp(lvl, 0, 2),
                    HostHeroSlot = Mathf.Clamp(hslot, 0, 1),
                    PlayerCount = s.PlayerCount,
                    MaxPlayers = s.MaxPlayers,
                    IsOpen = s.IsOpen && s.PlayerCount < s.MaxPlayers
                });
            }
            Status = PublicRooms.Count == 0
                ? "No hay salas públicas abiertas ahora mismo — ¡crea una nueva!"
                : $"{PublicRooms.Count} sala(s) pública(s) encontrada(s)";
        }

        public void OnPlayerJoined(NetworkRunner r, PlayerRef p)
        {
            Status = $"Conectados: {r.ActivePlayers.Count()}/2 · ¡Listos para repartirse personajes e iniciar!";
        }

        public void OnPlayerLeft(NetworkRunner r, PlayerRef p)
        {
            Status = "Un jugador salió de la sala · Esperando compañero (1/2)";
        }

        public void OnShutdown(NetworkRunner r, ShutdownReason reason)
        {
            if (r != runner) return;
            if (!launching) Status = "Desconectado: " + reason;
            InBrowserLobby = false;
            Busy = false;
        }

        public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (r.ActivePlayers.Count() < 2) request.Accept(); else request.Refuse();
        }

        public void OnConnectFailed(NetworkRunner r, NetAddress address, NetConnectFailedReason reason) => Status = "Conexión fallida: " + reason;
        public void OnConnectedToServer(NetworkRunner r) { }
        public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) => Status = "Desconectado del servidor: " + reason;
        public void OnInput(NetworkRunner r, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput input) { }
        public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner r, HostMigrationToken token) => Status = "El anfitrión abandonó la sala";
        public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey key, float progress) { }
        public void OnSceneLoadStart(NetworkRunner r) { }
        public void OnSceneLoadDone(NetworkRunner r) { }
        public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
        public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
    }
}
