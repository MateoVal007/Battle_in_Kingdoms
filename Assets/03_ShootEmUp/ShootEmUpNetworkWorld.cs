using Fusion;
using Kingdoms.Menu;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public struct N3HeroState : INetworkStruct
    {
        public Vector3 Position;
        public float Facing, AimAngleDeg, MoveSpeed, GlideEnergy, ChargeProgress, AttackAge, Recovery;
        public int Health, Armor, Lives, AttackSerial;
        public NetworkBool Flying, Climbing, Crouching, Gliding, Airborne, Charged;
    }

    public struct N3EnemyState : INetworkStruct
    {
        public Vector3 Position;
        public int Health;
        public NetworkBool Active, Frozen, WindingUp;
    }

    public struct N3PickupState : INetworkStruct
    {
        public NetworkBool Available;
    }

    public struct N3ShotState : INetworkStruct
    {
        public Vector3 Position;
        public Vector2 Velocity;
        public int StyleId;
        public NetworkBool Active, Piercing;
    }

    // Host-authoritative Photon Fusion world synchronizer for Level 3 (deterministic indices, bosses, pickups & projectiles!).
    public sealed class ShootEmUpNetworkWorld : NetworkBehaviour
    {
        [Networked] public PlayerRef HostPlayer { get; set; }
        [Networked] public int HostHeroSlot { get; set; }
        [Networked, Capacity(2)] public NetworkArray<N3HeroState> Heroes => default;
        [Networked, Capacity(192)] public NetworkArray<N3EnemyState> Enemies => default;
        [Networked, Capacity(160)] public NetworkArray<N3PickupState> Pickups => default;
        [Networked, Capacity(48)] public NetworkArray<N3ShotState> Shots => default;

        [Networked] public int ModeInt { get; set; }
        [Networked] public float ScrollX { get; set; }
        [Networked] public float FlightBaseY { get; set; }
        [Networked] public int TeamLives { get; set; }
        [Networked] public int Stars { get; set; }
        [Networked] public int Score { get; set; }
        [Networked] public float ComboActiveLeft { get; set; }
        [Networked] public float ComboCooldownLeft { get; set; }
        [Networked] public NetworkBool ChamberGateActive { get; set; }
        [Networked] public int ActiveBossIndex { get; set; }
        [Networked] public float BossAlertLeft { get; set; }
        [Networked] public NetworkString<_128> Notice { get; set; }

        ShootEmUpManager mgr;
        readonly ShootEmUpProjectile[] remoteShots = new ShootEmUpProjectile[48];

        public override void Spawned()
        {
            mgr = ShootEmUpManager.Instance;
            if (!mgr) return;

            // Guarantee deterministic world-coordinate sorting BEFORE ANY network snapshot is read or written!
            mgr.EnsureSceneListsPopulated();

            if (HasStateAuthority)
            {
                HostPlayer = Runner.LocalPlayer;
                HostHeroSlot = BattleMatchConfig.LaunchedFromMenu ? Mathf.Clamp(BattleMatchConfig.HostHeroSlot, 0, 1) : 0;
                ActiveBossIndex = -1;
                mgr.externalHostSimulation = true;
                mgr.externalClientMode = false;
                mgr.ActiveLocalHero = HostHeroSlot;
            }
            else
            {
                mgr.externalHostSimulation = false;
                mgr.externalClientMode = true;
                mgr.ActiveLocalHero = 1 - Mathf.Clamp(HostHeroSlot, 0, 1);
            }
            Debug.Log($"NIVEL3_NETWORLD_SPAWNED authority={HasStateAuthority} activeHero={mgr.ActiveLocalHero} enemies={mgr.Enemies.Count} pickups={mgr.Pickups.Count}");
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            for (int i = 0; i < remoteShots.Length; i++)
            {
                if (remoteShots[i]) Destroy(remoteShots[i].gameObject);
                remoteShots[i] = null;
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !mgr) return;

            int playerCount = 0;
            PlayerRef client = default;
            foreach (var p in Runner.ActivePlayers)
            {
                playerCount++;
                if (p != HostPlayer) client = p;
            }

            if (playerCount == 2)
            {
                Runner.TryGetInputForPlayer(HostPlayer, out ShootEmUpCommand hostCmd);
                Runner.TryGetInputForPlayer(client, out ShootEmUpCommand clientCmd);
                // Route Host & Client inputs according to the exact character split chosen in the Lobby!
                ShootEmUpCommand animalCmd = HostHeroSlot == 0 ? hostCmd : clientCmd;
                ShootEmUpCommand valkCmd = HostHeroSlot == 0 ? clientCmd : hostCmd;
                mgr.StepOnlineAuthoritative(Runner.DeltaTime, animalCmd, valkCmd);
            }

            for (int i = 0; i < 2 && i < mgr.heroes.Length; i++)
            {
                var h = mgr.heroes[i];
                if (!h) continue;
                Heroes.Set(i, new N3HeroState
                {
                    Position = h.transform.position,
                    Facing = h.Facing,
                    AimAngleDeg = h.AimAngleDeg,
                    MoveSpeed = h.MoveSpeed,
                    GlideEnergy = h.GlideEnergy,
                    ChargeProgress = h.ChargeProgress,
                    AttackAge = h.AttackAge,
                    Recovery = Mathf.Max(0f, h.ImmuneUntil - Time.time),
                    Health = h.health,
                    Armor = h.armor,
                    Lives = h.lives,
                    AttackSerial = h.AttackSerial,
                    Flying = h.IsFlying,
                    Climbing = h.IsClimbing,
                    Crouching = h.IsCrouching,
                    Gliding = h.IsGliding,
                    Airborne = h.Airborne,
                    Charged = h.LastAttackWasCharged
                });
            }

            int ec = Mathf.Min(192, mgr.Enemies.Count);
            for (int i = 0; i < ec; i++)
            {
                var e = mgr.Enemies[i];
                if (!e) continue;
                Enemies.Set(i, new N3EnemyState
                {
                    Position = e.transform.position,
                    Health = e.Health,
                    Active = e.gameObject.activeSelf && !e.IsAmbushHidden,
                    Frozen = e.IsFrozen,
                    WindingUp = e.IsWindingUp
                });
            }

            int pc = Mathf.Min(160, mgr.Pickups.Count);
            for (int i = 0; i < pc; i++)
            {
                var p = mgr.Pickups[i];
                if (!p) continue;
                Pickups.Set(i, new N3PickupState { Available = p.Available });
            }

            // Replicate all active projectiles cleanly!
            for (int i = mgr.ActiveProjectiles.Count - 1; i >= 0; i--)
                if (!mgr.ActiveProjectiles[i]) mgr.ActiveProjectiles.RemoveAt(i);

            for (int i = 0; i < 48; i++)
            {
                var p = i < mgr.ActiveProjectiles.Count ? mgr.ActiveProjectiles[i] : null;
                Shots.Set(i, p ? new N3ShotState
                {
                    Active = true,
                    Position = p.transform.position,
                    Velocity = p.velocity,
                    StyleId = p.styleId,
                    Piercing = p.piercing
                } : default);
            }

            ModeInt = (int)mgr.Mode;
            ScrollX = mgr.ScrollX;
            FlightBaseY = mgr.FlightBaseY;
            TeamLives = mgr.TeamLives;
            Stars = mgr.Stars;
            Score = mgr.Score;
            ComboActiveLeft = mgr.ComboActiveLeft;
            ComboCooldownLeft = mgr.ComboCooldownLeft;
            ChamberGateActive = mgr.chamberGate && mgr.chamberGate.gameObject.activeSelf;
            ActiveBossIndex = mgr.ActiveBossIndex;
            BossAlertLeft = mgr.BossAlertLeft;
            Notice = mgr.Notice ?? "";
        }

        public override void Render()
        {
            if (HasStateAuthority || !mgr) return;
            mgr.EnsureSceneListsPopulated();

            mgr.ApplyNetworkSnapshot(
                (LevelMode)ModeInt, ScrollX, FlightBaseY,
                TeamLives, Stars, Score, ComboActiveLeft, ComboCooldownLeft,
                ChamberGateActive, ActiveBossIndex, BossAlertLeft, Notice.ToString()
            );

            for (int i = 0; i < 2 && i < mgr.heroes.Length; i++)
            {
                var s = Heroes[i];
                var h = mgr.heroes[i];
                if (!h) continue;
                h.ApplyRemoteState(
                    s.Position, s.Facing, s.AimAngleDeg, s.Health, s.Armor, s.Lives, s.MoveSpeed,
                    s.GlideEnergy, s.ChargeProgress, s.AttackSerial, s.AttackAge, s.Recovery,
                    s.Flying, s.Climbing, s.Crouching, s.Gliding, s.Airborne, s.Charged
                );
            }

            int ec = Mathf.Min(192, mgr.Enemies.Count);
            for (int i = 0; i < ec; i++)
            {
                var e = mgr.Enemies[i];
                if (!e) continue;
                var s = Enemies[i];
                e.ApplyNetworkState(s.Position, s.Health, s.Active, s.Frozen, s.WindingUp);
            }

            int pc = Mathf.Min(160, mgr.Pickups.Count);
            for (int i = 0; i < pc; i++)
            {
                var p = mgr.Pickups[i];
                if (!p) continue;
                p.ApplyNetworkState(Pickups[i].Available);
            }

            float shotLerp = 1f - Mathf.Exp(-28f * Time.deltaTime);
            for (int i = 0; i < 48; i++)
            {
                var s = Shots[i];
                if (!s.Active)
                {
                    if (remoteShots[i]) Destroy(remoteShots[i].gameObject);
                    remoteShots[i] = null;
                    continue;
                }
                if (remoteShots[i] && (remoteShots[i].styleId != s.StyleId || remoteShots[i].piercing != s.Piercing))
                {
                    Destroy(remoteShots[i].gameObject);
                    remoteShots[i] = null;
                }
                bool created = false;
                if (!remoteShots[i])
                {
                    remoteShots[i] = ShootEmUpProjectile.SpawnVisualOnly(s.Position, s.Velocity, s.StyleId, s.Piercing, mgr);
                    created = true;
                }

                if (created || Vector3.Distance(remoteShots[i].transform.position, s.Position) > 4.5f)
                    remoteShots[i].transform.position = s.Position;
                else
                    remoteShots[i].transform.position = Vector3.Lerp(remoteShots[i].transform.position, s.Position, shotLerp);

                float ang = Mathf.Atan2(s.Velocity.y, s.Velocity.x) * Mathf.Rad2Deg;
                remoteShots[i].transform.rotation = Quaternion.Euler(0f, 0f, ang);
            }
        }
    }
}
