using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ShootEmUpHero : MonoBehaviour
    {
        public int id; // 0 = Animal Ágil (Host), 1 = Valkiria (Client)
        public HeroArchetype archetype = HeroArchetype.AgileAnimal;

        public bool IsAnimal => archetype == HeroArchetype.AgileAnimal;
        public bool IsValkyrie => archetype == HeroArchetype.Valkyrie;
        public string DisplayName => IsValkyrie ? "Valkiria" : "Kethra";

        public int health = 100;
        public int armor = 0;
        public int lives = 3;

        // Character 3 (Animal Ágil) double jump & charged piercing shot; Character 4 (Valkiria) 2s limited flight
        public float ChargeProgress { get; private set; }
        public float GlideEnergy { get; private set; } = 2f;
        public bool IsGliding { get; private set; }
        public bool LastAttackWasCharged { get; private set; }
        public float PowerBoostLeft { get; private set; }
        public int JumpsRemaining { get; private set; } = 1;
        public int DoubleJumpSerial { get; private set; }
        public float LastDoubleJumpAge => Time.time - lastDoubleJumpAt;

        // State exposed to presentation / HUD / Network
        public bool IsDown => health <= 0;
        public bool IsFlying { get; private set; }
        public bool IsClimbing { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool Airborne { get; private set; }
        public float Facing { get; private set; } = 1f;
        public float AimAngleDeg { get; private set; } = 0f;
        public Vector2 AimDirection => new Vector2(Mathf.Cos(AimAngleDeg * Mathf.Deg2Rad), Mathf.Sin(AimAngleDeg * Mathf.Deg2Rad));
        public float MoveSpeed { get; private set; }
        public float AttackAge => Time.time - lastAttackAt;
        public int AttackSerial { get; private set; }
        public float ImmuneUntil { get; private set; }
        public float LastHitAge => Time.time - lastHitAt;
        public Vector3 BodyCenter => transform.position + new Vector3(0f, IsCrouching ? 0.56f : 1.0f, 0f);
        public int PitfallCount { get; private set; }

        ShootEmUpManager manager;
        CharacterController controller;
        ShootEmUpHeroView view;
        float verticalVel;
        float lastAttackAt = -5f;
        float lastHitAt = -5f;
        float lastDoubleJumpAt = -5f;
        float nextShotAt;
        float nextSpecialAt;
        float ladderDismountCooldown;
        Vector3 transitionStart;
        Vector3 lastSafeGroundPos;
        float valkyrieTakeoffY;
        bool prevJumpBtn, prevSpecialBtn, prevComboBtn, prevReviveBtn;

        void Awake()
        {
            EnsureController();
        }

        void EnsureController()
        {
            if (controller) return;
            controller = GetComponent<CharacterController>();
            if (!controller) controller = gameObject.AddComponent<CharacterController>();
            ApplyControllerHeight(crouching: false);
            controller.radius = 0.40f;
            controller.stepOffset = 0.35f;
            controller.skinWidth = 0.03f;
        }

        void ApplyControllerHeight(bool crouching)
        {
            if (!controller) return;
            float h = manager ? (crouching ? manager.config.crouchHeight : manager.config.standHeight)
                              : (crouching ? 1.12f : 1.90f);
            if (Mathf.Abs(controller.height - h) > 0.01f)
            {
                controller.height = h;
                controller.center = new Vector3(0f, h * 0.5f, 0f);
            }
        }

        public void Initialize(ShootEmUpManager mgr)
        {
            manager = mgr;
            archetype = id == 0 ? HeroArchetype.AgileAnimal : HeroArchetype.Valkyrie;
            health = mgr.config.maxHealth;
            armor = 0;
            lives = mgr.config.initialTeamLives;
            GlideEnergy = mgr.config.valkyrieGlideDuration;
            lastSafeGroundPos = transform.position;

            EnsureController();

            view = GetComponent<ShootEmUpHeroView>();
            if (!view) view = gameObject.AddComponent<ShootEmUpHeroView>();
            view.Initialize(this, mgr);
        }

        // Driven cleanly by ShootEmUpManager (local OR Photon Fusion Host!)
        public void SimulateStep(float dt, ShootEmUpCommand cmd, bool aiControlled)
        {
            if (!manager || !controller || dt <= 0f) return;

            bool reviveBtn = cmd.Buttons.IsSet(6);
            if (!aiControlled && IsDown && reviveBtn && !prevReviveBtn)
                manager.TryReviveHeroWithLife(id);
            prevReviveBtn = reviveBtn;

            if (IsDown) return;
            if (manager.Mode == LevelMode.TransitionToFlight || manager.Mode == LevelMode.TransitionToFoot
                || manager.Mode == LevelMode.Victory || manager.Mode == LevelMode.Defeat)
                return;

            if (PowerBoostLeft > 0f) PowerBoostLeft = Mathf.Max(0f, PowerBoostLeft - dt);

            bool comboBtn = cmd.Buttons.IsSet(5);
            if (!aiControlled && comboBtn && !prevComboBtn)
                manager.RequestCombinedAbility(id, localSinglePlayerShortcut: !manager.IsOnlineSession);
            prevComboBtn = comboBtn;

            if (IsFlying)
                TickFlight(dt, cmd, aiControlled);
            else
                TickOnFoot(dt, cmd, aiControlled);
        }

        // ---------------- ON FOOT (BEAT 'EM UP + CROUCH + LADDERS + VALKYRIE GLIDE + PITFALL) ----------------
        void TickOnFoot(float dt, ShootEmUpCommand cmd, bool aiControlled)
        {
            float moveX;
            float moveY;
            bool jumpHeld;
            bool jumpPressed;
            bool crouchHeld;
            bool attackHeld;
            bool chargeHeld;
            bool specialPressed;

            if (!aiControlled)
            {
                moveX = cmd.Move.x;
                moveY = cmd.Move.y;
                jumpHeld = cmd.Buttons.IsSet(0);
                jumpPressed = jumpHeld && !prevJumpBtn;
                crouchHeld = cmd.Buttons.IsSet(1);
                attackHeld = cmd.Buttons.IsSet(2);
                chargeHeld = IsAnimal && cmd.Buttons.IsSet(3);
                bool specHeld = cmd.Buttons.IsSet(4);
                specialPressed = specHeld && !prevSpecialBtn;
                prevJumpBtn = jumpHeld;
                prevSpecialBtn = specHeld;
            }
            else
            {
                ComputeOnFootPartnerAI(out moveX, out moveY, out jumpPressed, out attackHeld, out crouchHeld);
                jumpHeld = jumpPressed;
                chargeHeld = false;
                specialPressed = false;
            }

            if (Mathf.Abs(moveX) > 0.05f)
            {
                Facing = Mathf.Sign(moveX);
                AimAngleDeg = Facing > 0f ? 0f : 180f;
            }

            if (ladderDismountCooldown > 0f) ladderDismountCooldown = Mathf.Max(0f, ladderDismountCooldown - dt);

            // Ladder detection & one-way top-deck landing (Legendary Wings multi-floor climbing!)
            var ladder = FindOverlappingLadder();
            bool nearLadderTop = ladder != null && transform.position.y >= ladder.TopY - 0.38f;

            // Update one-way collision on every ladder's top landing platform so heroes pass UP cleanly,
            // stand SOLIDLY on top of every ladder, and can press Down (S) to climb back down!
            if (manager && manager.Ladders != null)
            {
                foreach (var l in manager.Ladders)
                {
                    if (!l || !l.topPlatformCollider) continue;
                    bool wantPassDown = (l == ladder) && moveY < -0.15f && ladderDismountCooldown <= 0f;
                    bool belowDeck = transform.position.y < l.TopY - 0.30f;
                    bool passThrough = (IsClimbing && l == ladder) || wantPassDown || belowDeck;
                    Physics.IgnoreCollision(controller, l.topPlatformCollider, passThrough);
                }
            }

            if (ladder != null && !IsGliding && ladderDismountCooldown <= 0f)
            {
                bool grabUp = moveY > 0.15f && !nearLadderTop;
                bool grabDown = moveY < -0.15f && transform.position.y > ladder.BottomY + 0.25f;
                if (grabUp || grabDown)
                {
                    IsClimbing = true;
                    SetCrouching(false);
                    verticalVel = 0f;
                    Airborne = false;
                }
            }
            if (ladder == null || jumpPressed)
            {
                IsClimbing = false;
            }

            // Crouching when grounded and NOT on a ladder (or standing at the bottom floor after dismounting)
            bool onUpperLadder = ladder != null && transform.position.y > ladder.BottomY + 0.25f;
            bool wantCrouch = !IsClimbing && !IsGliding && controller.isGrounded && crouchHeld && !onUpperLadder && ladderDismountCooldown <= 0f;
            if (wantCrouch)
                SetCrouching(true);
            else if (IsCrouching && CanStandUp())
                SetCrouching(false);

            float speedBase = manager.config.walkSpeed * (IsAnimal ? manager.config.agileSpeedMultiplier : 1f);
            float jumpBase = manager.config.jumpSpeed * (IsAnimal ? manager.config.agileJumpMultiplier : 1f);

            Vector3 motion;
            if (IsClimbing && ladder != null)
            {
                IsGliding = false;
                float snapX = Mathf.Lerp(transform.position.x, ladder.transform.position.x, dt * 10f) - transform.position.x;
                motion = new Vector3(snapX + moveX * speedBase * 0.45f * dt, moveY * manager.config.climbSpeed * dt, 0f);
                var climbFlags = controller.Move(motion);
                MoveSpeed = Mathf.Abs(moveY) * manager.config.climbSpeed;

                float deckSurfaceY = ladder.TopY - 0.175f;
                bool hitFloorBelow = moveY < -0.05f && ((climbFlags & CollisionFlags.Below) != 0 || transform.position.y <= ladder.BottomY + 0.16f);
                bool stepOffFloor = Mathf.Abs(moveX) > 0.30f && transform.position.y <= ladder.BottomY + 0.50f;

                if (transform.position.y >= deckSurfaceY - 0.04f && moveY > 0f)
                {
                    // Step cleanly onto the solid top landing platform so the hero stays standing firmly on the upper floor!
                    IsClimbing = false;
                    ladderDismountCooldown = 0.26f;
                    if (ladder.topPlatformCollider)
                        Physics.IgnoreCollision(controller, ladder.topPlatformCollider, false);
                    controller.enabled = false;
                    transform.position = new Vector3(transform.position.x, deckSurfaceY + 0.04f, 0f);
                    controller.enabled = true;
                    verticalVel = -2f;
                    Airborne = false;
                    lastSafeGroundPos = transform.position;
                }
                else if (hitFloorBelow || stepOffFloor)
                {
                    // Touch the floor cleanly and release ladder so the player can immediately walk/run freely!
                    IsClimbing = false;
                    ladderDismountCooldown = 0.30f;
                    verticalVel = -3.5f;
                    controller.Move(new Vector3(moveX * speedBase * dt, -0.25f, 0f));
                    Airborne = !controller.isGrounded;
                    if (controller.isGrounded) lastSafeGroundPos = transform.position;
                }
            }
            else
            {
                if (IsValkyrie)
                {
                    if (controller.isGrounded)
                    {
                        if (wasValkyrieGliding)
                        {
                            wasValkyrieGliding = false;
                            BattleSoundManager.Play(BattleSfx.LandingFly, 0.55f, 0.08f, 0.25f);
                        }
                        IsGliding = false;
                        valkyrieTakeoffY = transform.position.y;
                        GlideEnergy = Mathf.Min(manager.config.valkyrieGlideDuration,
                            GlideEnergy + manager.config.valkyrieGlideRechargeRate * dt);
                    }
                    else
                    {
                        bool triggerGlide = (jumpHeld && verticalVel <= 1.2f) || specialPressed;
                        if (triggerGlide && GlideEnergy > 0.06f && !IsCrouching)
                            IsGliding = true;
                        else if (!jumpHeld && !specialPressed)
                            IsGliding = false;

                        if (IsGliding)
                        {
                            // Burn glide slightly faster when climbing; still generous enough to reach elevated platforms cleanly
                            float burn = moveY > 0.1f ? 1.15f : 1.0f;
                            GlideEnergy = Mathf.Max(0f, GlideEnergy - dt * burn);
                            if (GlideEnergy <= 0f) IsGliding = false;
                        }
                    }
                }
                else
                {
                    IsGliding = false;
                }

                if (IsGliding)
                {
                    wasValkyrieGliding = true;
                    TickValkyrieWingAudio(true);
                    Airborne = true;
                    verticalVel = 0f;
                    // Comfortable height cap: lets Valkyrie glide nicely over obstacles/enemies without standing on the ceiling!
                    float maxGlideY = Mathf.Min(valkyrieTakeoffY + 4.1f, 8.6f);
                    float flyY = moveY * manager.config.valkyrieGlideSpeed * (moveY > 0f ? 0.58f : 0.70f);
                    if (transform.position.y >= maxGlideY && flyY > 0f) flyY = 0f;
                    motion = new Vector3(moveX * manager.config.valkyrieGlideSpeed * dt, flyY * dt, 0f);
                    controller.Move(motion);
                    if (transform.position.y > maxGlideY)
                    {
                        controller.enabled = false;
                        transform.position = new Vector3(transform.position.x, maxGlideY, 0f);
                        controller.enabled = true;
                    }
                    MoveSpeed = new Vector2(moveX, moveY).magnitude * manager.config.valkyrieGlideSpeed;
                }
                else
                {
                    if (controller.isGrounded)
                    {
                        Airborne = false;
                        JumpsRemaining = IsAnimal ? 2 : 1;
                        if (transform.position.y >= -0.25f)
                            lastSafeGroundPos = transform.position;
                        if (verticalVel < 0f) verticalVel = -2f;
                        if (jumpPressed && (!IsCrouching || CanStandUp()))
                        {
                            SetCrouching(false);
                            verticalVel = jumpBase;
                            JumpsRemaining = Mathf.Max(0, JumpsRemaining - 1);
                            Airborne = true;
                        }
                    }
                    else
                    {
                        Airborne = true;
                        // Character 3 (Animal Ágil) signature Double Jump in mid-air!
                        if (IsAnimal && jumpPressed && JumpsRemaining > 0 && !IsCrouching)
                        {
                            JumpsRemaining--;
                            verticalVel = jumpBase * 0.96f;
                            DoubleJumpSerial++;
                            lastDoubleJumpAt = Time.time;
                            SpawnDoubleJumpRing();
                        }
                        else
                        {
                            verticalVel -= manager.config.gravity * dt;
                        }
                    }

                    float speed = IsCrouching ? manager.config.crouchWalkSpeed : speedBase;
                    motion = new Vector3(moveX * speed * dt, verticalVel * dt, 0f);
                    controller.Move(motion);
                    MoveSpeed = Mathf.Abs(moveX) * speed;
                }
            }

            // Lock Z to 0 lane AND enforce invisible left/right/ceiling walls so heroes NEVER backtrack after Flight
            // or double-jump onto the Chamber/Bridge ceiling!
            float minFootX = 1.2f;
            if (manager && manager.Mode == LevelMode.OnFoot)
            {
                if (manager.CheckpointPos.x >= 620f && transform.position.x >= 633.2f)
                    minFootX = 634.0f;
                else if (manager.CheckpointPos.x >= 220f && transform.position.x >= 226.4f)
                    minFootX = 227.0f;
            }
            float clampedX = Mathf.Clamp(transform.position.x, minFootX, 835.0f);
            float clampedY = transform.position.y;
            if (clampedX >= 224f && clampedX <= 320f && clampedY > 9.35f)
            {
                clampedY = 9.35f;
                if (verticalVel > 0f) verticalVel = 0f;
            }
            else if (clampedX >= 632f && clampedX <= 716f && clampedY > 9.25f)
            {
                clampedY = 9.25f;
                if (verticalVel > 0f) verticalVel = 0f;
            }
            if (Mathf.Abs(transform.position.z) > 0.005f || Mathf.Abs(clampedX - transform.position.x) > 0.002f || Mathf.Abs(clampedY - transform.position.y) > 0.002f)
            {
                bool wasEnabled = controller.enabled;
                controller.enabled = false;
                transform.position = new Vector3(clampedX, clampedY, 0f);
                controller.enabled = wasEnabled;
            }

            // PITFALL / FALL-OUT-OF-WORLD CHECK (fixes falling invisibly off-screen!)
            if (transform.position.y < manager.config.pitfallY)
            {
                HandlePitfall();
                return;
            }

            // Character 3 (Animal Ágil): Chargeable piercing arrow (hold G/Right Click or tap R!)
            if (IsAnimal && !IsClimbing)
            {
                if (chargeHeld)
                    ChargeProgress = Mathf.Min(1f, ChargeProgress + dt / Mathf.Max(0.15f, manager.config.agileChargeDuration));
                else if (ChargeProgress >= 0.75f && Time.time >= nextSpecialAt)
                {
                    FireChargedPiercingShot(new Vector2(Facing, 0f));
                    ChargeProgress = 0f;
                    nextSpecialAt = Time.time + manager.config.agileSpecialCooldown;
                }
                else
                    ChargeProgress = Mathf.MoveTowards(ChargeProgress, 0f, dt * 3f);

                if (specialPressed && Time.time >= nextSpecialAt)
                {
                    FireChargedPiercingShot(new Vector2(Facing, 0f));
                    ChargeProgress = 0f;
                    nextSpecialAt = Time.time + manager.config.agileSpecialCooldown;
                }
            }

            // Primary on-foot ranged attack
            float baseCd = IsAnimal ? manager.config.footAttackCooldown * 0.78f : manager.config.footAttackCooldown * 1.06f;
            float rateMul = (manager.ComboActive ? manager.config.comboFireRateMultiplier : 1f) * (PowerBoostLeft > 0f ? 1.35f : 1f);
            float cd = baseCd / rateMul;
            if (attackHeld && Time.time >= nextShotAt && !IsClimbing)
            {
                PerformFootAttack();
                nextShotAt = Time.time + cd;
            }
        }

        float nextValkyrieFlapAt;
        bool wasValkyrieGliding;

        void TickValkyrieWingAudio(bool flapping)
        {
            if (!IsValkyrie || IsDown) return;
            if (flapping && Time.time >= nextValkyrieFlapAt)
            {
                BattleSoundManager.Play(BattleSfx.WingValkiriaFlap, IsFlying ? 0.48f : 0.68f, 0.08f, 0.10f);
                nextValkyrieFlapAt = Time.time + (IsFlying ? 0.62f : 0.44f);
            }
        }

        void SpawnDoubleJumpRing()
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Aro Doble Salto";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = transform.position + new Vector3(0f, 0.12f, 0f);
            ring.transform.localScale = new Vector3(1.15f, 0.04f, 1.15f);
            if (manager && manager.animalShotMat)
                ring.GetComponent<Renderer>().sharedMaterial = manager.animalShotMat;
            Destroy(ring, 0.28f);
        }

        void HandlePitfall()
        {
            if (manager.Mode != LevelMode.OnFoot) return; // ONLY on foot — NEVER during Flight!
            PitfallCount++;
            verticalVel = 0f;
            IsClimbing = false;
            IsGliding = false;
            SetCrouching(false);
            lastHitAt = Time.time;

            if (manager.ConsumeLifeOnPitfall(this))
                return;

            // Out of team lives: hero goes down at checkpoint
            health = 0;
            Vector3 cp = manager.CheckpointPos + new Vector3(IsAnimal ? -1.0f : 1.0f, 0.25f, 0f);
            controller.enabled = false;
            transform.position = new Vector3(cp.x, Mathf.Max(0.25f, cp.y), 0f);
            controller.enabled = true;
            EnterDownState();
            manager.SetNotice($"¡{DisplayName} cayó al vacío sin vidas restantes!", 3.2f);
        }

        void SetCrouching(bool value)
        {
            if (IsCrouching == value) return;
            IsCrouching = value;
            ApplyControllerHeight(value);
        }

        bool CanStandUp()
        {
            float standH = manager ? manager.config.standHeight : 1.90f;
            Vector3 headCenter = transform.position + Vector3.up * (standH - 0.34f);
            var hits = Physics.OverlapSphere(headCenter, 0.28f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var col in hits)
            {
                if (!col) continue;
                if (col.GetComponentInParent<ShootEmUpHero>()) continue;
                if (col.GetComponentInParent<ShootEmUpEnemy>()) continue;
                return false;
            }
            return true;
        }

        // ---------------- FLIGHT 360° (FORGOTTEN WORLDS) ----------------
        void TickFlight(float dt, ShootEmUpCommand cmd, bool aiControlled)
        {
            IsClimbing = false;
            IsGliding = false;
            wasValkyrieGliding = false;
            SetCrouching(false);
            Airborne = true;
            TickValkyrieWingAudio(true);

            Vector2 moveInput;
            bool fireHeld;
            bool chargeHeld = false;
            bool specialPressed = false;

            if (!aiControlled)
            {
                moveInput = cmd.Move;
                if (cmd.HasExplicitAim) AimAngleDeg = cmd.AimAngleDeg;
                fireHeld = cmd.Buttons.IsSet(2);
                chargeHeld = IsAnimal && cmd.Buttons.IsSet(3);
                bool specHeld = cmd.Buttons.IsSet(4);
                specialPressed = specHeld && !prevSpecialBtn;
                prevSpecialBtn = specHeld;
            }
            else
            {
                ComputeFlightPartnerAI(dt, out moveInput, out fireHeld);
            }

            Facing = Mathf.Cos(AimAngleDeg * Mathf.Deg2Rad) >= -0.05f ? 1f : -1f;

            float speedMul = IsAnimal ? 1.15f : 1.08f;
            float moveSpd = manager.config.flightMoveSpeed * speedMul;

            float minX = manager.ScrollX - manager.config.viewportHalfWidth + 1.0f;
            float maxX = manager.ScrollX + manager.config.viewportHalfWidth - 1.2f;
            float minY = manager.FlightBaseY - manager.config.viewportHalfHeight + 0.8f;
            float maxY = manager.FlightBaseY + manager.config.viewportHalfHeight - 0.8f;

            // 1. Solid swept movement in two axes (Y then X) so heroes collide cleanly with ALL top arches & bottom towers
            //    and NEVER teleport/clip inside obstacles!
            float targetY = Mathf.Clamp(transform.position.y + moveInput.y * moveSpd * dt, minY, maxY);
            float stepY = targetY - transform.position.y;
            if (Mathf.Abs(stepY) > 0.0001f)
                controller.Move(new Vector3(0f, stepY, 0f));

            float rawTargetX = transform.position.x + (manager.config.scrollSpeed + moveInput.x * moveSpd) * dt;
            float targetX = Mathf.Min(rawTargetX, maxX);
            float stepX = targetX - transform.position.x;
            if (Mathf.Abs(stepX) > 0.0001f)
                controller.Move(new Vector3(stepX, 0f, 0f));

            // Keep Z locked strictly on the z=0 plane using physics-safe motion (never teleporting through X/Y walls!)
            if (Mathf.Abs(transform.position.z) > 0.01f)
                controller.Move(new Vector3(0f, 0f, -transform.position.z));

            // 2. If scrolling camera left edge catches up while blocked by a wall: push cleanly with physics;
            //    if the wall carries/pins the hero past the left screen edge, CRUSH DEATH immediately!
            if (transform.position.x < minX)
            {
                controller.Move(new Vector3(minX - transform.position.x, 0f, 0f));
                if (transform.position.x < minX - 0.55f)
                {
                    HandleFlightWallCrush();
                    return;
                }
            }

            MoveSpeed = moveInput.magnitude * moveSpd;

            if (IsAnimal)
            {
                if (chargeHeld)
                    ChargeProgress = Mathf.Min(1f, ChargeProgress + dt / Mathf.Max(0.15f, manager.config.agileChargeDuration));
                else if (ChargeProgress >= 0.75f && Time.time >= nextSpecialAt)
                {
                    FireChargedPiercingShot(AimDirection);
                    ChargeProgress = 0f;
                    nextSpecialAt = Time.time + manager.config.agileSpecialCooldown;
                }
                else
                    ChargeProgress = Mathf.MoveTowards(ChargeProgress, 0f, dt * 3f);

                if (specialPressed && Time.time >= nextSpecialAt)
                {
                    FireChargedPiercingShot(AimDirection);
                    ChargeProgress = 0f;
                    nextSpecialAt = Time.time + manager.config.agileSpecialCooldown;
                }
            }

            float baseInt = IsAnimal ? manager.config.flightFireInterval * 0.80f : manager.config.flightFireInterval * 1.15f;
            float rateMul = (manager.ComboActive ? manager.config.comboFireRateMultiplier : 1f) * (PowerBoostLeft > 0f ? 1.35f : 1f);
            float fireInterval = baseInt / rateMul;
            if (fireHeld && Time.time >= nextShotAt)
            {
                PerformFlightShot();
                nextShotAt = Time.time + fireInterval;
            }
        }

        void PerformFootAttack()
        {
            lastAttackAt = Time.time;
            LastAttackWasCharged = false;
            AttackSerial++;
            float dmgMul = (manager.ComboActive ? manager.config.comboDamageMultiplier : 1f) * (PowerBoostLeft > 0f ? 1.3f : 1f);
            Vector2 dir = new Vector2(Facing, 0f);

            if (IsAnimal)
            {
                int dmg = Mathf.RoundToInt(manager.config.agileArrowDamage * dmgMul);
                SpawnHeroProjectile(dir, dmg, manager.animalShotMat ? manager.animalShotMat : manager.accentGoldMat, false, speedMul: 1.25f);
                if (manager.ComboActive || PowerBoostLeft > 0f)
                    SpawnHeroProjectile(Rotate2D(dir, 5f), Mathf.RoundToInt(dmg * 0.75f), manager.accentGoldMat, false, speedMul: 1.25f);
            }
            else
            {
                int dmg = Mathf.RoundToInt(manager.config.valkyrieSpreadDamage * dmgMul);
                Material mat = manager.valkyrieShotMat ? manager.valkyrieShotMat : manager.accentGoldMat;
                SpawnHeroProjectile(dir, dmg, mat, false, speedMul: 1.12f);
                SpawnHeroProjectile(Rotate2D(dir, 11f), dmg, mat, false, speedMul: 1.12f);
                SpawnHeroProjectile(Rotate2D(dir, -11f), dmg, mat, false, speedMul: 1.12f);
            }
        }

        void PerformFlightShot()
        {
            lastAttackAt = Time.time;
            LastAttackWasCharged = false;
            AttackSerial++;
            float dmgMul = (manager.ComboActive ? manager.config.comboDamageMultiplier : 1f) * (PowerBoostLeft > 0f ? 1.3f : 1f);
            Vector2 dir = AimDirection;

            if (IsValkyrie)
            {
                int dmg = Mathf.RoundToInt(manager.config.valkyrieSpreadDamage * dmgMul);
                Material mat = manager.valkyrieShotMat ? manager.valkyrieShotMat : manager.accentGoldMat;
                SpawnHeroProjectile(dir, dmg, mat, false, speedMul: 1.12f);
                SpawnHeroProjectile(Rotate2D(dir, 11f), dmg, mat, false, speedMul: 1.12f);
                SpawnHeroProjectile(Rotate2D(dir, -11f), dmg, mat, false, speedMul: 1.12f);
                if (manager.ComboActive)
                {
                    SpawnHeroProjectile(Rotate2D(dir, 22f), Mathf.RoundToInt(dmg * 0.8f), manager.accentGoldMat, false, speedMul: 1.12f);
                    SpawnHeroProjectile(Rotate2D(dir, -22f), Mathf.RoundToInt(dmg * 0.8f), manager.accentGoldMat, false, speedMul: 1.12f);
                }
            }
            else
            {
                int dmg = Mathf.RoundToInt(manager.config.agileArrowDamage * dmgMul);
                Material mat = manager.animalShotMat ? manager.animalShotMat : manager.accentGoldMat;
                SpawnHeroProjectile(dir, dmg, mat, false, speedMul: 1.28f);
                if (manager.ComboActive)
                {
                    SpawnHeroProjectile(Rotate2D(dir, 10f), Mathf.RoundToInt(dmg * 0.8f), manager.accentGoldMat, false, speedMul: 1.28f);
                    SpawnHeroProjectile(Rotate2D(dir, -10f), Mathf.RoundToInt(dmg * 0.8f), manager.accentGoldMat, false, speedMul: 1.28f);
                }
            }
        }

        void FireChargedPiercingShot(Vector2 dir)
        {
            lastAttackAt = Time.time;
            LastAttackWasCharged = true;
            AttackSerial++;
            float dmgMul = manager.ComboActive ? manager.config.comboDamageMultiplier : 1f;
            int dmg = Mathf.RoundToInt(manager.config.agileChargedDamage * dmgMul);
            SpawnHeroProjectile(dir, dmg, manager.accentGoldMat, piercing: true, speedMul: 1.48f);
        }

        void SpawnHeroProjectile(Vector2 dir, int damage, Material mat, bool piercing, float speedMul = 1f)
        {
            float muzzleY = IsCrouching ? 0.62f : 1.05f;
            Vector3 muzzle = transform.position + new Vector3(0f, muzzleY, 0f) + new Vector3(dir.x, dir.y, 0f) * 1.02f;
            int styleId = piercing ? 2 : (IsValkyrie ? 1 : 0);
            BattleSoundManager.Play(IsValkyrie ? BattleSfx.ArrowValkiria : BattleSfx.ArrowAnimal, IsValkyrie ? 0.72f : 0.80f, 0.06f, 0.06f);
            ShootEmUpProjectile.Spawn(
                muzzle,
                dir.normalized * (manager.config.flightShotSpeed * speedMul),
                damage,
                fromPlayer: true,
                freezeOnHit: false,
                scale: piercing ? 0.46f : 0.28f,
                mat: mat,
                piercing: piercing,
                styleId: styleId
            );
        }

        void ComputeOnFootPartnerAI(out float moveX, out float moveY, out bool jump, out bool attack, out bool crouch)
        {
            moveX = 0f; moveY = 0f; jump = false; attack = false; crouch = false;
            var leader = manager.heroes[manager.ActiveLocalHero];
            if (!leader || leader == this) return;

            crouch = leader.IsCrouching;

            var foe = FindNearestEnemy(12f);
            if (foe && Mathf.Abs(foe.Center.y - (transform.position.y + 1f)) < 2.1f)
            {
                Facing = Mathf.Sign(foe.Center.x - transform.position.x);
                attack = true;
                return;
            }

            float dx = (leader.transform.position.x - 1.7f * leader.Facing) - transform.position.x;
            float dy = leader.transform.position.y - transform.position.y;
            if (Mathf.Abs(dx) > 1.3f) moveX = Mathf.Clamp(dx, -1f, 1f);
            if (Mathf.Abs(dy) > 1.0f && FindOverlappingLadder() != null) moveY = Mathf.Sign(dy);
            if (Mathf.Abs(dx) > 10.5f)
            {
                controller.enabled = false;
                transform.position = leader.transform.position + new Vector3(-1.4f, 0.2f, 0f);
                controller.enabled = true;
            }
        }

        void ComputeFlightPartnerAI(float dt, out Vector2 move, out bool fire)
        {
            move = Vector2.zero; fire = false;
            var leader = manager.heroes[manager.ActiveLocalHero];
            if (!leader || leader == this) return;

            Vector3 targetSlot = leader.transform.position + new Vector3(-2.1f, id == 0 ? 1.5f : -1.5f, 0f);
            targetSlot = manager.ClampToFlightViewport(targetSlot);
            Vector2 delta = new Vector2(targetSlot.x - transform.position.x, targetSlot.y - transform.position.y);
            if (delta.magnitude > 0.35f) move = Vector2.ClampMagnitude(delta * 1.4f, 1f);

            var foe = FindNearestEnemy(18f);
            if (foe)
            {
                Vector2 aim = new Vector2(foe.Center.x - transform.position.x, foe.Center.y - (transform.position.y + 1f));
                float targetAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
                AimAngleDeg = Mathf.MoveTowardsAngle(AimAngleDeg, targetAngle, 420f * dt);
                fire = true;
            }
            else
            {
                AimAngleDeg = Mathf.MoveTowardsAngle(AimAngleDeg, 0f, 240f * dt);
            }
        }

        ShootEmUpEnemy FindNearestEnemy(float maxDist)
        {
            ShootEmUpEnemy best = null;
            float bestD = maxDist;
            foreach (var e in manager.Enemies)
            {
                if (!e || !e.Alive) continue;
                float d = Vector3.Distance(transform.position + Vector3.up, e.Center);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        ShootEmUpLadder FindOverlappingLadder()
        {
            foreach (var l in manager.Ladders)
                if (l && l.Contains(transform.position)) return l;
            return null;
        }

        public float LastShieldHitAt { get; private set; } = -10f;

        public void TakeDamage(int amount, Vector3 sourcePos)
        {
            if (IsDown || Time.time < ImmuneUntil) return;
            if (manager && manager.ComboActive)
            {
                LastShieldHitAt = Time.time;
                BattleSoundManager.Play(BattleSfx.ShieldImpact, 0.85f);
                return;
            }

            if (armor > 0)
            {
                // Energy Shield absorbs the ENTIRE incoming hit cleanly (0 HP damage while shield is up!)
                armor = Mathf.Max(0, armor - amount);
                LastShieldHitAt = Time.time;
                lastHitAt = Time.time;
                ImmuneUntil = Time.time + manager.config.hitRecoverySeconds;
                BattleSoundManager.Play(BattleSfx.ShieldImpact, 0.90f);
                if (armor == 0)
                {
                    BattleSoundManager.Play(BattleSfx.ShieldDesactivation, 0.92f);
                    manager.SetNotice($"¡Escudo de {DisplayName} agotado!", 2.0f);
                }
                return;
            }

            if (amount > 0) health = Mathf.Max(0, health - amount);
            lastHitAt = Time.time;
            ImmuneUntil = Time.time + manager.config.hitRecoverySeconds;
            if (IsDown)
            {
                EnterDownState();
                manager.SetNotice($"¡{DisplayName} cayó en combate!", 3.0f);
            }
        }

        void HandleFlightWallCrush()
        {
            if (IsDown) return;
            BattleSoundManager.Play(BattleSfx.ExplosionBomb, 0.90f);
            armor = 0;
            health = 0;
            lastHitAt = Time.time;
            EnterDownState();
            if (manager)
                manager.SetNotice($"¡{DisplayName} fue aplastado por un muro! (Pulsa T para revivir)", 3.2f);
        }

        void EnterDownState()
        {
            MoveSpeed = 0f;
            verticalVel = 0f;
            IsFlying = false;
            IsGliding = false;
            IsClimbing = false;
            SetCrouching(false);
            if (controller) controller.enabled = false;
        }

        // Passive standby for inactive local partner in Flight mode (stays cleanly beside you without AI shooting/wandering)
        public void ParkPassivelyInFlight(Vector3 targetPos, float dt)
        {
            if (IsDown) return;
            EnsureController();
            MoveSpeed = 0f;
            AimAngleDeg = 0f;
            Facing = 1f;
            Vector3 clamped = manager.ClampToFlightViewport(targetPos);
            controller.enabled = false;
            transform.position = Vector3.Lerp(transform.position, clamped, 1f - Mathf.Exp(-8f * dt));
            controller.enabled = true;
        }

        public void Heal(int amount) => health = Mathf.Min(manager.config.maxHealth, health + amount);
        public void RestoreFullHealth() => health = manager.config.maxHealth;
        public void GrantInvulnerability(float seconds) => ImmuneUntil = Mathf.Max(ImmuneUntil, Time.time + seconds);
        public void GrantPowerBoost(float seconds) => PowerBoostLeft = Mathf.Max(PowerBoostLeft, seconds);

        public void AddArmor(int amount)
        {
            armor = Mathf.Min(manager.config.maxValkyrieArmor, armor + amount);
        }

        public void ReviveAt(Vector3 pos, int hp, float protectionSec, bool flying)
        {
            EnsureController();
            health = hp;
            IsClimbing = false;
            IsGliding = false;
            SetCrouching(false);
            verticalVel = 0f;
            if (manager) GlideEnergy = manager.config.valkyrieGlideDuration;
            controller.enabled = false;
            transform.position = pos;
            controller.enabled = true;
            lastSafeGroundPos = pos;
            SetFlightMode(flying);
            GrantInvulnerability(protectionSec);
        }

        public void PrepareTransition()
        {
            transitionStart = transform.position;
            IsClimbing = false;
            IsGliding = false;
            SetCrouching(false);
            verticalVel = 0f;
        }

        public void MoveDuringTransition(Vector3 target, float t)
        {
            EnsureController();
            controller.enabled = false;
            transform.position = Vector3.Lerp(transitionStart, target, t * t * (3f - 2f * t));
            controller.enabled = true;
            lastSafeGroundPos = transform.position;
        }

        public void SetFlightMode(bool flying)
        {
            IsFlying = flying;
            IsClimbing = false;
            IsGliding = false;
            if (flying) SetCrouching(false);
            verticalVel = flying ? 0f : -2f;
            Airborne = flying;
            if (!flying) AimAngleDeg = Facing > 0f ? 0f : 180f;
        }

        public void LandOnGroundAt(Vector3 groundSlot)
        {
            EnsureController();
            SetFlightMode(false);
            SetCrouching(false);
            if (manager) GlideEnergy = manager.config.valkyrieGlideDuration;
            JumpsRemaining = IsAnimal ? 2 : 1;
            controller.enabled = false;
            transform.position = groundSlot;
            controller.enabled = true;
            controller.Move(Vector3.down * 0.14f);
            verticalVel = -2f;
            Airborne = !controller.isGrounded;
            lastSafeGroundPos = transform.position;
        }

        // Apply replicated snapshot cleanly on Photon Fusion remote client
        public void ApplyRemoteState(Vector3 pos, float facing, float aimDeg, int hp, int arm, int netLives, float speed,
            float glide, float charge, int atkSerial, float atkAge, float recovery,
            bool flying, bool climbing, bool crouching, bool gliding, bool airborne, bool charged)
        {
            EnsureController();
            if (controller.enabled) controller.enabled = false;
            transform.position = Vector3.Distance(transform.position, pos) > 4f
                ? pos
                : Vector3.Lerp(transform.position, pos, 1f - Mathf.Exp(-24f * Time.deltaTime));
            Facing = facing;
            AimAngleDeg = aimDeg;
            health = hp;
            armor = arm;
            lives = netLives;
            MoveSpeed = speed;
            GlideEnergy = glide;
            ChargeProgress = charge;
            if (AttackSerial != atkSerial)
            {
                AttackSerial = atkSerial;
                lastAttackAt = Time.time - atkAge;
                LastAttackWasCharged = charged;
            }
            ImmuneUntil = Time.time + recovery;
            IsFlying = flying;
            IsClimbing = climbing;
            IsCrouching = crouching;
            IsGliding = gliding;
            Airborne = airborne;
        }

        static Vector2 Rotate2D(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
