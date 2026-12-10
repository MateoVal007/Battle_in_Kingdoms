using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public struct VillageInput : INetworkInput { public float Move, LiftY; public int LiftPress; public NetworkButtons Buttons; }

public class VillageOnline : MonoBehaviour, INetworkRunnerCallbacks
{
    public const string ProtocolVersion = "pueblo-v15-bomber";
    public static VillageOnline Instance { get; private set; }
    public static bool CanSimulate => !Instance || (Instance.Connected && Instance.IsHost && Instance.PlayerCount == 2);
    public NetworkRunner runner;
    public bool Connected => runner && runner.IsRunning;
    public bool IsHost => Connected && runner.IsServer;
    public int LocalHeroIndex
    {
        get
        {
            if (world && world.Object && world.Object.IsValid && runner)
            {
                if (world.WarriorPlayer == runner.LocalPlayer) return 0;
                if (world.MagePlayer == runner.LocalPlayer) return 1;
                int hs = Mathf.Clamp(world.HostHeroSlot, 0, 1);
                return IsHost ? hs : (1 - hs);
            }
            if (BattleMatchConfig.LaunchedFromMenu)
                return Mathf.Clamp(BattleMatchConfig.LocalHeroSlot, 0, 1);
            return IsHost ? 0 : 1;
        }
    }
    public bool IsLocalWarrior => LocalHeroIndex == 0;
    public int PlayerCount
    {
        get
        {
            if (!Connected) return 0;
            int n = 0;
            foreach (var _ in runner.ActivePlayers) n++;
            return n;
        }
    }
    public bool Smoke;
    public string ReportPath;
    public string RoomName => room;
    string room = "pueblo-01", status = "Conectando a la sala...", region = "us";
    bool busy;
    bool jumpPending, attackPending, previousPending, nextPending, usePending, lifePending;
    int liftPress;
    public VillageNetworkWorld world;
    public static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this; DontDestroyOnLoad(gameObject); Application.runInBackground = true;
        Smoke = Arg("-village-test") != null; ReportPath = Arg("-village-report");
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool("VillageOnlineEditorTest", false))
        { UnityEditor.SessionState.SetBool("VillageOnlineEditorTest", false); Smoke = true; ReportPath = "C:/Users/MAQ/Documents/ChatGPT/Juego final/outputs/Pueblo_online/editor-host-result.txt"; }
