using System.Collections.Generic;
using System.Linq;
using Kingdoms.Menu;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public sealed class ShootEmUpManager : MonoBehaviour
    {
        public static ShootEmUpManager Instance { get; private set; }

        public ShootEmUpConfig config = new ShootEmUpConfig();
        public ShootEmUpHero[] heroes = new ShootEmUpHero[2]; // [0] = Animal Ágil, [1] = Valkiria
        public ShootEmUpCamera levelCamera;
        public Transform chamberGate;

        [Header("Materiales compartidos")]
        public Material animalShotMat;
        public Material valkyrieShotMat;
        public Material enemyShotMat;
        public Material accentGoldMat;
        public Material flightAuraMat;

        // Multiplayer control flags (managed by ShootEmUpNetworkWorld when online)
        [HideInInspector] public bool externalHostSimulation;
        [HideInInspector] public bool externalClientMode;
        [HideInInspector] public bool automatedTestOverride;
        [System.NonSerialized] public ShootEmUpCommand automatedCommand;

        public bool IsOnlineSession => ShootEmUpSession.Instance && ShootEmUpSession.Instance.Connected;
        public bool OnlineModeLocked => (BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline)
            || (ShootEmUpSession.Instance && (ShootEmUpSession.Instance.Connected || ShootEmUpSession.Instance.onlineRequested));
        public bool WaitingForOnlinePartner => OnlineModeLocked && (!IsOnlineSession || ShootEmUpSession.Instance.PlayerCount < 2);
        public LevelMode Mode { get; private set; } = LevelMode.OnFoot;
        public int ActiveLocalHero { get; set; } = 0;
        public int TeamLives { get; private set; }
        public int Stars { get; private set; }
        public int Score { get; private set; }
        public string Notice { get; private set; } = "Tramo 1 · Kethra y Valkiria — llega al Punto de Vuelo";
        public int RemainingChamberEnemies { get; private set; }
        public bool InStartGrace => Time.time < startGraceUntil;
        float startGraceUntil;
        bool firstFlightGraceUsed;
        public string ChamberGateHint { get; private set; } = "";

        // Dedicated Boss Encounter state (synced cleanly to Online Client!)
        public ShootEmUpEnemy ActiveBoss { get; private set; }
        public bool BossEncounterLocked { get; private set; }
        public float BossAlertLeft { get; private set; }
        public int ActiveBossIndex => ActiveBoss ? Enemies.IndexOf(ActiveBoss) : -1;

        // Flight scrolling bounds
        public float FlightStartX { get; private set; }
        public float FlightEndX { get; private set; }
        public float FlightBaseY { get; private set; }
        public float ScrollX { get; private set; }

        // Checkpoint state
        public Vector3 CheckpointPos { get; private set; } = new Vector3(3f, 0.2f, 0f);
        public LevelMode CheckpointMode { get; private set; } = LevelMode.OnFoot;
        readonly HashSet<string> collectedExtraLives = new HashSet<string>();

        // Cooperative combined ability state (single central authority per GDD)
        public float ComboActiveLeft { get; private set; }
        public float ComboCooldownLeft { get; private set; }
        public bool ComboActive => ComboActiveLeft > 0f;
        float comboPendingAt = -10f;
        int comboRequester = -1;

        float transitionTimer;
        LevelMode transitionTarget;
        Vector3 transitionAnchor;
        float noticeUntil;
        float defeatResetTimer;
        float explosionHoldTimer;
        bool midAirCheckpointSaved;
        bool victoryDialoguePending;
        float localAimDeg;
        float lastRearAlertAt = -10f;
        Collider chamberEntryWallCollider;
        Collider postFlightBackWallCollider;

        public readonly List<ShootEmUpEnemy> Enemies = new List<ShootEmUpEnemy>();
        public readonly List<ShootEmUpLadder> Ladders = new List<ShootEmUpLadder>();
        public readonly List<ShootEmUpPickup> Pickups = new List<ShootEmUpPickup>();
        public readonly List<ShootEmUpModeGate> ModeGates = new List<ShootEmUpModeGate>();
        public readonly List<ShootEmUpProjectile> ActiveProjectiles = new List<ShootEmUpProjectile>();

        bool listsPopulated;

        void Awake()
        {
            Instance = this;
            TeamLives = config.initialTeamLives;
            startGraceUntil = Time.time + 4.5f;
            EnsureSceneListsPopulated();
        }

        static int CompareDeterministic(Component a, Component b)
        {
            if (a == b) return 0;
            if (!a) return -1;
            if (!b) return 1;
            Vector3 pa = a.transform.position;
            Vector3 pb = b.transform.position;
            int cmp = Mathf.RoundToInt(pa.x * 100f).CompareTo(Mathf.RoundToInt(pb.x * 100f));
            if (cmp != 0) return cmp;
            cmp = Mathf.RoundToInt(pa.y * 100f).CompareTo(Mathf.RoundToInt(pb.y * 100f));
            if (cmp != 0) return cmp;
            cmp = Mathf.RoundToInt(pa.z * 100f).CompareTo(Mathf.RoundToInt(pb.z * 100f));
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(a.name, b.name);
        }

        // Deterministic world-coordinate sort guarantees 100% IDENTICAL array indices on Host AND Client!
        public void EnsureSceneListsPopulated()
        {
            if (listsPopulated) return;
            listsPopulated = true;

            Enemies.Clear();
            Enemies.AddRange(FindObjectsByType<ShootEmUpEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Enemies.Sort(CompareDeterministic);

            Ladders.Clear();
            Ladders.AddRange(FindObjectsByType<ShootEmUpLadder>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Ladders.Sort(CompareDeterministic);

            Pickups.Clear();
            Pickups.AddRange(FindObjectsByType<ShootEmUpPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Pickups.Sort(CompareDeterministic);

            ModeGates.Clear();
            ModeGates.AddRange(FindObjectsByType<ShootEmUpModeGate>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            ModeGates.Sort(CompareDeterministic);
        }

        void Start()
        {
            EnsureSceneListsPopulated();

            foreach (var h in heroes)
                if (h) h.Initialize(this);

            IgnoreHeroToHeroCollisions();

            var entryWallGo = GameObject.Find("Muro entrada cámara");
            if (entryWallGo) chamberEntryWallCollider = entryWallGo.GetComponent<Collider>();

            EnsureLevelBoundsAndFlightObstacles();

            if (BattleMatchConfig.LaunchedFromMenu)
                ActiveLocalHero = Mathf.Clamp(BattleMatchConfig.LocalHeroSlot, 0, 1);

            if (!ShootEmUpSession.Instance)
                new GameObject("Sesión Online Nivel 3").AddComponent<ShootEmUpSession>();

            if (!automatedTestOverride)
                ShootEmUpIntroDialogue.TryStartIntro();

            // Pre-clear aerial/turret enemies in the first ~7 seconds of Flight 1 (X = 46..108) so ZERO robots
            // shoot before takeoff or sit in front of you during the 7-second flight practice corridor!
            foreach (var e in Enemies)
            {
                if (!e || e.IsBoss) continue;
                bool isFlightEnemy = e.kind == EnemyKind.FortressTurret || e.kind == EnemyKind.SkyDrone || e.kind == EnemyKind.SkyGunner;
                if (isFlightEnemy && e.transform.position.x >= 44f && e.transform.position.x <= 108f)
                    e.gameObject.SetActive(false);
            }

            SetNotice(OnlineModeLocked
                ? "Nivel 3 Online · Kethra y Valkiria (S agachar · Esc: Pausa)"
                : "Nivel 3 · Kethra y Valkiria (S agachar · Tab alternar compañero)", 6f);
        }

        void Update()
        {
            // Never silently fall back to local dual-hero play when this match is Online!
            if (externalClientMode || externalHostSimulation || OnlineModeLocked) return;
            if (ShootEmUpIntroDialogue.IsBlockingSimulation)
            {
                startGraceUntil = Mathf.Max(startGraceUntil, Time.time + 3.0f);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Local single-player convenience: pressing T revives whichever hero is currently downed!
            if (!automatedTestOverride && ShootEmUpInput.KeyDown(UnityEngine.InputSystem.Key.T))
            {
                for (int i = 0; i < heroes.Length; i++)
                    if (heroes[i] && heroes[i].IsDown && TryReviveHeroWithLife(i)) break;
            }

            // Local single-player / couch preview: Tab switches between Animal Ágil & Valkiria
            if (!automatedTestOverride && ShootEmUpInput.SwitchHeroDown && Mode != LevelMode.Victory && Mode != LevelMode.Defeat)
            {
                int other = 1 - ActiveLocalHero;
                if (heroes[other] && !heroes[other].IsDown)
                {
                    ActiveLocalHero = other;
                    localAimDeg = heroes[ActiveLocalHero].AimAngleDeg;
                    SetNotice($"Controlando a {heroes[ActiveLocalHero].DisplayName}", 2.2f);
                }
            }

            if (!automatedTestOverride && ShootEmUpInput.RestartDown && Mode == LevelMode.Defeat)
                RestartFromBeginning();

            var activeHero = heroes[ActiveLocalHero];
            var localCmd = automatedTestOverride
                ? automatedCommand
                : ShootEmUpInput.SampleCommand(activeHero, this, dt, ref localAimDeg);

            TickWorld(dt);

            for (int i = 0; i < heroes.Length; i++)
            {
                var h = heroes[i];
                if (!h) continue;
                if (i == ActiveLocalHero)
                {
                    h.SimulateStep(dt, localCmd, aiControlled: false);
                }
                else
                {
                    // Local mode: inactive partner NEVER moves or shoots automatically!
                    if (Mode == LevelMode.Flight && activeHero)
                        h.ParkPassivelyInFlight(activeHero.transform.position + new Vector3(-2.1f, i == 0 ? 1.4f : -1.4f, 0f), dt);
                    else
                        h.SimulateStep(dt, default, aiControlled: false);
                }
            }
        }

        // Authoritative Photon Fusion tick when 2 players are connected online!
        public void StepOnlineAuthoritative(float dt, ShootEmUpCommand p1Animal, ShootEmUpCommand p2Valkyrie)
        {
            TickWorld(dt);
            if (heroes.Length > 0 && heroes[0]) heroes[0].SimulateStep(dt, p1Animal, aiControlled: false);
            if (heroes.Length > 1 && heroes[1]) heroes[1].SimulateStep(dt, p2Valkyrie, aiControlled: false);
        }

        public void ApplyNetworkSnapshot(LevelMode mode, float scrollX, float flightBaseY,
            int lives, int stars, int score, float comboActive, float comboCd,
            bool gateActive, int activeBossIndex, float bossAlertLeft, string notice)
        {
            Mode = mode;
            ScrollX = scrollX;
            FlightBaseY = flightBaseY;
            TeamLives = lives;
            Stars = stars;
            Score = score;
            ComboActiveLeft = comboActive;
            ComboCooldownLeft = comboCd;
            ActiveBoss = (activeBossIndex >= 0 && activeBossIndex < Enemies.Count) ? Enemies[activeBossIndex] : null;
            BossEncounterLocked = ActiveBoss != null && ActiveBoss.Alive;
            BossAlertLeft = bossAlertLeft;
            Notice = notice;
            if (chamberGate && chamberGate.gameObject.activeSelf != gateActive)
                chamberGate.gameObject.SetActive(gateActive);
        }

        void TickWorld(float dt)
        {
            if (ComboActiveLeft > 0f)
            {
                ComboActiveLeft = Mathf.Max(0f, ComboActiveLeft - dt);
                if (ComboActiveLeft <= 0f)
                    BattleSoundManager.Play(BattleSfx.ShieldDesactivation, 0.85f);
            }
            if (ComboCooldownLeft > 0f) ComboCooldownLeft = Mathf.Max(0f, ComboCooldownLeft - dt);
            if (BossAlertLeft > 0f) BossAlertLeft = Mathf.Max(0f, BossAlertLeft - dt);

            UpdateChamberEntryWallCollision();

            // Deterministic pickup sweep every simulation tick (both OnFoot AND Flight, Local AND Online Host!)
            if (Mode != LevelMode.Victory && Mode != LevelMode.Defeat)
            {
                for (int i = 0; i < Pickups.Count; i++)
                {
                    var pk = Pickups[i];
                    if (pk && pk.Available && pk.gameObject.activeSelf)
                        pk.TryCollectStep(this);
                }
            }

            switch (Mode)
            {
                case LevelMode.TransitionToFlight:
                case LevelMode.TransitionToFoot:
                    TickTransition(dt);
                    break;
                case LevelMode.Flight:
                    TickFlightScroll(dt);
                    break;
                case LevelMode.OnFoot:
                    CheckChamberGate();
                    break;
            }

            // In local singleplayer: if the active hero falls while their partner is STILL ALIVE, seamlessly hand control
            // to the surviving partner so the level keeps advancing without resetting to the checkpoint!
            if (!IsOnlineSession && Mode != LevelMode.Defeat && Mode != LevelMode.Victory)
            {
                var cur = heroes[ActiveLocalHero];
                int otherIdx = 1 - ActiveLocalHero;
                var other = (otherIdx >= 0 && otherIdx < heroes.Length) ? heroes[otherIdx] : null;
                if (cur && cur.IsDown && other && !other.IsDown)
                {
                    ActiveLocalHero = otherIdx;
                    localAimDeg = other.AimAngleDeg;
                    // If the surviving partner was left far behind on foot, bring them smoothly near the battle so the player doesn't lose progress!
                    if (Mode == LevelMode.OnFoot && Vector3.Distance(other.transform.position, cur.transform.position) > 12f)
                    {
                        Vector3 safePos = FindSafeRevivePos(cur.transform.position);
                        other.ReviveAt(safePos, other.health, 1.5f, flying: false);
                    }
                    else
                    {
                        other.GrantInvulnerability(1.2f);
                    }
                    SetNotice($"¡{cur.DisplayName} cayó! Continúas con {other.DisplayName}", 3.2f);
                }
            }

            // ONLY reset to checkpoint / deduct team life when BOTH heroes are completely down!
            bool teamWiped = heroes.Length > 0 && heroes.All(h => !h || h.IsDown);

            if (Mode != LevelMode.Defeat && Mode != LevelMode.Victory && defeatResetTimer <= 0f && teamWiped)
                HandleTeamDefeat();

            if (defeatResetTimer > 0f)
            {
                defeatResetTimer -= dt;
                if (defeatResetTimer <= 0f)
                    RespawnAtCheckpoint();
            }

            if (noticeUntil > 0f && Time.time > noticeUntil)
                noticeUntil = 0f;
        }

        void TickTransition(float dt)
        {
            transitionTimer -= dt;
            float t = 1f - Mathf.Clamp01(transitionTimer / Mathf.Max(0.1f, config.modeTransitionDuration));
            for (int i = 0; i < heroes.Length; i++)
            {
                var h = heroes[i];
                if (!h) continue;
                Vector3 slot = transitionTarget == LevelMode.Flight
                    ? new Vector3(FlightStartX - 3.5f + i * 2.2f, FlightBaseY + (i == 0 ? 1.2f : -1.2f), 0f)
                    : ComputeSafeLandingSlot(transitionAnchor, i);
                if (!h.IsDown)
                    h.MoveDuringTransition(slot, t);
            }

            if (transitionTimer <= 0f)
            {
                Mode = transitionTarget;
                bool flying = Mode == LevelMode.Flight;
                bool startedFirstFlightPractice = false;
                if (flying && !firstFlightGraceUsed && FlightStartX < 220f)
                {
                    firstFlightGraceUsed = true;
                    startedFirstFlightPractice = true;
                    // Clear EVERY enemy in the first ~56m of Flight 1 (~7.5 seconds of scroll) so the sky is
                    // genuinely EMPTY & PEACEFUL to learn 360° flight instead of frozen enemies sitting in your face!
                    float clearMaxX = FlightStartX + 56f;
                    foreach (var e in Enemies)
                    {
                        if (!e || e.IsBoss) continue;
                        if (e.transform.position.x >= FlightStartX - 6f && e.transform.position.x <= clearMaxX)
                            e.gameObject.SetActive(false);
                    }
                    SetNotice("¡VUELO 360°! Cielo despejado (7 s) para practicar vuelo con WASD y puntería 360°", 7.0f);
                }
                for (int i = 0; i < heroes.Length; i++)
                {
                    var h = heroes[i];
                    if (!h) continue;
                    if (!flying && !h.IsDown)
                    {
                        Vector3 groundSlot = ComputeSafeLandingSlot(transitionAnchor, i);
                        h.LandOnGroundAt(groundSlot);
                    }
                    else
                    {
                        h.SetFlightMode(flying);
                    }
                }
                IgnoreHeroToHeroCollisions();

                if (flying)
                {
                    ScrollX = FlightStartX;
                    if (!startedFirstFlightPractice)
                        SetNotice("MODO VUELO 360° SCI-FI · Ratón (o J/L) apunta · Clic/F dispara · C combinada", 5.5f);
                }
                else
                {
                    SetNotice("CÁMARA DE LA FORTALEZA · Combate a pie, agacharse (S) y escaleras (W/S)", 5.5f);
                }
            }
        }

        Vector3 ComputeSafeLandingSlot(Vector3 anchor, int heroIndex)
        {
            float targetX = anchor.x + (heroIndex == 0 ? 1.5f : 3.1f);
            float groundY = anchor.y;
            if (Physics.Raycast(new Vector3(targetX, anchor.y + 3.0f, 0f), Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.GetComponentInParent<ShootEmUpHero>() && !hit.collider.GetComponentInParent<ShootEmUpEnemy>())
                    groundY = hit.point.y;
            }
            return new Vector3(targetX, groundY + 0.04f, 0f);
        }

        void EnsureLevelBoundsAndFlightObstacles()
        {
            if (GameObject.Find("N3_BloqueosTechoYColisiones")) return;
            var root = new GameObject("N3_BloqueosTechoYColisiones").transform;

            // 1. Seal the Closed Chamber ceiling (Tramo 3: x=226..320) with a massive solid upper rock mass & invisible wall
            //    so Animal Ágil's double jump can NEVER get on top of the ceiling!
            var chamberRoof = GameObject.Find("Techo cámara");
            Material ceilingMat = null;
            if (chamberRoof)
            {
                var r = chamberRoof.GetComponent<Renderer>();
                if (r) ceilingMat = r.sharedMaterial;
                // Keep bottom face at y ≈ 11.3 while extending solid collider 18m upward!
                var boxCol = chamberRoof.GetComponent<BoxCollider>();
                if (boxCol)
                {
                    float sy = Mathf.Max(0.1f, chamberRoof.transform.lossyScale.y);
                    float targetWorldH = 18f;
                    boxCol.size = new Vector3(1f, targetWorldH / sy, 1.35f);
                    boxCol.center = new Vector3(0f, (targetWorldH * 0.5f - sy * 0.5f) / sy, 0f);
                }
            }
            if (!ceilingMat)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                ceilingMat = new Material(sh);
                ceilingMat.SetColor("_BaseColor", new Color(0.20f, 0.21f, 0.25f));
            }

            // Fill overhead ceiling mass with layered solid cave rock blocks & ceiling ribs so the top is completely sealed visually & physically
            for (int i = 0; i < 12; i++)
            {
                float rx = 230f + i * 8f;
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = $"BloqueTechoCamara_{i + 1}";
                block.transform.SetParent(root, false);
                block.transform.position = new Vector3(rx, 14.5f, 0.2f);
                block.transform.localScale = new Vector3(8.4f, 6.8f, 3.8f);
                block.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rib.name = $"RelieveTechoCamara_{i + 1}";
                Destroy(rib.GetComponent<Collider>());
                rib.transform.SetParent(root, false);
                rib.transform.position = new Vector3(rx + (i % 2 == 0 ? 1.2f : -1.2f), 11.05f, 0.8f);
                rib.transform.rotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 6f : -6f);
                rib.transform.localScale = new Vector3(4.6f, 1.35f, 2.2f);
                rib.GetComponent<Renderer>().sharedMaterial = ceilingMat;
            }

            // 2. Extend the Chamber entrance left wall (x=226) and Post-Flight Bridge back wall (x=633) to 40m tall
            //    so heroes can NEVER double-jump backwards off the on-foot platforms or over the roof edge!
            if (chamberEntryWallCollider)
            {
                chamberEntryWallCollider.transform.position = new Vector3(226.2f, 14f, 0f);
                chamberEntryWallCollider.transform.localScale = new Vector3(1.2f, 40f, 4.4f);
            }

            var postWall = GameObject.Find("Muro trasero puente final");
            if (postWall)
            {
                postWall.transform.position = new Vector3(633.0f, 14f, 0f);
                postWall.transform.localScale = new Vector3(1.2f, 40f, 4.4f);
                postFlightBackWallCollider = postWall.GetComponent<Collider>();
            }
            else
            {
                var bw = new GameObject("Muro trasero puente final (Auto)");
                bw.transform.SetParent(root, false);
                bw.transform.position = new Vector3(633.0f, 14f, 0f);
                var bc = bw.AddComponent<BoxCollider>();
                bc.size = new Vector3(1.2f, 40f, 4.4f);
                postFlightBackWallCollider = bc;
            }

            // Also seal the ceiling above Post-Flight Bridge (x=633..715, y=10.6..28) so nobody climbs over arches!
            var bridgeRoof = new GameObject("TechoInvisiblePuenteFinal");
            bridgeRoof.transform.SetParent(root, false);
            bridgeRoof.transform.position = new Vector3(674f, 19.6f, 0f);
            var bridgeRoofCol = bridgeRoof.AddComponent<BoxCollider>();
            bridgeRoofCol.size = new Vector3(84f, 18f, 4.4f);

            // 3. Ensure ALL Flight obstacle towers & overhead arches have solid, full-depth colliders aligned to their visuals!
            foreach (var col in FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
            {
                if (!col) continue;
                string n = col.gameObject.name;
                bool isTowerCol = n.StartsWith("Colisión torre", System.StringComparison.OrdinalIgnoreCase)
                               || n.StartsWith("Colisión trinchera", System.StringComparison.OrdinalIgnoreCase)
                               || n.StartsWith("Torre final", System.StringComparison.OrdinalIgnoreCase);
                bool isArchCol  = n.StartsWith("Colisión arco", System.StringComparison.OrdinalIgnoreCase)
                               || n.StartsWith("Colisión techo", System.StringComparison.OrdinalIgnoreCase);
                if (!isTowerCol && !isArchCol) continue;

                col.enabled = true;
                col.isTrigger = false;
                Vector3 sz = col.size;
                Vector3 ls = col.transform.lossyScale;
                float curWorldZ = Mathf.Abs(sz.z * ls.z);
                if (curWorldZ < 3.4f && Mathf.Abs(ls.z) > 0.01f)
                    sz.z = 3.4f / Mathf.Abs(ls.z);
                if (isArchCol && Mathf.Abs(ls.y) > 0.01f)
                {
                    float extraY = 0.65f / Mathf.Abs(ls.y);
                    sz.y += extraY;
                    col.center = new Vector3(col.center.x, col.center.y - extraY * 0.5f, col.center.z);
                }
                col.size = sz;
            }
        }

        void UpdateChamberEntryWallCollision()
        {
            if (Mode == LevelMode.Flight || Mode == LevelMode.TransitionToFoot || Mode == LevelMode.TransitionToFlight)
            {
                if (chamberEntryWallCollider) chamberEntryWallCollider.enabled = false;
                if (postFlightBackWallCollider) postFlightBackWallCollider.enabled = false;
                return;
            }
            if (chamberEntryWallCollider)
            {
                bool allInsideChamber = true;
                foreach (var h in heroes)
                {
                    if (!h || h.IsDown) continue;
                    if (h.transform.position.x < 227.0f) { allInsideChamber = false; break; }
                }
                chamberEntryWallCollider.enabled = Mode == LevelMode.OnFoot && allInsideChamber;
            }
            if (postFlightBackWallCollider)
            {
                bool allOnBridge = true;
                foreach (var h in heroes)
                {
                    if (!h || h.IsDown) continue;
                    if (h.transform.position.x < 634.0f) { allOnBridge = false; break; }
                }
                postFlightBackWallCollider.enabled = Mode == LevelMode.OnFoot && allOnBridge;
            }
        }

        public void IgnoreHeroToHeroCollisions()
        {
            if (heroes == null || heroes.Length < 2) return;
            for (int i = 0; i < heroes.Length; i++)
            {
                if (!heroes[i]) continue;
                var colsA = heroes[i].GetComponentsInChildren<Collider>(true);
                for (int j = i + 1; j < heroes.Length; j++)
                {
                    if (!heroes[j]) continue;
                    var colsB = heroes[j].GetComponentsInChildren<Collider>(true);
                    foreach (var ca in colsA)
                    {
                        if (!ca) continue;
                        foreach (var cb in colsB)
                            if (cb && ca != cb) Physics.IgnoreCollision(ca, cb, true);
                    }
                }
            }
        }

        ShootEmUpEnemy FindUpcomingCorridorBoss()
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (!e || !e.IsBoss || !e.Alive) continue;
                float bx = e.SpawnPos.x;
                if (bx >= FlightStartX - 15f && bx <= FlightEndX + 25f)
                    return e;
            }
            return null;
        }

        void ClearNonBossEnemiesForBossArena(float arenaCenterX)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (!e || e.IsBoss || !e.gameObject.activeSelf) continue;
                if (Mathf.Abs(e.transform.position.x - arenaCenterX) < 42f || Mathf.Abs(e.SpawnPos.x - arenaCenterX) < 42f)
                    e.gameObject.SetActive(false);
            }
            for (int i = ActiveProjectiles.Count - 1; i >= 0; i--)
            {
                var p = ActiveProjectiles[i];
                if (p && !p.fromPlayer) Destroy(p.gameObject);
            }
        }

        void TickFlightScroll(float dt)
        {
            // Checkpoint 2 entering Double-Front Defense Trench (X = 468)
            if (!midAirCheckpointSaved && ScrollX >= 468f && FlightEndX >= 600f)
            {
                midAirCheckpointSaved = true;
                CheckpointPos = new Vector3(470f, FlightBaseY, 0f);
                CheckpointMode = LevelMode.Flight;
                FlightStartX = 470f;
                SetNotice("Checkpoint aéreo activado · ¡Trinchera de Doble Frente hacia el Reactor!", 3.8f);
            }

            if (explosionHoldTimer > 0f)
                explosionHoldTimer = Mathf.Max(0f, explosionHoldTimer - dt);

            var corridorBoss = FindUpcomingCorridorBoss();
            if (corridorBoss != null)
            {
                // Lock camera STRICTLY at the dedicated Boss Arena X so the boss stays 100% framed in the viewport until defeated!
                float lockOffset = corridorBoss.kind == EnemyKind.DragonBoss ? 7.5f : 6.5f;
                float bossLockX = corridorBoss.SpawnPos.x - lockOffset;

                if (ScrollX >= bossLockX - 0.5f)
                {
                    ScrollX = Mathf.Min(bossLockX, ScrollX + config.scrollSpeed * dt);
                    if (!BossEncounterLocked || ActiveBoss != corridorBoss)
                    {
                        BossEncounterLocked = true;
                        ActiveBoss = corridorBoss;
                        BossAlertLeft = 3.6f;
                        corridorBoss.ForceActivateBoss();
                        ClearNonBossEnemiesForBossArena(bossLockX);

                        string alertMsg = corridorBoss.kind == EnemyKind.DragonBoss
                            ? "¡JEFE FINAL! DRAGÓN CYBER-FORTALEZA — ¡DERRÓTALO PARA LIBERAR LA FORTALEZA!"
                            : "¡ALERTA DE JEFE! REACTOR DE LA FORTALEZA — ¡DESTRUYE EL NÚCLEO PARA AVANZAR!";
                        SetNotice(alertMsg, 4.5f);
                    }
                    return; // Camera stays strictly locked on the Boss Arena until the Boss is defeated!
                }
            }

            if (BossEncounterLocked && (!ActiveBoss || !ActiveBoss.Alive))
            {
                BossEncounterLocked = false;
                ActiveBoss = null;
            }

            if (explosionHoldTimer <= 0f)
                ScrollX = Mathf.Min(FlightEndX, ScrollX + config.scrollSpeed * dt);

            if (ScrollX >= FlightEndX - 0.2f && corridorBoss == null && explosionHoldTimer <= 0f)
            {
                var gate = ModeGates.FirstOrDefault(g => g && g.kind == ModeGateKind.LandingZone && Mathf.Abs(g.transform.position.x - FlightEndX) < 18f);
                if (gate)
                    BeginTransitionToFoot(gate.transform.position, gate.setsCheckpoint);
                else if (FlightEndX >= 800f)
                    RequestVictorySequence();
                else
                    BeginTransitionToFoot(new Vector3(FlightEndX, 0.05f, 0f), true);
            }
        }

        public void OnFortressCoreDestroyed(Vector3 corePos)
        {
            BattleSoundManager.Play(BattleSfx.ReactorExplotion, 1.0f, 0.02f, 0.2f);
            BossEncounterLocked = false;
            ActiveBoss = null;
            BossAlertLeft = 0f;
            explosionHoldTimer = 2.75f;
            SetNotice("¡NÚCLEO DESTRUIDO! Sobrecarga del reactor — avanza al puente final", 3.6f);
            ShootEmUpCoreExplosion.Spawn(corePos, 7.2f, new Color(1.0f, 0.30f, 0.50f), 2.65f, () =>
            {
                explosionHoldTimer = 0f;
            });
        }

        public void OnDragonBossDefeated(Vector3 dragonPos)
        {
            BattleSoundManager.StopSfx(
                BattleSfx.FlappingWingsDragon,
                BattleSfx.DragonFire,
                BattleSfx.DragonSound1,
                BattleSfx.DragonSound2);
            BossEncounterLocked = false;
            ActiveBoss = null;
            BossAlertLeft = 0f;
            explosionHoldTimer = 3.2f;
            SetNotice("¡DRAGÓN CYBER-FORTALEZA DERROTADO!", 4.5f);
            ShootEmUpCoreExplosion.Spawn(dragonPos, 9.2f, new Color(1.0f, 0.58f, 0.15f), 3.0f, () =>
            {
                explosionHoldTimer = 0f;
                RequestVictorySequence();
            });
        }

        public void RequestVictorySequence()
        {
            if (Mode == LevelMode.Victory || victoryDialoguePending) return;
            victoryDialoguePending = true;
            if (!automatedTestOverride)
            {
                ShootEmUpIntroDialogue.StartVictory(() =>
                {
                    victoryDialoguePending = false;
                    TriggerVictory();
                });
            }
            else
            {
                victoryDialoguePending = false;
                TriggerVictory();
            }
        }

        public void NotifyRearAmbush()
        {
            if (Time.time - lastRearAlertAt < 5.5f) return;
            lastRearAlertAt = Time.time;
            SetNotice("¡ALERTA RETAGUARDIA! Enemigos atacando por detrás — gira 180°/360°", 3.6f);
        }

        float lastGateHintAt = -10f;
        void CheckChamberGate()
        {
            if (!chamberGate || !chamberGate.gameObject.activeSelf)
            {
                RemainingChamberEnemies = 0;
                ChamberGateHint = "";
                return;
            }

            int p1 = 0, p2 = 0, p3 = 0;
            foreach (var e in Enemies)
            {
                if (!e || !e.Alive || !e.inClosedChamber) continue;
                float ex = e.SpawnPos.x;
                if (ex < 225f || ex > 318f) continue; // Ignore bridge turrets outside the closed chamber!
                float y = e.transform.position.y;
                if (y < 2.8f) p1++;
                else if (y < 6.4f) p2++;
                else p3++;
            }

            RemainingChamberEnemies = p1 + p2 + p3;
            if (RemainingChamberEnemies <= 0)
            {
                chamberGate.gameObject.SetActive(false);
                ChamberGateHint = "";
                BattleSoundManager.Play(BattleSfx.DoorOpen, 0.92f);
                SetNotice("¡COMPUERTA ABIERTA! Avanza al Punto de Vuelo 02", 5.0f);
                return;
            }

            var floors = new List<string>(3);
            if (p1 > 0) floors.Add($"Piso 1 ({p1})");
            if (p2 > 0) floors.Add($"Piso 2 ({p2})");
            if (p3 > 0) floors.Add($"Piso 3 ({p3})");
            ChamberGateHint = $"COMPUERTA CERRADA · Elimina {RemainingChamberEnemies} enemigo{(RemainingChamberEnemies == 1 ? "" : "s")}: {string.Join(" · ", floors)} (usa escaleras W/S)";

            if (Time.time - lastGateHintAt >= 2.2f)
            {
                foreach (var h in heroes)
                {
                    if (!h || h.IsDown) continue;
                    if (Mathf.Abs(h.transform.position.x - chamberGate.position.x) < 5.0f)
                    {
                        lastGateHintAt = Time.time;
                        SetNotice(ChamberGateHint, 3.2f);
                        break;
                    }
                }
            }
        }

        public void BeginTransitionToFlight(float startX, float endX, float baseY)
        {
            if (Mode == LevelMode.Flight || Mode == LevelMode.TransitionToFlight) return;
            BossEncounterLocked = false;
            ActiveBoss = null;
            BossAlertLeft = 0f;
            FlightStartX = startX;
            FlightEndX = endX;
            FlightBaseY = baseY;
            ScrollX = startX;
            transitionTarget = LevelMode.Flight;
            transitionTimer = config.modeTransitionDuration;
            Mode = LevelMode.TransitionToFlight;
            BattleSoundManager.Play(BattleSfx.RisingToFly, 0.92f);
            foreach (var h in heroes)
                if (h) h.PrepareTransition();
            SetNotice("¡Activando vuelo 360°! Propulsores y alas listos...", config.modeTransitionDuration + 0.3f);
        }

        public void BeginTransitionToFoot(Vector3 landingPoint, bool saveCheckpoint)
        {
            if (Mode == LevelMode.OnFoot || Mode == LevelMode.TransitionToFoot) return;
            BossEncounterLocked = false;
            ActiveBoss = null;
            BossAlertLeft = 0f;
            transitionAnchor = landingPoint;
            transitionTarget = LevelMode.OnFoot;
            transitionTimer = config.modeTransitionDuration;
            Mode = LevelMode.TransitionToFoot;
            BattleSoundManager.Play(BattleSfx.LandingFly, 0.92f);
            if (chamberEntryWallCollider) chamberEntryWallCollider.enabled = false;
            if (saveCheckpoint)
            {
                CheckpointPos = new Vector3(landingPoint.x + 2.2f, landingPoint.y + 0.1f, 0f);
                CheckpointMode = LevelMode.OnFoot;
            }
            foreach (var h in heroes)
                if (h) h.PrepareTransition();
            SetNotice("Aterrizando en zona segura · Checkpoint activado", 3.5f);
        }

        public void TriggerVictory()
        {
            if (Mode == LevelMode.Victory) return;
            Mode = LevelMode.Victory;
            foreach (var h in heroes)
            {
                if (!h) continue;
                h.SetFlightMode(false);
                h.RestoreFullHealth();
            }
            SetNotice("¡NIVEL 3 COMPLETADO! Fortaleza Sci-Fi liberada", 10f);
        }

        public bool RequestCombinedAbility(int heroIndex, bool localSinglePlayerShortcut = false)
        {
            if (ComboActive || ComboCooldownLeft > 0f)
            {
                SetNotice($"Habilidad combinada en recuperación ({ComboCooldownLeft:F0}s)", 1.8f);
                return false;
            }

            if (heroes.Any(h => !h || h.IsDown))
            {
                SetNotice("Ambos héroes deben estar activos para la habilidad combinada", 2.2f);
                return false;
            }

            if (localSinglePlayerShortcut || (comboRequester >= 0 && comboRequester != heroIndex && Time.time - comboPendingAt <= config.comboRequestWindow))
            {
                comboRequester = -1;
                ComboActiveLeft = config.comboDuration;
                ComboCooldownLeft = config.comboCooldown;
                BattleSoundManager.Play(BattleSfx.ShieldEnergyActive, 0.92f);
                foreach (var h in heroes)
                    if (h) h.GrantInvulnerability(1.2f);
                SetNotice("¡HABILIDAD COMBINADA ACTIVA! Sobrecarga cooperativa (5 s)", 4.5f);
                return true;
            }

            comboRequester = heroIndex;
            comboPendingAt = Time.time;
            SetNotice("Solicitud de habilidad combinada — esperando compañero (2 s)...", 2.1f);
            return false;
        }

        public bool CollectHealth(ShootEmUpHero collector)
        {
            if (!collector || collector.IsDown) return false;

            // Health potions ONLY heal the hero who picks them up (never revive a downed partner!).
            if (collector.health < config.maxHealth)
            {
                collector.Heal(config.healAmount);
                SetNotice($"¡{collector.DisplayName} recuperó +{config.healAmount} HP ({collector.health}/{config.maxHealth})!", 2.2f);
                return true;
            }

            // Even at 100/100 HP, collect the potion cleanly with a score/armor bonus so it never stays stuck!
            AddScore(150);
            collector.GrantInvulnerability(2.0f);
            if (collector.IsValkyrie && collector.armor < config.maxValkyrieArmor)
            {
                collector.AddArmor(15);
                SetNotice("¡Poción recogida! Salud al máximo · +15 armadura y +150 pts", 2.4f);
            }
            else
            {
                SetNotice("¡Poción recogida! Salud al máximo · +150 pts", 2.4f);
            }
            return true;
        }

        public bool CollectExtraLife(string uniqueId, ShootEmUpHero collector = null, string customNotice = null)
        {
            if (collectedExtraLives.Contains(uniqueId)) return false;
            collectedExtraLives.Add(uniqueId);
            var target = collector ? collector : (heroes != null && heroes.Length > 0 ? heroes[Mathf.Clamp(ActiveLocalHero, 0, heroes.Length - 1)] : null);
            if (target && target.lives < config.maxTeamLives)
            {
                target.lives++;
                SyncTotalLives();
                SetNotice(string.IsNullOrEmpty(customNotice) ? $"¡Vida extra para {target.DisplayName}! ({target.lives} vidas)" : customNotice, 2.8f);
            }
            else
            {
                AddScore(500);
                foreach (var h in heroes)
                    if (h && !h.IsDown) h.Heal(35);
                SetNotice("¡Vidas al máximo! +500 pts y +35 HP al equipo", 2.8f);
            }
            return true;
        }

        void SyncTotalLives()
        {
            int sum = 0;
            if (heroes != null)
                for (int i = 0; i < heroes.Length; i++)
                    if (heroes[i]) sum += Mathf.Max(0, heroes[i].lives);
            TeamLives = sum;
        }

        public void AddStar()
        {
            Stars++;
            Score += 100;
            if (Stars % 100 == 0 && heroes != null)
            {
                for (int i = 0; i < heroes.Length; i++)
                    if (heroes[i] && heroes[i].lives < config.maxTeamLives) heroes[i].lives++;
                SyncTotalLives();
                SetNotice("¡100 estrellas! +1 vida para cada jugador", 3f);
            }
        }

        public void AddScore(int points) => Score += points;

        public bool TryReviveHeroWithLife(int heroId)
        {
            if (Mode == LevelMode.Defeat || Mode == LevelMode.Victory || defeatResetTimer > 0f)
                return false;
            if (heroes == null || heroId < 0 || heroId >= heroes.Length) return false;
            var h = heroes[heroId];
            if (!h || !h.IsDown || h.lives <= 0) return false;

            h.lives = Mathf.Max(0, h.lives - 1);
            SyncTotalLives();
            var partner = heroes[1 - heroId];
            bool flying = Mode == LevelMode.Flight;
            Vector3 anchor;
            if (flying)
            {
                bool inView = h.transform.position.x >= ScrollX - config.viewportHalfWidth
                           && h.transform.position.x <= ScrollX + config.viewportHalfWidth;
                anchor = inView
                    ? h.transform.position
                    : ((partner && !partner.IsDown) ? partner.transform.position : new Vector3(ScrollX - 2f, FlightBaseY, 0f));
            }
            else
            {
                anchor = h.transform.position.y > -2f
                    ? h.transform.position
                    : ((partner && !partner.IsDown) ? partner.transform.position : CheckpointPos);
            }
            Vector3 revivePos = flying
                ? FindSafeFlightPos(anchor)
                : FindSafeRevivePos(anchor);

            h.ReviveAt(revivePos, config.maxHealth, config.respawnProtectionSeconds, flying);
            BattleSoundManager.Play(BattleSfx.RessurectionPlayer, 0.95f);
            IgnoreHeroToHeroCollisions();
            SetNotice($"{h.DisplayName} revivió con T · Vidas restantes: {h.lives}", 3f);
            return true;
        }

        public bool ConsumeLifeOnPitfall(ShootEmUpHero h)
        {
            if (Mode != LevelMode.OnFoot || !h || h.lives <= 0) return false;
            h.lives = Mathf.Max(0, h.lives - 1);
            SyncTotalLives();
            Vector3 cp = CheckpointPos + new Vector3(h.IsAnimal ? -1.0f : 1.0f, 0.25f, 0f);
            Vector3 safePos = new Vector3(cp.x, Mathf.Max(0.25f, cp.y), 0f);
            h.ReviveAt(safePos, config.maxHealth, config.respawnProtectionSeconds, false);
            IgnoreHeroToHeroCollisions();
            SetNotice($"¡{h.DisplayName} cayó al vacío! -1 vida · Vidas restantes: {h.lives}", 3.0f);
            return true;
        }

        void HandleTeamDefeat()
        {
            if (defeatResetTimer > 0f || Mode == LevelMode.Defeat) return;
            foreach (var p in FindObjectsByType<ShootEmUpProjectile>(FindObjectsInactive.Include))
                Destroy(p.gameObject);

            bool anyHasLife = false;
            if (heroes != null)
            {
                for (int i = 0; i < heroes.Length; i++)
                {
                    if (heroes[i] && heroes[i].lives > 0)
                    {
                        heroes[i].lives = Mathf.Max(0, heroes[i].lives - 1);
                        anyHasLife = true;
                    }
                }
            }
            SyncTotalLives();

            if (anyHasLife)
            {
                SetNotice("Ambos cayeron · Reapareciendo en checkpoint...", 2.2f);
                defeatResetTimer = 2.15f;
            }
            else
            {
                Mode = LevelMode.Defeat;
                SetNotice("DERROTA · Sin vidas restantes — Pulsa R para reiniciar el nivel", 20f);
            }
        }

        public void RespawnAtCheckpoint()
        {
            defeatResetTimer = 0f;
            explosionHoldTimer = 0f;
            victoryDialoguePending = false;
            BossEncounterLocked = false;
            ActiveBoss = null;
            BossAlertLeft = 0f;
            Mode = CheckpointMode;
            if (Mode == LevelMode.Flight) ScrollX = FlightStartX;

            for (int i = 0; i < heroes.Length; i++)
            {
                var h = heroes[i];
                if (!h) continue;
                Vector3 spawn = CheckpointPos + new Vector3(i == 0 ? -1.2f : 1.2f, 0.15f, 0f);
                h.ReviveAt(spawn, config.maxHealth, config.respawnProtectionSeconds, Mode == LevelMode.Flight);
            }
            IgnoreHeroToHeroCollisions();

            foreach (var p in FindObjectsByType<ShootEmUpProjectile>(FindObjectsInactive.Include))
                Destroy(p.gameObject);

            foreach (var e in Enemies)
                if (e && e.transform.position.x >= CheckpointPos.x - 10f) e.ResetEnemy();

            foreach (var pk in Pickups)
                if (pk && pk.transform.position.x >= CheckpointPos.x - 10f && !collectedExtraLives.Contains(pk.uniqueId))
                    pk.ResetPickup();

            // Re-arm any flight/exit portals ahead of the checkpoint so dying after a portal never soft-locks re-entry!
            foreach (var g in ModeGates)
                if (g && g.transform.position.x >= CheckpointPos.x - 2f)
                    g.ResetGate();

            if (chamberGate && CheckpointPos.x < chamberGate.position.x)
                chamberGate.gameObject.SetActive(true);

            SetNotice("Reiniciado desde el último checkpoint", 3f);
        }

        public void RestartFromBeginning()
        {
            if (heroes != null)
                for (int i = 0; i < heroes.Length; i++)
                    if (heroes[i]) heroes[i].lives = config.initialTeamLives;
            SyncTotalLives();
            Stars = 0;
            Score = 0;
            collectedExtraLives.Clear();
            midAirCheckpointSaved = false;
            ComboActiveLeft = 0f;
            ComboCooldownLeft = 0f;
            CheckpointPos = new Vector3(3f, 0.2f, 0f);
            CheckpointMode = LevelMode.OnFoot;
            foreach (var g in ModeGates) if (g) g.ResetGate();
            RespawnAtCheckpoint();
        }

        public void JumpToSection(int sectionIndex)
        {
            if (externalClientMode) return;
            defeatResetTimer = 0f;
            explosionHoldTimer = 0f;
            victoryDialoguePending = false;
            BossEncounterLocked = false;
            ActiveBoss = null;
            BossAlertLeft = 0f;

            foreach (var p in FindObjectsByType<ShootEmUpProjectile>(FindObjectsInactive.Include))
                Destroy(p.gameObject);
            foreach (var g in ModeGates)
                if (g) g.ResetGate();

            if (sectionIndex == 0)
            {
                CheckpointPos = new Vector3(3f, 0.2f, 0f);
                CheckpointMode = LevelMode.OnFoot;
                RespawnAtCheckpoint();
            }
            else if (sectionIndex == 1)
            {
                Mode = LevelMode.OnFoot;
                BeginTransitionToFlight(48f, 228f, 5.4f);
            }
            else if (sectionIndex == 2)
            {
                CheckpointPos = new Vector3(233f, 0.2f, 0f);
                CheckpointMode = LevelMode.OnFoot;
                RespawnAtCheckpoint();
            }
            else if (sectionIndex == 3)
            {
                Mode = LevelMode.OnFoot;
                BeginTransitionToFlight(320f, 634f, 5.4f);
            }
            else if (sectionIndex == 4)
            {
                Mode = LevelMode.OnFoot;
                BeginTransitionToFlight(470f, 634f, 5.4f);
            }
            else if (sectionIndex == 5)
            {
                Mode = LevelMode.OnFoot;
                BeginTransitionToFlight(580f, 634f, 5.4f);
            }
            else if (sectionIndex == 6)
            {
                CheckpointPos = new Vector3(640f, 0.2f, 0f);
                CheckpointMode = LevelMode.OnFoot;
                RespawnAtCheckpoint();
            }
            else if (sectionIndex == 7)
            {
                Mode = LevelMode.OnFoot;
                BeginTransitionToFlight(720f, 836f, 5.6f);
            }
        }

        Vector3 FindSafeFlightPos(Vector3 near)
        {
            Vector3 clamped = ClampToFlightViewport(near);
            Vector3[] candidates =
            {
                clamped,
                ClampToFlightViewport(new Vector3(ScrollX - 1.5f, FlightBaseY + 1.0f, 0f)),
                ClampToFlightViewport(new Vector3(ScrollX + 1.5f, FlightBaseY + 1.2f, 0f)),
                ClampToFlightViewport(new Vector3(ScrollX, FlightBaseY + 2.2f, 0f)),
                ClampToFlightViewport(new Vector3(ScrollX - 2.5f, FlightBaseY + 2.2f, 0f)),
                ClampToFlightViewport(new Vector3(ScrollX + 2.5f, FlightBaseY, 0f))
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 c = candidates[i];
                var hits = Physics.OverlapCapsule(c + Vector3.up * 0.45f, c + Vector3.up * 1.45f, 0.48f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int h = 0; h < hits.Length; h++)
                {
                    if (!hits[h]) continue;
                    if (hits[h].GetComponentInParent<ShootEmUpHero>() || hits[h].GetComponentInParent<ShootEmUpEnemy>()) continue;
                    blocked = true;
                    break;
                }
                if (!blocked) return c;
            }
            return ClampToFlightViewport(new Vector3(ScrollX, FlightBaseY + 1.2f, 0f));
        }

        Vector3 FindSafeRevivePos(Vector3 near)
        {
            if (Mode == LevelMode.Flight)
                return ClampToFlightViewport(near);
            Vector3 probe = new Vector3(near.x, near.y + 2.2f, 0f);
            var hits = Physics.RaycastAll(probe, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (!hit.collider || hit.collider.GetComponentInParent<ShootEmUpHero>() || hit.collider.GetComponentInParent<ShootEmUpEnemy>())
                    continue;
                return new Vector3(near.x, hit.point.y + 0.08f, 0f);
            }
            return new Vector3(near.x, Mathf.Max(0.2f, near.y + 0.1f), 0f);
        }

        public Vector3 ClampToFlightViewport(Vector3 pos)
        {
            float minX = ScrollX - config.viewportHalfWidth + 1.0f;
            float maxX = ScrollX + config.viewportHalfWidth - 1.2f;
            float minY = FlightBaseY - config.viewportHalfHeight + 0.8f;
            float maxY = FlightBaseY + config.viewportHalfHeight - 0.8f;
            pos.x = Mathf.Clamp(pos.x, minX, maxX);
            pos.y = Mathf.Clamp(pos.y, minY, maxY);
            pos.z = 0f;
            return pos;
        }

        public void SetNotice(string msg, float duration = 3f)
        {
            Notice = msg;
            noticeUntil = Time.time + duration;
        }
    }
}
