using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kingdoms.Survival
{
    public sealed class SurvivalSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        public static SurvivalSession Instance { get; private set; }
        public NetworkRunner runner;
        public bool Connected => runner && runner.IsRunning;
        public bool IsHost => Connected && runner.IsServer;
        public int PlayerCount => Connected ? runner.ActivePlayers.Count() : 0;
        public string room = "plaza-02", status = "Prueba local · Tab cambia de personaje";
        public bool showMenu;
        bool busy;
        public bool onlineRequested;

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
        }

        void Start()
        {
            var role = SurvivalNetworkProbe.Arg("-survival-role");
            if (role != null)
            {
                gameObject.AddComponent<SurvivalNetworkProbe>();
                room = SurvivalNetworkProbe.Arg("-survival-room") ?? room;
                Connect(role == "host");
            }
            else if (BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline)
            {
                room = string.IsNullOrWhiteSpace(BattleMatchConfig.RoomCode) ? room : BattleMatchConfig.RoomCode;
                if (BattleMatchConfig.IsHost)
                    Connect(true);
                else
                    _ = ConnectClientWithRetry();
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        async Task ConnectClientWithRetry()
        {
            // Give Host ~0.9s to finish loading Level 2 and open the Photon session, then retry cleanly up to 6 times.
            onlineRequested = true;
            status = "Esperando al anfitrión en Nivel 2...";
            await Task.Delay(900);
            for (int attempt = 1; attempt <= 6; attempt++)
            {
                if (!this || Connected) return;
                bool ok = await ConnectAsync(false);
                if (ok || !this) return;
                status = $"Reconectando con anfitrión ({attempt}/6)...";
                await Task.Delay(1400);
            }
        }

        public async void Connect(bool host) => await ConnectAsync(host);

        public async Task<bool> ConnectAsync(bool host)
        {
            if (busy || Connected) return Connected;
            room = (room ?? "").Trim();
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
                var go = new GameObject("Fusion · Supervivencia");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<NetworkRunner>();
                runner.ProvideInput = true;
                runner.AddCallbacks(this);
                var settings = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.GetCopy();
                settings.AppVersion = "kingdoms-survival-v8-bomber";
                settings.FixedRegion = "us";
                int buildIdx = SceneManager.GetActiveScene().buildIndex;
                var startArgs = new StartGameArgs
                {
                    GameMode = host ? GameMode.Host : GameMode.Client,
                    SessionName = room,
                    PlayerCount = 2,
                    EnableClientSessionCreation = false,
                    IsVisible = false,
                    CustomPhotonAppSettings = settings,
                    SceneManager = go.AddComponent<NetworkSceneManagerDefault>()
                };
                if (buildIdx >= 0) startArgs.Scene = SceneRef.FromIndex(buildIdx);

                var result = await runner.StartGame(startArgs);
                ok = result.Ok;
                int mySlot = BattleMatchConfig.LaunchedFromMenu
                    ? (host ? BattleMatchConfig.HostHeroSlot : 1 - BattleMatchConfig.HostHeroSlot)
                    : (host ? 0 : 1);
                status = result.Ok
                    ? "Sala conectada · " + (mySlot == 0 ? "Guerrero" : "Mago")
                    : "No se pudo conectar: " + result.ShutdownReason;
                if (!result.Ok)
                {
                    onlineRequested = false;
                    Destroy(go);
                    runner = null;
                }
                else
                {
                    showMenu = false;
                }
            }
            catch (Exception e)
            {
                onlineRequested = false;
                status = "Conexión: " + e.Message;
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
            if (SurvivalArena.Instance)
            {
                SurvivalArena.Instance.externalSimulation = false;
                foreach (var h in SurvivalArena.Instance.heroes)
                    if (h && h.agent) h.agent.enabled = true;
            }
            status = "Desconectado · Modo local";
            busy = false;
        }

        public void OnInput(NetworkRunner r, NetworkInput input)
        {
            var arena = SurvivalArena.Instance;
            int slot = arena ? arena.activeHero : (IsHost ? 0 : 1);
            input.Set(SurvivalNetworkProbe.Instance
                ? SurvivalNetworkProbe.Instance.Input(IsHost)
                : arena ? arena.commands[Mathf.Clamp(slot, 0, 1)] : default(SurvivalCommand));
        }

        public void OnPlayerJoined(NetworkRunner r, PlayerRef p) { status = "Jugadores: " + r.ActivePlayers.Count() + "/2"; }
        public void OnPlayerLeft(NetworkRunner r, PlayerRef p) { status = "Compañero desconectado · partida en pausa"; }
        public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput input) { input.Set(default(SurvivalCommand)); }
        public void OnShutdown(NetworkRunner r, ShutdownReason reason)
        {
            status = "Sesión cerrada: " + reason;
            busy = false;
            onlineRequested = false;
            if (SurvivalArena.Instance) SurvivalArena.Instance.externalSimulation = false;
        }
        public void OnConnectedToServer(NetworkRunner r) { }
        public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) { status = "Desconectado: " + reason; }
        public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { if (r.ActivePlayers.Count() < 2) request.Accept(); else request.Refuse(); }
        public void OnConnectFailed(NetworkRunner r, NetAddress address, NetConnectFailedReason reason) { status = "No se pudo entrar: " + reason; }
        public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> list) { }
        public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner r, HostMigrationToken token) { status = "El anfitrión salió · vuelve a crear la sala"; }
        public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey key, float progress) { }
        public void OnSceneLoadStart(NetworkRunner r) { }
        public void OnSceneLoadDone(NetworkRunner r) { }
        public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
        public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
    }
}
