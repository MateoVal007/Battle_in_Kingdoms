using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public enum EnemyKind
    {
        GroundBeatEmUp,
        ChamberSerpent,
        FortressTurret,
        SkyDrone,
        SkyGunner,
        FortressCore,
        DragonBoss
    }

    public sealed class ShootEmUpEnemy : MonoBehaviour
    {
        public EnemyKind kind = EnemyKind.GroundBeatEmUp;
        public string visualResource = "VillageEnemy1Visual";
        public int maxHealth = 50;
        public int damage = 14;
        public float moveSpeed = 3.2f;
        public float fireInterval = 2.0f;
        public float windupDuration = 0.55f;
        public float detectionRange = 16f;
        public float patrolRadius = 3.2f;
        public bool inClosedChamber;
        public bool attackFromBehind; // Forgotten Worlds rear ambush: swoops in from LEFT side behind players!
        public float waveAmplitude = 1.6f;
        public float waveFrequency = 2.4f;

        public Transform barrelPivot;
        public Transform dragonLeftWing;
        public Transform dragonRightWing;
        public Transform dragonJaw;
        public Transform[] dragonTail;

        public int Health { get; private set; }
        public bool Alive => Health > 0;
        public bool IsBoss => kind == EnemyKind.FortressCore || kind == EnemyKind.DragonBoss;
        public bool IsFrozen => Alive && !IsBoss && Time.time < frozenUntil;
        public bool IsWindingUp => windingUp;
        public bool IsAmbushHidden => attackFromBehind && !activated;
        public bool CanBeHit => Alive && gameObject.activeSelf && !IsAmbushHidden;
        public Vector3 SpawnPos => hasSpawnPos ? spawnPos : transform.position;
        public Vector3 Center => transform.position + (IsAerialOrTurret ? Vector3.zero : Vector3.up * 0.95f);

        bool IsAerialOrTurret => kind == EnemyKind.FortressTurret || kind == EnemyKind.SkyDrone || kind == EnemyKind.SkyGunner || kind == EnemyKind.FortressCore || kind == EnemyKind.DragonBoss;

        Vector3 spawnPos;
        bool hasSpawnPos;
        float frozenUntil;
        float nextActionAt;
        float windupEndAt;
        bool windingUp;
        Vector2 lockedAimDir = Vector2.left;
        float patrolDir = -1f;
        float hitFlashUntil;
        float activeTime;
        bool activated;
        float rearExitX;

        ShootEmUpManager manager;
        MaterialPropertyBlock tintBlock;
        Renderer[] renderers;
        GameObject spawnedVisual;
        bool hasAerialToadVisual;
        bool hasMachineSerpentVisual;
        ShootEmUpToadBurnEffect toadBurnEffect;
        ArcadeFireBurnDeath groundFireBurn;
        ShootEmUpDragonVFX dragonVfx;
        Animator groundAnim;
        string groundAnimState;
        float attackAnimUntil;
        float shootAnimUntil;
        float hitAnimUntil;
        float nextHitAnimAt;
        float deathFinishAt;
        bool dyingVisual;
        bool queuedRangedGroundShot;
        float lastPosX;
        bool isMovingGround;
        float toadFacingDir = -1f;

        void Awake()
        {
            spawnPos = transform.position;
            hasSpawnPos = true;
            Health = maxHealth;
            // Only enemies physically inside the closed chamber (X = 225..318) may lock the chamber exit gate!
            if (spawnPos.x < 225f || spawnPos.x > 318f)
                inClosedChamber = false;
        }

        void Start()
        {
            manager = ShootEmUpManager.Instance;
            if (!hasSpawnPos)
            {
                spawnPos = transform.position;
                hasSpawnPos = true;
            }
            lastPosX = spawnPos.x;
            tintBlock = new MaterialPropertyBlock();

            if (kind == EnemyKind.DragonBoss)
            {
                // Replace legacy primitive Dragon Boss with the rigged, animated 3D BossDragon + Inferno/Molten shaders!
                var dragonPrefab = Resources.Load<GameObject>("BossDragonVisual");
                if (dragonPrefab)
                {
                    for (int i = 0; i < transform.childCount; i++)
                    {
                        var ch = transform.GetChild(i);
                        if (ch && ch.name != "AuraLuzDragon") ch.gameObject.SetActive(false);
                    }
                    foreach (var r in GetComponents<Renderer>()) r.enabled = false;

                    spawnedVisual = Instantiate(dragonPrefab, transform, false);
                    spawnedVisual.transform.localPosition = Vector3.zero;
                    spawnedVisual.transform.localRotation = Quaternion.identity;
                    dragonVfx = spawnedVisual.GetComponent<ShootEmUpDragonVFX>();
                    if (dragonVfx) dragonJaw = dragonVfx.JawTransform;
                }

                transform.localScale = Vector3.one * (dragonVfx ? 1.0f : 1.24f);
                if (!transform.Find("AuraLuzDragon"))
                {
                    var lgo = new GameObject("AuraLuzDragon");
                    lgo.transform.SetParent(transform, false);
                    lgo.transform.localPosition = new Vector3(-0.6f, 0.3f, -1.6f);
                    var pl = lgo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = new Color(1.0f, 0.42f, 0.12f);
                    pl.range = 14f;
                    pl.intensity = 4.2f;
                    pl.shadows = LightShadows.None;
                }
            }

            if (kind == EnemyKind.GroundBeatEmUp && !string.IsNullOrEmpty(visualResource))
            {
                var prefab = Resources.Load<GameObject>(visualResource);
                if (prefab)
                {
                    spawnedVisual = Instantiate(prefab, transform, false);
                    spawnedVisual.transform.localPosition = Vector3.zero;
                    foreach (var v in spawnedVisual.GetComponentsInChildren<VillageEnemyVisual>(true)) v.enabled = false;
                    foreach (var v in spawnedVisual.GetComponentsInChildren<EnemyBombVisual>(true)) v.enabled = false;
                    foreach (var v in spawnedVisual.GetComponentsInChildren<VillageDaggerVisual>(true)) v.enabled = false;
                    groundAnim = spawnedVisual.GetComponentInChildren<Animator>(true);
                    if (groundAnim) groundAnim.applyRootMotion = false;
                    groundFireBurn = gameObject.AddComponent<ArcadeFireBurnDeath>();
                    foreach (var r in GetComponents<Renderer>()) r.enabled = false;
                }
            }
            else if ((kind == EnemyKind.SkyGunner || kind == EnemyKind.SkyDrone)
                && !string.IsNullOrEmpty(visualResource)
                && visualResource.StartsWith("EnemyToad_"))
            {
                var prefab = Resources.Load<GameObject>(visualResource);
                if (prefab)
                {
                    // Hide legacy placeholder gunship/drone meshes so ONLY the rigged 3D Enemy Toad is shown!
                    for (int i = 0; i < transform.childCount; i++)
                        transform.GetChild(i).gameObject.SetActive(false);
                    foreach (var r in GetComponents<Renderer>()) r.enabled = false;

                    spawnedVisual = Instantiate(prefab, transform, false);
                    spawnedVisual.transform.localPosition = Vector3.zero;
                    float sc = kind == EnemyKind.SkyGunner ? 1.18f : 0.96f;
                    spawnedVisual.transform.localScale = Vector3.one * sc;
                    hasAerialToadVisual = true;
                    toadBurnEffect = gameObject.AddComponent<ShootEmUpToadBurnEffect>();
                    groundAnim = spawnedVisual.GetComponentInChildren<Animator>(true);
                    if (groundAnim)
                    {
                        groundAnim.applyRootMotion = false;
                        groundAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }
            }
            else if (kind == EnemyKind.ChamberSerpent)
            {
                var prefab = Resources.Load<GameObject>("EnemyMachineVisual");
                if (prefab)
                {
                    for (int i = 0; i < transform.childCount; i++)
                        transform.GetChild(i).gameObject.SetActive(false);
                    foreach (var r in GetComponents<Renderer>()) r.enabled = false;

                    spawnedVisual = Instantiate(prefab, transform, false);
                    spawnedVisual.transform.localPosition = new Vector3(0f, -0.50f, 0f);
                    spawnedVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    hasMachineSerpentVisual = true;
                    groundAnim = spawnedVisual.GetComponentInChildren<Animator>(true);
                    if (groundAnim)
                    {
                        groundAnim.applyRootMotion = false;
                        groundAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }
            }

            renderers = dragonVfx && spawnedVisual
                ? spawnedVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                : ((hasAerialToadVisual || hasMachineSerpentVisual) && spawnedVisual
                    ? spawnedVisual.GetComponentsInChildren<Renderer>(true)
                    : GetComponentsInChildren<Renderer>(true));
            IgnoreHeroBlocking();
            ResetEnemy();
        }

        bool ignoredHeroes;
        void IgnoreHeroBlocking()
        {
            var enemyCols = GetComponentsInChildren<Collider>(true);
            var heroes = FindObjectsByType<ShootEmUpHero>(FindObjectsSortMode.None);
            if (enemyCols.Length == 0 || heroes.Length == 0) return;
            foreach (var h in heroes)
            {
                if (!h) continue;
                var heroCols = h.GetComponentsInChildren<Collider>(true);
                foreach (var ec in enemyCols)
                    if (ec) foreach (var hc in heroCols)
                        if (hc && ec != hc) Physics.IgnoreCollision(ec, hc, true);
            }
            ignoredHeroes = true;
        }

        void SetRenderersVisible(bool visible)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (!r) continue;
                // Keep placeholder capsule renderer off on skinned ground enemies
                if (spawnedVisual && r.gameObject == gameObject) { r.enabled = false; continue; }
                r.enabled = visible;
            }
        }

        public void ResetEnemy()
        {
            Health = maxHealth;
            frozenUntil = 0f;
            windingUp = false;
            activated = false;
            activeTime = 0f;
            dragonPatternIndex = 0;
            attackAnimUntil = 0f;
            shootAnimUntil = 0f;
            hitAnimUntil = 0f;
            deathFinishAt = 0f;
            dyingVisual = false;
            toadBurnEffect?.RestoreOriginal();
            groundFireBurn?.Restore();
            dragonVfx?.ResetVisual();
            queuedRangedGroundShot = false;
            isMovingGround = false;
            groundAnimState = null;
            toadFacingDir = attackFromBehind ? 1f : -1f;
            transform.position = spawnPos;
            lastPosX = spawnPos.x;
            transform.localRotation = Quaternion.identity;
            if (hasAerialToadVisual && spawnedVisual)
                spawnedVisual.transform.localRotation = Quaternion.Euler(0f, toadFacingDir > 0f ? 90f : -90f, 0f);
            if (hasMachineSerpentVisual && spawnedVisual)
                spawnedVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            nextActionAt = Time.time + Random.Range(0.4f, fireInterval * 0.8f);
            gameObject.SetActive(true);
            // Rear-ambush pursuers stay completely invisible until they swoop cleanly in from the LEFT edge behind the heroes!
            SetRenderersVisible(!attackFromBehind);
            UpdateGroundAnimation();
            UpdateAerialToadAnimation();
            UpdateMachineSerpentAnimation();
            UpdateTint();
        }

        public void ForceActivateBoss()
        {
            if (!Alive) return;
            activated = true;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            nextActionAt = Mathf.Min(nextActionAt, Time.time + 0.9f);
        }

        void AnimateBossVisuals(float dt)
        {
            if (kind == EnemyKind.FortressCore)
            {
                if (barrelPivot) barrelPivot.Rotate(0f, 0f, (Health <= maxHealth / 2 ? 95f : 55f) * dt);
                return;
            }
            if (kind != EnemyKind.DragonBoss) return;

            bool enraged = Health <= maxHealth / 2;
            if (dragonVfx)
            {
                if (Alive && manager && manager.Mode == LevelMode.Flight && Mathf.Abs(transform.position.x - manager.ScrollX) < 28f)
                    dragonVfx.SyncState(windingUp, enraged, lockedAimDir, dt);
                return;
            }
            float t = activeTime > 0f ? activeTime : Time.time;

            // Flap huge articulated dragon wings
            float flap = Mathf.Sin(t * (enraged ? 9.5f : 6.8f)) * 32f;
            if (dragonLeftWing) dragonLeftWing.localRotation = Quaternion.Euler(flap, 12f, 18f + flap * 0.65f);
            if (dragonRightWing) dragonRightWing.localRotation = Quaternion.Euler(-flap, -12f, -18f - flap * 0.65f);

            // Undulate segmented spiked tail
            if (dragonTail != null)
            {
                for (int i = 0; i < dragonTail.Length; i++)
                {
                    if (!dragonTail[i]) continue;
                    float wave = Mathf.Sin(t * 5.2f - i * 0.75f) * (12f + i * 3.5f);
                    dragonTail[i].localRotation = Quaternion.Euler(0f, 0f, wave);
                }
            }

            // Open fiery jaw during attack telegraph!
            if (dragonJaw)
            {
                float jawOpen = windingUp ? -34f : -6f - Mathf.Sin(t * 3.5f) * 4f;
                dragonJaw.localRotation = Quaternion.Euler(0f, 0f, jawOpen);
            }
        }

        public void ApplyNetworkState(Vector3 pos, int hp, bool active, bool frozen, bool windup)
        {
            bool wasActive = gameObject.activeSelf;
            int prevHp = Health;
            bool wasWinding = windingUp;
            Health = hp;
            windingUp = windup;
            frozenUntil = frozen ? Time.time + 0.5f : 0f;
            if (hp < prevHp) hitAnimUntil = Time.time + 0.28f;
            if (windup && !wasWinding) attackAnimUntil = Time.time + Mathf.Max(0.42f, windupDuration + 0.15f);
            if (!windup && wasWinding && hp > 0) shootAnimUntil = Time.time + 0.56f;
            if ((hasAerialToadVisual || (kind == EnemyKind.GroundBeatEmUp && spawnedVisual)) && hp <= 0 && active)
            {
                if (!dyingVisual)
                {
                    dyingVisual = true;
                    if (hasAerialToadVisual) toadBurnEffect?.BeginBurn(spawnedVisual);
                    else groundFireBurn?.Begin(spawnedVisual, ArcadeFireBurnDeath.DefaultDuration);
                }
            }
            else if (hp > 0 && dyingVisual)
            {
                dyingVisual = false;
                toadBurnEffect?.RestoreOriginal();
                groundFireBurn?.Restore();
            }
            if (wasActive && !active && hp <= 0)
            {
                if (IsBoss)
                {
                    Color accent = kind == EnemyKind.DragonBoss ? new Color(1.0f, 0.58f, 0.15f) : new Color(1.0f, 0.30f, 0.50f);
                    ShootEmUpCoreExplosion.Spawn(Center, kind == EnemyKind.DragonBoss ? 9.2f : 7.2f, accent, kind == EnemyKind.DragonBoss ? 3.0f : 2.65f);
                }
                else if (dragonVfx && kind == EnemyKind.DragonBoss)
                {
                    dyingVisual = true;
                    dragonVfx.TriggerDeath(Center);
                }
                else if (!hasAerialToadVisual && kind != EnemyKind.GroundBeatEmUp)
                {
                    ShootEmUpMiniExplosion.Spawn(Center, kind == EnemyKind.SkyGunner ? 1.65f : 1.25f, 0.40f);
                }
            }
            if (wasActive != active) gameObject.SetActive(active);
            if (active && attackFromBehind)
            {
                activated = true;
                SetRenderersVisible(true);
            }
            Vector3 nextPos = (!wasActive || Vector3.Distance(transform.position, pos) > 5f)
                ? pos
                : Vector3.Lerp(transform.position, pos, 1f - Mathf.Exp(-24f * Time.deltaTime));
            float dx = nextPos.x - transform.position.x;
            isMovingGround = Mathf.Abs(dx) > 0.004f;
            if (hasAerialToadVisual && spawnedVisual)
            {
                toadFacingDir = attackFromBehind ? 1f : -1f;
                if (manager && manager.heroes != null && manager.heroes.Length > 0 && manager.heroes[0])
                {
                    float toHeroX = manager.heroes[0].transform.position.x - nextPos.x;
                    if (Mathf.Abs(toHeroX) > 0.4f) toadFacingDir = Mathf.Sign(toHeroX);
                }
                transform.localRotation = Quaternion.identity;
                spawnedVisual.transform.localRotation = Quaternion.Euler(0f, toadFacingDir > 0f ? 90f : -90f, 0f);
            }
            else if (spawnedVisual && kind == EnemyKind.GroundBeatEmUp && isMovingGround)
            {
                spawnedVisual.transform.localRotation = Quaternion.Euler(0f, dx > 0f ? 90f : -90f, 0f);
            }
            transform.position = nextPos;
            if (active && IsBoss)
            {
                activeTime += Time.deltaTime;
                AnimateBossVisuals(Time.deltaTime);
            }
            UpdateGroundAnimation();
            UpdateAerialToadAnimation();
            UpdateMachineSerpentAnimation();
            UpdateTint();
        }

        void Update()
        {
            if (!ignoredHeroes) IgnoreHeroBlocking();
            if (dyingVisual)
            {
                if (!manager || manager.externalClientMode)
                {
                    UpdateGroundAnimation();
                    UpdateAerialToadAnimation();
                    return;
                }
                if (hasAerialToadVisual)
                    transform.position += new Vector3(-toadFacingDir * 2.2f, -3.4f, 0f) * Time.deltaTime;
                UpdateGroundAnimation();
                UpdateAerialToadAnimation();
                if (Time.time >= deathFinishAt)
                {
                    dyingVisual = false;
                    gameObject.SetActive(false);
                }
                return;
            }
            if (!Alive || !manager || manager.externalClientMode || manager.WaitingForOnlinePartner || manager.InStartGrace || ShootEmUpIntroDialogue.IsBlockingSimulation) return;
            if (manager.Mode == LevelMode.Victory || manager.Mode == LevelMode.Defeat
                || manager.Mode == LevelMode.TransitionToFlight || manager.Mode == LevelMode.TransitionToFoot)
                return;

            // Keep ground enemies strictly out of Flight mode, and aerial/turret/boss enemies strictly out of OnFoot mode!
            if (manager.Mode == LevelMode.Flight && (kind == EnemyKind.GroundBeatEmUp || kind == EnemyKind.ChamberSerpent))
                return;
            if (manager.Mode == LevelMode.OnFoot && (kind == EnemyKind.SkyDrone || kind == EnemyKind.SkyGunner || kind == EnemyKind.FortressTurret || IsBoss))
                return;
            // During a dedicated Boss Arena fight, normal escort minions NEVER interfere!
            if (!IsBoss && manager.BossEncounterLocked)
                return;

            float dt = Time.deltaTime;
            var target = FindClosestHero();
            if (!target) return;

            float distToTarget = Vector3.Distance(Center, target.transform.position + Vector3.up);
            float distToScroll = manager.Mode == LevelMode.Flight ? Mathf.Abs(transform.position.x - manager.ScrollX) : distToTarget;

            if (!activated)
            {
                if (attackFromBehind && manager.Mode == LevelMode.Flight)
                {
                    // Trigger rear ambush once camera reaches this enemy's trigger X!
                    if (manager.ScrollX >= spawnPos.x - 1.5f)
                    {
                        activated = true;
                        rearExitX = spawnPos.x + 28f;
                        // Swoop cleanly in from off the LEFT edge behind the heroes, facing RIGHT (+X)!
                        float leftEdge = manager.ScrollX - manager.config.viewportHalfWidth - 1.8f;
                        transform.position = new Vector3(leftEdge, spawnPos.y, 0f);
                        transform.localRotation = hasAerialToadVisual ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                        if (hasAerialToadVisual && spawnedVisual)
                        {
                            toadFacingDir = 1f;
                            spawnedVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        }
                        SetRenderersVisible(true);
                        manager.NotifyRearAmbush();
                    }
                    else
                    {
                        return;
                    }
                }
                else if (distToScroll <= detectionRange || distToTarget <= detectionRange)
                {
                    activated = true;
                }
                else
                {
                    return;
                }
            }

            if (IsFrozen)
            {
                windingUp = false;
                isMovingGround = false;
                UpdateGroundAnimation();
                UpdateAerialToadAnimation();
                UpdateTint();
                return;
            }

            activeTime += dt;

            switch (kind)
            {
                case EnemyKind.GroundBeatEmUp:
                    TickGroundBeatEmUp(dt, target);
                    break;
                case EnemyKind.ChamberSerpent:
                    TickChamberSerpent(dt, target);
                    break;
                case EnemyKind.FortressTurret:
                    TickFortressTurret(dt, target);
                    break;
                case EnemyKind.SkyDrone:
                    TickSkyDrone(dt, target);
                    break;
                case EnemyKind.SkyGunner:
                    TickSkyGunner(dt, target);
                    break;
                case EnemyKind.FortressCore:
                    TickFortressCore(dt, target);
                    break;
                case EnemyKind.DragonBoss:
                    TickDragonBoss(dt, target);
                    break;
            }

            CheckContactDamage(target);
            UpdateTint();
        }

        void TickGroundBeatEmUp(float dt, ShootEmUpHero target)
        {
            Vector3 diff = target.transform.position - transform.position;
            bool sameTier = Mathf.Abs(diff.y) < 2.2f;
            float prevX = transform.position.x;
            isMovingGround = false;

            if (sameTier && Mathf.Abs(diff.x) < 12.5f)
            {
                float dir = Mathf.Abs(diff.x) > 0.05f ? Mathf.Sign(diff.x) : patrolDir;
                if (spawnedVisual) spawnedVisual.transform.localRotation = Quaternion.Euler(0f, dir > 0f ? 90f : -90f, 0f);

                if (Mathf.Abs(diff.x) > 1.85f && !windingUp)
                {
                    float minX = spawnPos.x - patrolRadius * 2.6f;
                    float maxX = spawnPos.x + patrolRadius * 2.6f;
                    float candidateX = transform.position.x + dir * moveSpeed * dt;
                    bool withinBounds = candidateX >= minX && candidateX <= maxX;
                    bool blockedAhead = IsObstacleAhead(dir);
                    bool floorAhead = HasFloorAhead(candidateX);

                    if (withinBounds && !blockedAhead && floorAhead)
                    {
                        transform.position = new Vector3(candidateX, transform.position.y, 0f);
                    }
                    else if (Time.time >= nextActionAt && Mathf.Abs(diff.x) < 11.5f)
                    {
                        // Blocked by a crate or platform edge: wind up and hurl a ranged strike instead of standing frozen!
                        windingUp = true;
                        queuedRangedGroundShot = true;
                        windupEndAt = Time.time + windupDuration;
                        attackAnimUntil = Time.time + windupDuration + 0.30f;
                        Vector2 aim = new Vector2(target.BodyCenter.x - Center.x, target.BodyCenter.y - Center.y);
                        lockedAimDir = aim.sqrMagnitude > 0.05f ? aim.normalized : new Vector2(dir, 0f);
                    }
                }
                else if (Mathf.Abs(diff.x) <= 1.85f && Time.time >= nextActionAt && !windingUp)
                {
                    windingUp = true;
                    queuedRangedGroundShot = false;
                    windupEndAt = Time.time + windupDuration;
                    attackAnimUntil = Time.time + windupDuration + 0.28f;
                }
            }
            else if (!windingUp)
            {
                float candidateX = transform.position.x + patrolDir * moveSpeed * 0.58f * dt;
                if (Mathf.Abs(candidateX - spawnPos.x) > patrolRadius || IsObstacleAhead(patrolDir) || !HasFloorAhead(candidateX))
                    patrolDir = -patrolDir;
                else
                    transform.position = new Vector3(candidateX, transform.position.y, 0f);
                if (spawnedVisual) spawnedVisual.transform.localRotation = Quaternion.Euler(0f, patrolDir > 0f ? 90f : -90f, 0f);
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + fireInterval;
                if (queuedRangedGroundShot)
                {
                    queuedRangedGroundShot = false;
                    Vector3 muzzle = Center + new Vector3(lockedAimDir.x * 0.7f, 0.15f, 0f);
                    ShootEmUpProjectile.Spawn(muzzle, lockedAimDir * 10.2f, Mathf.Max(8, damage - 2), false, false, 0.30f, manager.enemyShotMat, styleId: 3);
                }
                else if (Vector3.Distance(Center, target.transform.position + Vector3.up) < 2.45f)
                {
                    target.TakeDamage(damage, Center);
                }
            }

            isMovingGround = Mathf.Abs(transform.position.x - prevX) > 0.002f;
            lastPosX = transform.position.x;
            UpdateGroundAnimation();
        }

        bool IsObstacleAhead(float dir)
        {
            Vector3 origin = transform.position + new Vector3(0f, 0.75f, 0f);
            var hits = Physics.RaycastAll(origin, new Vector3(dir, 0f, 0f), 0.92f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (!h.collider) continue;
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<ShootEmUpHero>()) continue;
                if (h.collider.GetComponentInParent<ShootEmUpEnemy>()) continue;
                return true;
            }
            return false;
        }

        bool HasFloorAhead(float nextX)
        {
            Vector3 probe = new Vector3(nextX, transform.position.y + 0.65f, 0f);
            var hits = Physics.RaycastAll(probe, Vector3.down, 1.45f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (!h.collider) continue;
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<ShootEmUpHero>()) continue;
                if (h.collider.GetComponentInParent<ShootEmUpEnemy>()) continue;
                return true;
            }
            return false;
        }

        void UpdateGroundAnimation()
        {
            if (kind != EnemyKind.GroundBeatEmUp || !groundAnim) return;
            if (IsFrozen)
            {
                groundAnim.speed = 0f;
                return;
            }
            groundAnim.speed = 1f;

            string targetState;
            if (!Alive) targetState = "Fall";
            else if (Time.time < hitAnimUntil) targetState = "Hit";
            else if (windingUp || Time.time < attackAnimUntil) targetState = "Attack";
            else if (isMovingGround) targetState = "Walk";
            else targetState = "Idle";

            if (targetState == "Attack" && !groundAnim.HasState(0, Animator.StringToHash("Attack")) && groundAnim.HasState(0, Animator.StringToHash("Throw")))
                targetState = "Throw";

            if (groundAnimState == targetState) return;
            if (!groundAnim.HasState(0, Animator.StringToHash(targetState))) return;

            if (groundAnimState == null || targetState == "Fall")
                groundAnim.Play(targetState, 0, 0f);
            else
                groundAnim.CrossFadeInFixedTime(targetState, 0.08f, 0, 0f);
            groundAnimState = targetState;
        }

        void UpdateAerialToadAnimation()
        {
            if (!hasAerialToadVisual || !groundAnim) return;
            if (IsFrozen)
            {
                groundAnim.speed = 0f;
                return;
            }
            groundAnim.speed = 1f;

            string targetState;
            if (!Alive || dyingVisual) targetState = "Death";
            else if (Time.time < hitAnimUntil) targetState = "Hit";
            else if (Time.time < shootAnimUntil) targetState = "Shoot";
            else targetState = "Idle";

            if (groundAnimState == targetState) return;
            if (!groundAnim.HasState(0, Animator.StringToHash(targetState))) return;

            if (groundAnimState == null || targetState == "Death" || targetState == "Shoot")
                groundAnim.Play(targetState, 0, 0f);
            else
                groundAnim.CrossFadeInFixedTime(targetState, 0.07f, 0, 0f);
            groundAnimState = targetState;
        }

        void FaceTargetToad(ShootEmUpHero target)
        {
            if (!hasAerialToadVisual || !spawnedVisual || !target) return;
            float dx = target.transform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.35f) toadFacingDir = Mathf.Sign(dx);
            transform.localRotation = Quaternion.identity;
            spawnedVisual.transform.localRotation = Quaternion.Euler(0f, toadFacingDir > 0f ? 90f : -90f, 0f);
        }

        void UpdateMachineSerpentAnimation()
        {
            if (!hasMachineSerpentVisual || !groundAnim) return;
            string targetState;
            if (dyingVisual || !Alive) targetState = "Death";
            else if (Time.time < shootAnimUntil) targetState = "Shoot";
            else if (Time.time < hitAnimUntil) targetState = "Hit";
            else targetState = "Idle";

            if (groundAnimState == targetState) return;
            if (groundAnimState == null || targetState == "Death" || targetState == "Shoot" || targetState == "Hit")
                groundAnim.Play(targetState, 0, 0f);
            else
                groundAnim.CrossFadeInFixedTime(targetState, 0.08f, 0, 0f);
            groundAnimState = targetState;
        }

        // Legendary Wings closed-chamber sentinel: cyber-cobra turret mounted on platform tiers
        void TickChamberSerpent(float dt, ShootEmUpHero target)
        {
            Vector3 diff = (target.transform.position + Vector3.up) - Center;
            float dir = diff.x >= 0f ? 1f : -1f;

            if (hasMachineSerpentVisual && spawnedVisual)
            {
                transform.position = spawnPos;
                transform.localRotation = Quaternion.identity;
                spawnedVisual.transform.localRotation = Quaternion.Euler(0f, dir > 0f ? -90f : 90f, 0f);
            }
            else
            {
                float bob = Mathf.Sin(activeTime * 3.4f) * 0.14f;
                transform.position = new Vector3(spawnPos.x, spawnPos.y + bob, 0f);
                transform.localRotation = Quaternion.Euler(0f, dir > 0f ? 0f : 180f, 0f);
            }

            if (!windingUp && Time.time >= nextActionAt && Mathf.Abs(diff.y) < 3.2f && Mathf.Abs(diff.x) < 14f)
            {
                windingUp = true;
                windupEndAt = Time.time + windupDuration;
                lockedAimDir = new Vector2(dir, 0f);
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + fireInterval;
                shootAnimUntil = Time.time + 0.65f;
                BattleSoundManager.Play(BattleSfx.MachineShoot, 0.72f, 0.06f, 0.12f);
                Vector3 muzzle = hasMachineSerpentVisual
                    ? Center + new Vector3(lockedAimDir.x * 0.85f, 0.35f, 0f)
                    : Center + new Vector3(lockedAimDir.x * 0.8f, 0f, 0f);
                ShootEmUpProjectile.Spawn(muzzle, lockedAimDir * 10.5f, damage, false, false, 0.34f, manager.enemyShotMat, styleId: 4);
            }
            UpdateMachineSerpentAnimation();
        }

        // Forgotten Worlds dome turret mounted on fortress steps: tracks player 360°, telegraphs, shoots!
        void TickFortressTurret(float dt, ShootEmUpHero target)
        {
            Vector2 toTarget = new Vector2(target.transform.position.x - Center.x, (target.transform.position.y + 1f) - Center.y);
            if (!windingUp && toTarget.sqrMagnitude > 0.1f)
            {
                lockedAimDir = toTarget.normalized;
                if (barrelPivot)
                {
                    float ang = Mathf.Atan2(lockedAimDir.y, lockedAimDir.x) * Mathf.Rad2Deg;
                    barrelPivot.rotation = Quaternion.Euler(0f, 0f, ang);
                }
            }

            if (!windingUp && Time.time >= nextActionAt && toTarget.magnitude < 16f)
            {
                windingUp = true;
                windupEndAt = Time.time + windupDuration;
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + fireInterval;
                BattleSoundManager.Play(BattleSfx.MachineShoot, 0.78f, 0.05f, 0.12f);
                ShootEmUpProjectile.Spawn(Center + new Vector3(lockedAimDir.x, lockedAimDir.y, 0f) * 0.9f, lockedAimDir * 11.5f, damage, false, false, 0.34f, manager.enemyShotMat, styleId: 4);
            }
        }

        // Forgotten Worlds aerial sine-wave drone squadron (supports frontal AND rear-pursuit attacks!)
        void TickSkyDrone(float dt, ShootEmUpHero target)
        {
            if (manager.Mode != LevelMode.Flight) return;
            float x = attackFromBehind
                ? transform.position.x + (manager.config.scrollSpeed + moveSpeed * 0.85f) * dt
                : transform.position.x - moveSpeed * dt;
            float y = spawnPos.y + Mathf.Sin(activeTime * waveFrequency) * waveAmplitude;
            transform.position = new Vector3(x, y, 0f);
            FaceTargetToad(target);

            if (!windingUp && Time.time >= nextActionAt && Mathf.Abs(transform.position.x - manager.ScrollX) < 11.5f)
            {
                windingUp = true;
                windupEndAt = Time.time + 0.35f;
                Vector2 aim = new Vector2(target.transform.position.x - Center.x, (target.transform.position.y + 1f) - Center.y);
                lockedAimDir = aim.sqrMagnitude > 0.1f ? aim.normalized : (attackFromBehind ? Vector2.right : Vector2.left);
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + fireInterval;
                shootAnimUntil = Time.time + 0.56f;
                if (!hasAerialToadVisual)
                    BattleSoundManager.Play(BattleSfx.MachineShoot, 0.65f, 0.08f, 0.14f);
                Vector3 muzzle = hasAerialToadVisual
                    ? Center + new Vector3(toadFacingDir * 0.72f, 0.14f, 0f)
                    : Center;
                ShootEmUpProjectile.Spawn(muzzle, lockedAimDir * 10.5f, damage, false, false, 0.30f, manager.enemyShotMat, styleId: 3);
            }

            UpdateAerialToadAnimation();

            if (attackFromBehind)
            {
                if (transform.position.x > manager.ScrollX + manager.config.viewportHalfWidth + 6f)
                    gameObject.SetActive(false);
            }
            else if (transform.position.x < manager.ScrollX - manager.config.viewportHalfWidth - 6f)
            {
                gameObject.SetActive(false);
            }
        }

        // Hovering aerial gunner (holds RIGHT flank ahead OR LEFT flank behind players when attackFromBehind!)
        void TickSkyGunner(float dt, ShootEmUpHero target)
        {
            if (manager.Mode != LevelMode.Flight) return;

            float hoverX;
            if (attackFromBehind)
            {
                // Holds rear ambush position on LEFT side of screen, then peels off after rearExitX
                float desiredRearX = manager.ScrollX - 6.8f;
                hoverX = manager.ScrollX < rearExitX ? desiredRearX : transform.position.x - 3f * dt;
            }
            else
            {
                hoverX = Mathf.Min(spawnPos.x + 18f, Mathf.Max(transform.position.x, manager.ScrollX + 6.5f));
            }

            float y = spawnPos.y + Mathf.Sin(activeTime * 1.9f) * 1.8f;
            transform.position = Vector3.Lerp(transform.position, new Vector3(hoverX, y, 0f), dt * 2.8f);
            FaceTargetToad(target);

            if (transform.position.x < manager.ScrollX - manager.config.viewportHalfWidth - 7f)
            {
                gameObject.SetActive(false);
                return;
            }

            if (!windingUp && Time.time >= nextActionAt && Mathf.Abs(transform.position.x - manager.ScrollX) < 12f)
            {
                windingUp = true;
                windupEndAt = Time.time + windupDuration;
                Vector2 aim = new Vector2(target.transform.position.x - Center.x, (target.transform.position.y + 1f) - Center.y);
                lockedAimDir = aim.sqrMagnitude > 0.1f ? aim.normalized : (attackFromBehind ? Vector2.right : Vector2.left);
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + fireInterval;
                shootAnimUntil = Time.time + 0.56f;
                if (!hasAerialToadVisual)
                    BattleSoundManager.Play(BattleSfx.MachineShoot, 0.75f, 0.06f, 0.15f);
                Vector3 muzzleBase = hasAerialToadVisual
                    ? Center + new Vector3(toadFacingDir * 0.88f, 0.16f, 0f)
                    : Center;
                foreach (float deg in new[] { -16f, 0f, 16f })
                {
                    Vector2 d = Rotate2D(lockedAimDir, deg);
                    ShootEmUpProjectile.Spawn(muzzleBase + new Vector3(d.x, d.y, 0f) * 0.35f, d * 10.5f, damage, false, false, 0.34f, manager.enemyShotMat, styleId: 3);
                }
            }

            UpdateAerialToadAnimation();
        }

        // Final Fortress Core mini-boss (Section 4): oscillates vertically, telegraphs, fires radial/fan volleys!
        void TickFortressCore(float dt, ShootEmUpHero target)
        {
            if (manager.Mode != LevelMode.Flight) return;
            bool enraged = Health <= maxHealth / 2;
            float y = spawnPos.y + Mathf.Sin(activeTime * (enraged ? 1.85f : 1.35f)) * 2.4f;
            transform.position = new Vector3(spawnPos.x, y, 0f);
            AnimateBossVisuals(dt);

            if (!windingUp && Time.time >= nextActionAt)
            {
                windingUp = true;
                windupEndAt = Time.time + (enraged ? 0.52f : 0.65f);
                Vector2 aim = new Vector2(target.transform.position.x - Center.x, (target.transform.position.y + 1f) - Center.y);
                lockedAimDir = aim.sqrMagnitude > 0.1f ? aim.normalized : Vector2.left;
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + (enraged ? fireInterval * 0.78f : fireInterval);
                BattleSoundManager.Play(BattleSfx.MachineShoot, 0.88f, 0.04f, 0.15f);
                float[] angles = enraged ? new[] { -44f, -26f, -12f, 0f, 12f, 26f, 44f } : new[] { -34f, -17f, 0f, 17f, 34f };
                foreach (float deg in angles)
                {
                    Vector2 d = Rotate2D(lockedAimDir, deg);
                    ShootEmUpProjectile.Spawn(Center + new Vector3(d.x, d.y, 0f) * 1.4f, d * (enraged ? 12.2f : 11f), damage, false, false, 0.42f, manager.enemyShotMat, styleId: 5);
                }
            }
        }

        // Final Cyber-Dragon Aerial Boss (Tramo 8): figure-8 flight, flapping wings, articulated jaw & tail, 2-phase fire-plasma breath!
        int dragonPatternIndex;
        void TickDragonBoss(float dt, ShootEmUpHero target)
        {
            if (manager.Mode != LevelMode.Flight) return;
            bool enraged = Health <= maxHealth / 2;
            float spd = enraged ? 1.38f : 1.0f;

            // Swooping aerial figure-8 patrol on right flank of arena (stays 100% inside locked Boss viewport!)
            float x = spawnPos.x + Mathf.Cos(activeTime * 0.85f * spd) * 2.1f;
            float y = spawnPos.y + Mathf.Sin(activeTime * 1.45f * spd) * 2.65f;
            transform.position = new Vector3(x, y, 0f);

            AnimateBossVisuals(dt);

            if (!windingUp && Time.time >= nextActionAt)
            {
                windingUp = true;
                windupEndAt = Time.time + (enraged ? 0.50f : 0.68f);
                Vector2 aim = new Vector2(target.transform.position.x - Center.x, (target.transform.position.y + 1f) - Center.y);
                lockedAimDir = aim.sqrMagnitude > 0.1f ? aim.normalized : Vector2.left;
            }

            if (windingUp && Time.time >= windupEndAt)
            {
                windingUp = false;
                nextActionAt = Time.time + (enraged ? fireInterval * 0.74f : fireInterval);
                Vector3 mouthPos = dragonJaw ? dragonJaw.position : (Center + Vector3.left * 2.2f);
                dragonPatternIndex++;

                int skill = dragonPatternIndex % 3;
                if (skill == 2)
                {
                    // SKILL 2: Sweeping Roar Barrage + volumetric inferno breath cone!
                    dragonVfx?.TriggerFireBreath(lockedAimDir, isBarrage: true, enraged: enraged);
                    float[] angles = enraged
                        ? new[] { -44f, -30f, -15f, 0f, 15f, 30f, 44f }
                        : new[] { -34f, -17f, 0f, 17f, 34f };
                    foreach (float deg in angles)
                    {
                        Vector2 d = Rotate2D(lockedAimDir, deg);
                        ShootEmUpProjectile.Spawn(mouthPos + new Vector3(d.x, d.y, 0f) * 0.55f, d * (enraged ? 13.4f : 11.4f), damage, false, false, 0.46f, manager.enemyShotMat, styleId: 6);
                    }
                }
                else if (skill == 0)
                {
                    // SKILL 3: Hellfire Nova Shockwave Ring + radial volcanic fireball burst!
                    dragonVfx?.TriggerFireBreath(lockedAimDir, isBarrage: true, enraged: true);
                    ShootEmUpDragonVFX.SpawnHellfireShockwave(Center, enraged ? 11.0f : 8.4f, 0.75f, enraged);
                    int spokes = enraged ? 12 : 8;
                    float baseAng = activeTime * 35f;
                    for (int i = 0; i < spokes; i++)
                    {
                        float deg = baseAng + (360f / spokes) * i;
                        Vector2 d = Rotate2D(Vector2.left, deg);
                        ShootEmUpProjectile.Spawn(mouthPos + new Vector3(d.x, d.y, 0f) * 0.5f, d * (enraged ? 11.6f : 9.8f), damage + 2, false, false, 0.44f, manager.enemyShotMat, styleId: 6);
                    }
                }
                else
                {
                    // SKILL 1: Focused Inferno Breath + Triple Dragon-Flame Spear Burst straight at the hero!
                    dragonVfx?.TriggerFireBreath(lockedAimDir, isBarrage: false, enraged: enraged);
                    foreach (float deg in new[] { -9f, 0f, 9f })
                    {
                        Vector2 d = Rotate2D(lockedAimDir, deg);
                        ShootEmUpProjectile.Spawn(mouthPos + new Vector3(d.x, d.y, 0f) * 0.55f, d * (enraged ? 15.4f : 13.4f), damage + 3, false, false, 0.52f, manager.enemyShotMat, styleId: 6);
                    }
                }
            }
        }

        void CheckContactDamage(ShootEmUpHero target)
        {
            float contactRadius = kind == EnemyKind.DragonBoss ? 2.65f : kind == EnemyKind.FortressCore ? 2.0f : (target.IsCrouching ? 0.85f : 1.05f);
            if (Vector3.Distance(Center, target.BodyCenter) < contactRadius)
                target.TakeDamage(Mathf.Max(8, damage - 2), Center);
        }

        public void TakeDamage(int amount, bool freeze)
        {
            if (!Alive) return;
            Health = Mathf.Max(0, Health - amount);
            hitFlashUntil = Time.time + 0.12f;
            if (Time.time >= nextHitAnimAt)
            {
                hitAnimUntil = Time.time + 0.28f;
                nextHitAnimAt = Time.time + 2.8f;
            }
            if (Alive && dragonVfx) dragonVfx.TriggerHit();

            if (freeze && !IsBoss)
            {
                frozenUntil = Time.time + 3.0f;
                windingUp = false;
            }

            if (!Alive)
            {
                BattleSoundManager.Play(BattleSfx.DeadEnemy, IsBoss ? 1.0f : 0.80f);
                manager.AddScore(kind == EnemyKind.DragonBoss ? 6000 : kind == EnemyKind.FortressCore ? 2500 : kind == EnemyKind.FortressTurret ? 350 : 200);
                if (kind == EnemyKind.FortressCore)
                    manager.OnFortressCoreDestroyed(Center);
                else if (kind == EnemyKind.DragonBoss)
                    manager.OnDragonBossDefeated(Center);

                if (hasAerialToadVisual || hasMachineSerpentVisual || (kind == EnemyKind.GroundBeatEmUp && spawnedVisual) || (kind == EnemyKind.DragonBoss && dragonVfx))
                {
                    windingUp = false;
                    dyingVisual = true;
                    if (kind == EnemyKind.DragonBoss && dragonVfx)
                    {
                        deathFinishAt = Time.time + 1.85f;
                        dragonVfx.TriggerDeath(Center);
                    }
                    else if (hasMachineSerpentVisual)
                    {
                        deathFinishAt = Time.time + 1.05f;
                        ShootEmUpMiniExplosion.Spawn(Center, 1.35f, 0.42f);
                    }
                    else if (hasAerialToadVisual)
                    {
                        deathFinishAt = Time.time + ShootEmUpToadBurnEffect.TotalDuration;
                        toadBurnEffect?.BeginBurn(spawnedVisual);
                    }
                    else
                    {
                        deathFinishAt = Time.time + ArcadeFireBurnDeath.DefaultDuration;
                        groundFireBurn?.Begin(spawnedVisual, ArcadeFireBurnDeath.DefaultDuration);
                    }
                    UpdateGroundAnimation();
                    UpdateAerialToadAnimation();
                    UpdateMachineSerpentAnimation();
                }
                else
                {
                    if (!IsBoss)
                        ShootEmUpMiniExplosion.Spawn(Center, kind == EnemyKind.SkyGunner ? 1.65f : 1.25f, 0.40f);
                    gameObject.SetActive(false);
                }
            }
        }

        ShootEmUpHero FindClosestHero()
        {
            ShootEmUpHero best = null;
            float bestD = float.MaxValue;
            foreach (var h in manager.heroes)
            {
                if (!h || h.IsDown) continue;
                float d = Vector3.Distance(Center, h.transform.position + Vector3.up);
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        void UpdateTint()
        {
            if (dyingVisual || renderers == null || renderers.Length == 0) return;
            bool tinted = IsFrozen || Time.time < hitFlashUntil || windingUp;
            if (!tinted)
            {
                // Restore original material colors (metallic Sci-Fi armor, gold serpents, neon trim!)
                foreach (var r in renderers)
                    if (r && r.enabled) r.SetPropertyBlock(null);
                return;
            }
            Color c = IsFrozen ? new Color(0.45f, 0.88f, 1f)
                : Time.time < hitFlashUntil ? new Color(1f, 0.35f, 0.35f)
                : new Color(1f, 0.92f, 0.35f); // clear visual telegraph before attack (GDD)
            tintBlock.SetColor("_BaseColor", c);
            foreach (var r in renderers)
                if (r && r.enabled) r.SetPropertyBlock(tintBlock);
        }

        static Vector2 Rotate2D(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