#endif
    }

    async void Start()
    {
        var role = Arg("-village-role");
        if (Application.isEditor && Smoke) { role = "host"; room = "pueblo-v3-editor-check"; }
        if (role != null)
        {
            room = Arg("-village-room") ?? room;
            await Connect(role == "host");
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
        for (int attempt = 1; attempt <= 6; attempt++)
        {
            if (!this || Connected) return;
            if (await Connect(true) || !this) return;
            status = $"Reintentando crear sala {room} ({attempt}/6)...";
            await Task.Delay(650);
        }
    }

    async Task ConnectClientWithRetry()
    {
        status = "Conectando con anfitrión en Nivel 1...";
        await Task.Delay(250);
        for (int attempt = 1; attempt <= 30; attempt++)
        {
            if (!this || Connected) return;
            bool ok = await Connect(false);
            if (ok || !this) return;
            status = $"Buscando sala {room} ({attempt}/30)...";
            await Task.Delay(700);
        }
        if (this && !Connected)
            status = $"No se encontró la sala {room}. Pulsa Esc para volver al menú.";
    }

    void Update()
    {
        var k = Keyboard.current; if (k == null || !Connected) return;
        if (BattlePauseMenu.IsPaused || VillageIntroDialogue.IsActive) return;
        var m = Mouse.current;
        bool shielding = IsLocalWarrior && (k.lKey.isPressed || (m != null && m.rightButton.isPressed));
        jumpPending |= k.spaceKey.wasPressedThisFrame || (!shielding && k.wKey.wasPressedThisFrame);
        attackPending |= k.fKey.wasPressedThisFrame || k.kKey.wasPressedThisFrame || (m != null && m.leftButton.wasPressedThisFrame);
        previousPending |= k.qKey.wasPressedThisFrame; nextPending |= k.eKey.wasPressedThisFrame; usePending |= k.rKey.wasPressedThisFrame; lifePending |= k.tKey.wasPressedThisFrame;
        if (PlayerCount == 2 && Application.isFocused && k.gKey.wasPressedThisFrame) liftPress++;
        if (IsHost && k.rKey.wasPressedThisFrame && world) world.Game.RestartPair();
    }

    public async Task<bool> Connect(bool host)
    {
        if (busy || Connected) return Connected;
        room = (room ?? "").Trim().ToUpperInvariant();
        if (room.Length < 3) { status = "Código de sala inválido"; return false; }
        busy = true; status = host ? "Creando sala online..." : "Conectando a la sala...";
        bool ok = false;
        try
        {
            var go = new GameObject("Photon Fusion Runner"); DontDestroyOnLoad(go);
            runner = go.AddComponent<NetworkRunner>(); runner.ProvideInput = true; runner.AddCallbacks(this);
            var sceneManager = go.AddComponent<NetworkSceneManagerDefault>();
            var settings = Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.GetCopy(); settings.FixedRegion = region; settings.AppVersion = ProtocolVersion;
            var result = await runner.StartGame(new StartGameArgs
            {
                GameMode = host ? GameMode.Host : GameMode.Client,
                SessionName = room,
                PlayerCount = 2,
                Scene = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex),
                SceneManager = sceneManager,
                CustomPhotonAppSettings = settings,
                EnableClientSessionCreation = false,
                IsVisible = false,
                IsOpen = true
            });
            ok = result.Ok;
            string myRoleName = IsLocalWarrior ? "Guerrero" : "Mago";
            string otherRoleName = IsLocalWarrior ? "mago" : "guerrero";
            status = result.Ok
                ? (host ? $"{myRoleName} · esperando al {otherRoleName}" : $"{myRoleName} · conectado")
                : "No se pudo conectar: " + result.ShutdownReason;
            if (!result.Ok) { if (runner) Destroy(runner.gameObject); runner = null; }
        }
        catch (Exception e) { status = "Error de conexión: " + e.GetType().Name; Debug.LogException(e); if (runner) Destroy(runner.gameObject); runner = null; }
        busy = false;
        return ok;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void OnGUI()
    {
        if (BattlePauseMenu.IsPaused) return;
        if (VillageIntroDialogue.IsActive && Connected && PlayerCount == 2) return;
        BattleUIStyles.LockSkinLabels();
        var old = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1));
        string roomLabel = BattleMatchConfig.IsPublicRoom ? "Sala Pública" : "Sala " + room;
        if (!Connected)
        {
            // Compact forged status pill cleanly below Zone Crest (legacy room menu removed!)
            GUI.Box(new Rect(390, 94, 500, 34), "", VillageFantasyHUD.SubPlateStyle);
            GUI.Label(new Rect(400, 100, 480, 22), "Online · " + roomLabel + " · " + status, VillageFantasyHUD.SmallMutedStyle);
        }
        else if (PlayerCount < 2)
        {
            GUI.Box(new Rect(370, 94, 540, 34), "", VillageFantasyHUD.SubPlateStyle);
            GUI.Label(new Rect(380, 100, 520, 22), "Online · " + roomLabel + " · 1/2 · Esperando al compañero (Esc: Pausa)", VillageFantasyHUD.SmallMutedStyle);
        }
        else
        {
            GUI.Box(new Rect(468, 94, 344, 24), "", VillageFantasyHUD.SubPlateStyle);
            GUI.Label(new Rect(476, 97, 328, 18), roomLabel + " · 2/2 conectados · Esc: Pausa", VillageFantasyHUD.SmallMutedStyle);
        }
        GUI.matrix = old;
    }

    public void OnInput(NetworkRunner r, NetworkInput input)
    {
        var data = new VillageInput(); var k = Keyboard.current;
        if (VillageIntroDialogue.IsActive)
        {
            data.Buttons.Set(10, VillageIntroDialogue.LocalSkipVoted);
        }
        else if (k != null && Application.isFocused && !BattlePauseMenu.IsPaused)
        {
            data.Move = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
            var m = Mouse.current;
            bool shielding = IsLocalWarrior && (k.lKey.isPressed || (m != null && m.rightButton.isPressed));
            data.LiftY = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
            data.LiftPress = liftPress;
            bool mouseAttack = m != null && m.leftButton.isPressed;
            data.Buttons.Set(0, jumpPending || k.spaceKey.isPressed || (!shielding && k.wKey.isPressed));
            data.Buttons.Set(1, attackPending || k.fKey.isPressed || k.kKey.isPressed || mouseAttack); data.Buttons.Set(2, shielding);
            data.Buttons.Set(3, k.sKey.isPressed); data.Buttons.Set(4, k.wKey.isPressed);
            data.Buttons.Set(5, previousPending || k.qKey.isPressed); data.Buttons.Set(6, nextPending || k.eKey.isPressed); data.Buttons.Set(7, usePending || k.rKey.isPressed); data.Buttons.Set(8, lifePending || k.tKey.isPressed);
            data.Buttons.Set(9, k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
        }
        jumpPending = attackPending = previousPending = nextPending = usePending = lifePending = false;
        if (Smoke && world) data = world.TestInput(IsHost);
        input.Set(data);
    }

    public void OnPlayerJoined(NetworkRunner r, PlayerRef p) { status = "Conectados: " + r.ActivePlayers.Count() + "/2"; }
    public void OnPlayerLeft(NetworkRunner r, PlayerRef p)
    {
        if (IsHost && r && r.SessionInfo.IsValid) r.SessionInfo.IsOpen = true;
        status = $"Compañero salió · esperando en sala {room} (1/2)";
        if (IsHost && world) world.Game.Lift.Cancel();
    }
    public void OnShutdown(NetworkRunner r, ShutdownReason reason) { status = "Conexión cerrada: " + reason; busy = false; }
    public void OnConnectedToServer(NetworkRunner r) { }
    public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) { status = "Desconectado: " + reason; }
    public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { if (r.ActivePlayers.Count() < 2) request.Accept(); else request.Refuse(); }
    public void OnConnectFailed(NetworkRunner r, NetAddress address, NetConnectFailedReason reason) { status = "No se pudo entrar: " + reason; }
    public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput input) { input.Set(default(VillageInput)); }
    public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> list) { }
    public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner r, HostMigrationToken token) { status = "El anfitrión salió. Pulsa Esc para volver al menú."; }
    public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey key, ReadOnlySpan<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey key, float progress) { }
    public void OnSceneLoadStart(NetworkRunner r) { }
    public void OnSceneLoadDone(NetworkRunner r) { }
    public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
    public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef p) { }
}
