using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.ShootEmUp
{
    // Photon Fusion 2-player online co-op session for Level 3 (Host = Animal Ágil, Client = Valkiria).
    public sealed class ShootEmUpSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        public const string ProtocolVersion = "kingdoms-nivel3-v1";
        public static ShootEmUpSession Instance { get; private set; }

        public NetworkRunner runner;
        public bool Connected => runner && runner.IsRunning;
        public bool IsHost => Connected && runner.IsServer;
        public int PlayerCount => Connected ? runner.ActivePlayers.Count() : 0;

        public string room = "fortaleza-03";
        public string status = "Modo local · Tab alterna entre Animal Ágil y Valkiria";
        public bool showMenu;
        public bool onlineRequested;

        bool busy;
        float cachedAimDeg;

        public static string Arg(string key)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
        }

        void Start()
        {
            string role = Arg("-nivel3-role");
            if (role != null)
            {
                room = Arg("-nivel3-room") ?? room;
                Connect(role == "host");
            }
            else if (BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline)
            {
                room = string.IsNullOrWhiteSpace(BattleMatchConfig.RoomCode) ? room : BattleMatchConfig.RoomCode.Trim().ToUpperInvariant();
                if (BattleMatchConfig.IsHost)
                    _ = ConnectHostWithRetry();
                else
                    _ = ConnectClientWithRetry();
            }
        }

        async Task ConnectHostWithRetry()
        {
            onlineRequested = true;
            for (int attempt = 1; attempt <= 6; attempt++)
            {
                if (!this || Connected) return;
                if (await ConnectAsync(true) || !this) return;
                status = $"Reintentando crear sala {room} ({attempt}/6)...";
                await Task.Delay(650);
            }
        }

        async Task ConnectClientWithRetry()
        {
            onlineRequested = true;
            status = $"Conectando con anfitrión en sala {room}...";
            await Task.Delay(300);
            for (int attempt = 1; attempt <= 20; attempt++)
            {
                if (!this || Connected) return;
                bool ok = await ConnectAsync(false);
                if (ok || !this) return;
                status = $"Esperando sala {room} ({attempt})...";
                await Task.Delay(750);
            }
            // Keep polling calmly every 1.6s as long as the player stays waiting in the online scene
            while (this && !Connected && BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline && !BattleMatchConfig.IsHost)
            {
                status = $"Esperando que el anfitrión abra la sala {room} (Esc: Menú)...";
                await Task.Delay(1600);
                if (!this || Connected) return;
                if (await ConnectAsync(false)) return;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public async void Connect(bool host) => await ConnectAsync(host);

        public async Task<bool> ConnectAsync(bool host)
        {
            if (busy || Connected) return Connected;
            room = (room ?? "").Trim().ToUpperInvariant();
            if (room.Length < 3)
            {
                status = "Escribe un nombre de sala de al menos 3 caracteres";
                return false;
            }

            busy = true;
            onlineRequested = true;
            status = host ? "Creando sala online..." : "Conectando a sala...";
            bool ok = false;

            try
            {
                var go = new GameObject("Fusion · Nivel 3");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<NetworkRunner>();
                runner.ProvideInput = true;
                runner.AddCallbacks(this);

                var settings = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.GetCopy();
                settings.AppVersion = ProtocolVersion;
                settings.FixedRegion = "us";

                int buildIdx = SceneManager.GetActiveScene().buildIndex;
                var startArgs = new StartGameArgs
                {
                    GameMode = host ? GameMode.Host : GameMode.Client,
                    SessionName = room,
                    PlayerCount = 2,
                    EnableClientSessionCreation = false,
                    IsVisible = false,
                    IsOpen = true,
                    CustomPhotonAppSettings = settings,
                    SceneManager = go.AddComponent<NetworkSceneManagerDefault>()
                };
                if (buildIdx >= 0)
                    startArgs.Scene = SceneRef.FromIndex(buildIdx);

                var result = await runner.StartGame(startArgs);
                ok = result.Ok;
                if (result.Ok)
                {
                    int mySlot = BattleMatchConfig.LaunchedFromMenu
                        ? (host ? BattleMatchConfig.HostHeroSlot : 1 - BattleMatchConfig.HostHeroSlot)
                        : (host ? 0 : 1);
                    string heroLabel = mySlot == 0 ? "Animal Ágil" : "Valkiria";
                    string partnerLabel = mySlot == 0 ? "Valkiria" : "Animal Ágil";
                    status = host ? $"Sala creada · Eres {heroLabel} (esperando a {partnerLabel})" : $"Conectado · Eres {heroLabel}";
                    showMenu = false;
                }
                else
                {
                    status = "No se pudo conectar: " + result.ShutdownReason;
                    if (!(BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline))
                        onlineRequested = false;
                    Destroy(go);
                    runner = null;
                }
            }
            catch (Exception e)
            {
                if (!(BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline))
                    onlineRequested = false;
                status = "Error de conexión: " + e.Message;
                if (runner) Destroy(runner.gameObject);
                runner = null;
            }

            busy = false;
            return ok;
        }

        public async void Leave()
        {
            if (busy) return;
            busy = true;
            if (runner)
            {
                await runner.Shutdown();
                if (runner) Destroy(runner.gameObject);
                runner = null;
            }
            onlineRequested = false;
            if (ShootEmUpManager.Instance)
            {
                ShootEmUpManager.Instance.externalHostSimulation = false;
                ShootEmUpManager.Instance.externalClientMode = false;
            }
            status = "Desconectado · Volviendo a modo local";
            busy = false;
        }

        public void OnInput(NetworkRunner r, NetworkInput input)
        {
            var mgr = ShootEmUpManager.Instance;
            int hostSlot = BattleMatchConfig.LaunchedFromMenu ? BattleMatchConfig.HostHeroSlot : 0;
            int heroIdx = (mgr && (mgr.externalClientMode || mgr.externalHostSimulation))
                ? Mathf.Clamp(mgr.ActiveLocalHero, 0, 1)
                : (IsHost ? hostSlot : (1 - hostSlot));
            var myHero = (mgr && mgr.heroes != null && heroIdx < mgr.heroes.Length) ? mgr.heroes[heroIdx] : null;
            var cmd = ShootEmUpInput.SampleCommand(myHero, mgr, Time.fixedDeltaTime, ref cachedAimDeg);
            input.Set(cmd);
        }

        public void OnPlayerJoined(NetworkRunner r, PlayerRef p)
        {
            status = $"Conectados: {r.ActivePlayers.Count()}/2 · Tú: {(IsHost ? "Animal Ágil" : "Valkiria")}";
        }

        public void OnPlayerLeft(NetworkRunner r, PlayerRef p)
        {
            if (IsHost && r && r.SessionInfo.IsValid) r.SessionInfo.IsOpen = true;
            status = $"Compañero desconectado · esperando en sala {room} (1/2)";
        }

        public void OnShutdown(NetworkRunner r, ShutdownReason reason)
        {
            status = "Sesión cerrada: " + reason;
            busy = false;
            if (!(BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline))
            {
                onlineRequested = false;
                if (ShootEmUpManager.Instance)
                {
                    ShootEmUpManager.Instance.externalHostSimulation = false;
                    ShootEmUpManager.Instance.externalClientMode = false;
                }
            }
        }

        public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput input) => input.Set(default(ShootEmUpCommand));
        public void OnConnectedToServer(NetworkRunner r) { }
        public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) => status = "Desconectado: " + reason;
        public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (r.ActivePlayers.Count() < 2) request.Accept(); else request.Refuse();
        }
        public void OnConnectFailed(NetworkRunner r, NetAddress address, NetConnectFailedReason reason) => status = "No se pudo entrar: " + reason;
        public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> list) { }
        public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner r, HostMigrationToken token) => status = "El anfitrión salió · vuelve a crear la sala";
        public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey key, float progress) { }
        public void OnSceneLoadStart(NetworkRunner r) { }
        public void OnSceneLoadDone(NetworkRunner r) { }
        public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
        public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
    }
}
