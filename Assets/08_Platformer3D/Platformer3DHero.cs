using UnityEngine;
using UnityEngine.InputSystem;

namespace Kingdoms.Platformer3D
{
    /// <summary>
    /// Mario-Galaxy-inspired 3D Platformer hero controller for Level 1's Guerrero & Mago:
    /// - Camera-relative 3D WASD movement, crisp jump + double-jump, coyote time & jump buffer.
    /// - Drop-shadow blob underneath for crystal-clear 3D landing depth.
    /// - Moving-platform riding + parabolic Launch Star flight across floating sky islands.
    /// - Full animated 3D visuals reusing VillageWarriorVisual & VillageMageVisual!
    /// </summary>
    public sealed class Platformer3DHero : MonoBehaviour
    {
        public bool isMage;
        public Platformer3DManager manager;

        public int health = 100;
        public int maxHealth = 100;
        public int armor = 40;
        public int maxArmor = 60;
        public bool IsDown => health <= 0;
        public bool IsLaunching { get; private set; }
        public Vector3 Heading { get; private set; } = Vector3.forward;

        CharacterController cc;
        GameObject visualRoot;
        VillageWarriorVisual warriorVis;
        VillageMageVisual mageVis;
        Animator activeAnim;
        string animState;
        Transform shadowDisc;
        Renderer[] cachedRenderers;
        MaterialPropertyBlock flashMpb;

        float verticalVel;
        float coyoteUntil;
        float jumpBufferUntil;
        int airJumpsLeft;
        bool blocking;
        float attackUntil;
        float nextAttackAt;
        int attackSerial;
        int lastPlayedAttackSerial;
        float immuneUntil;
        float moveSpeed;
        bool airborne;
        bool wasAirborne;
        float jumpStartUntil, landUntil;

        // Parabolic Launch Star flight state
        Vector3 launchStart, launchTarget;
        float launchArcHeight, launchDuration, launchElapsed;

        // Moving platform tracking
        Platformer3DMovingPlatform currentPlatform;

        public void Initialize(Platformer3DManager owner, bool mageRole, Vector3 spawnPos)
        {
            manager = owner;
            isMage = mageRole;
            maxHealth = 100;
            health = 100;
            maxArmor = isMage ? 40 : 60;
            armor = isMage ? 0 : 40;

            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.42f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.skinWidth = 0.04f;
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;

            Teleport(spawnPos);
            BuildVisual();
            BuildDropShadow();
        }

        void BuildVisual()
        {
            var prefab = Resources.Load<GameObject>(isMage ? "VillageMageVisual" : "VillageWarriorVisual");
            if (prefab)
            {
                visualRoot = Instantiate(prefab, transform, false);
                visualRoot.transform.localPosition = Vector3.zero;
                visualRoot.transform.localScale = Vector3.one * 1.05f;
                warriorVis = visualRoot.GetComponent<VillageWarriorVisual>();
                if (warriorVis) warriorVis.enabled = false;
                mageVis = visualRoot.GetComponent<VillageMageVisual>();
                if (mageVis) mageVis.enabled = false;
                foreach (var old in visualRoot.GetComponentsInChildren<SwordSidePreview>(true))
                    old.enabled = false;
                cachedRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(transform, false);
                cap.transform.localPosition = new Vector3(0f, 1f, 0f);
                visualRoot = cap;
                cachedRenderers = new[] { cap.GetComponent<Renderer>() };
            }
            flashMpb = new MaterialPropertyBlock();
        }

        void BuildDropShadow()
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "DropShadow3D";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.localScale = new Vector3(0.95f, 0.015f, 0.95f);
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(sh);
            mat.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.06f, 0.72f));
            var r = disc.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            shadowDisc = disc.transform;
        }

        void OnDestroy()
        {
            if (shadowDisc) Destroy(shadowDisc.gameObject);
        }

        public void Teleport(Vector3 pos)
        {
            IsLaunching = false;
            verticalVel = 0f;
            currentPlatform = null;
            if (cc) cc.enabled = false;
            transform.position = pos;
            if (cc) cc.enabled = true;
        }

        public void LaunchTo(Vector3 targetPos, float arcHeight = 9.5f, float duration = 1.15f)
        {
            IsLaunching = true;
            launchStart = transform.position;
            launchTarget = targetPos;
            launchArcHeight = arcHeight;
            launchDuration = Mathf.Max(0.45f, duration);
            launchElapsed = 0f;
            verticalVel = 0f;
            airJumpsLeft = 1;
            currentPlatform = null;
            Vector3 flat = targetPos - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) Heading = flat.normalized;
            BattleSoundManager.Play(BattleSfx.RisingToFly, 0.88f, 0.05f, 0.1f);
        }

        public void Heal(int amount) => health = Mathf.Min(maxHealth, health + amount);
        public void AddArmor(int amount) => armor = Mathf.Min(maxArmor, armor + amount);
        public void GrantInvulnerability(float sec) => immuneUntil = Mathf.Max(immuneUntil, Time.time + sec);

        public void TakeDamage(int amount, Vector3 sourcePos)
        {
            if (IsDown || IsLaunching || Time.time < immuneUntil) return;

            if (!isMage && blocking && armor > 0)
            {
                armor = Mathf.Max(0, armor - Mathf.CeilToInt(amount * 0.5f));
                BattleSoundManager.Play(BattleSfx.ShieldImpact, 0.90f);
                immuneUntil = Time.time + 0.65f;
                return;
            }

            if (armor > 0)
            {
                int absorbed = Mathf.Min(armor, amount);
                armor -= absorbed;
                amount -= absorbed;
                BattleSoundManager.Play(armor == 0 ? BattleSfx.LostArmor : BattleSfx.ShieldImpact, 0.88f);
            }

            if (amount > 0)
            {
                health = Mathf.Max(0, health - amount);
                BattleSoundManager.Play(BattleSfx.PunchHit, 0.85f);
            }

            // Gentle knockback
            Vector3 push = transform.position - sourcePos;
            push.y = 0f;
            if (push.sqrMagnitude > 0.001f && cc && cc.enabled)
                cc.Move(push.normalized * 0.65f);

            immuneUntil = Time.time + 1.15f;
            if (IsDown && manager)
                manager.OnHeroDefeated(this);
        }

        public void TickActive(float dt, Transform camTransform)
        {
            if (IsLaunching)
            {
                TickLaunch(dt);
                UpdateVisual(dt);
                UpdateDropShadow();
                return;
            }

            var kb = Keyboard.current;
            var ms = Mouse.current;
            Vector2 moveInput = Vector2.zero;
            bool jumpDown = false;
            bool attackDown = false;
            blocking = false;

            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                jumpDown = kb.spaceKey.wasPressedThisFrame;
                attackDown = kb.fKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame;
                blocking = !isMage && (kb.lKey.isPressed || kb.leftShiftKey.isPressed);
            }
            if (ms != null && ms.leftButton.wasPressedThisFrame)
                attackDown = true;

            // Ride moving platform cleanly
            if (currentPlatform && cc.isGrounded && currentPlatform.DeltaPos.sqrMagnitude > 1e-8f)
                cc.Move(currentPlatform.DeltaPos);

            // Camera-relative planar movement
            Vector3 camFwd = camTransform ? camTransform.forward : Vector3.forward;
            Vector3 camRight = camTransform ? camTransform.right : Vector3.right;
            camFwd.y = 0f; camRight.y = 0f;
            if (camFwd.sqrMagnitude > 0.001f) camFwd.Normalize(); else camFwd = Vector3.forward;
            if (camRight.sqrMagnitude > 0.001f) camRight.Normalize(); else camRight = Vector3.right;

            Vector3 desiredDir = camFwd * moveInput.y + camRight * moveInput.x;
            if (desiredDir.sqrMagnitude > 1f) desiredDir.Normalize();

            float speed = blocking ? 3.2f : (isMage ? 7.6f : 8.0f);
            Vector3 horizVel = desiredDir * speed;
            moveSpeed = horizVel.magnitude;
            if (desiredDir.sqrMagnitude > 0.02f)
                Heading = Vector3.Slerp(Heading, desiredDir.normalized, 1f - Mathf.Exp(-14f * dt));

            // Coyote time & Jump buffer + Mario Double-Jump
            if (cc.isGrounded)
            {
                coyoteUntil = Time.time + 0.14f;
                airJumpsLeft = 1;
                if (verticalVel < 0f) verticalVel = -2.5f;
            }
            if (jumpDown) jumpBufferUntil = Time.time + 0.14f;

            if (Time.time <= jumpBufferUntil)
            {
                if (Time.time <= coyoteUntil)
                {
                    verticalVel = 10.6f;
                    coyoteUntil = -1f;
                    jumpBufferUntil = -1f;
                    currentPlatform = null;
                    BattleSoundManager.Play(BattleSfx.Punch, 0.45f, 0.15f, 0.08f);
                }
                else if (airJumpsLeft > 0)
                {
                    airJumpsLeft--;
                    verticalVel = 9.8f;
                    jumpBufferUntil = -1f;
                    BattleSoundManager.Play(BattleSfx.StarPickUp, 0.45f, 0.18f, 0.08f);
                }
            }

            // Gravity (slightly snappier fall like Mario Galaxy!)
            float grav = verticalVel > 0f ? 25f : 31f;
            verticalVel = Mathf.Max(-28f, verticalVel - grav * dt);

            cc.Move((horizVel + Vector3.up * verticalVel) * dt);
            airborne = !cc.isGrounded;

            // Detect standing platform
            currentPlatform = null;
            if (cc.isGrounded && Physics.Raycast(transform.position + Vector3.up * 0.35f, Vector3.down, out var hit, 0.9f, ~0, QueryTriggerInteraction.Ignore))
                currentPlatform = hit.collider.GetComponentInParent<Platformer3DMovingPlatform>();

            if (attackDown && Time.time >= nextAttackAt)
                PerformAttack();

            // Check void fall
            if (transform.position.y < -14f && manager)
                manager.OnHeroFellIntoVoid(this);

            UpdateVisual(dt);
            UpdateDropShadow();
        }

        public void TickFollowPartner(float dt, Platformer3DHero leader)
        {
            if (!leader) return;
            if (IsLaunching)
            {
                TickLaunch(dt);
                UpdateVisual(dt);
                UpdateDropShadow();
                return;
            }

            // If leader launched or jumped to another island far away, cleanly warp nearby once leader lands
            float dist = Vector3.Distance(transform.position, leader.transform.position);
            if (!leader.IsLaunching && !leader.airborne && dist > 11f)
            {
                Teleport(leader.transform.position - leader.Heading * 1.6f + Vector3.up * 0.4f);
            }

            Vector3 followTarget = leader.transform.position - leader.Heading * 1.85f + Vector3.Cross(Vector3.up, leader.Heading) * 0.85f;
            Vector3 toTarget = followTarget - transform.position;
            toTarget.y = 0f;
            Vector3 horiz = Vector3.zero;
            if (toTarget.magnitude > 0.75f && toTarget.magnitude < 9.5f)
            {
                Vector3 dir = toTarget.normalized;
                // Only step if ground exists ahead so partner doesn't walk off floating cliffs!
                Vector3 probe = transform.position + dir * 0.9f + Vector3.up * 0.8f;
                if (Physics.Raycast(probe, Vector3.down, 3.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    horiz = dir * Mathf.Min(7.2f, toTarget.magnitude * 2.8f);
                    Heading = Vector3.Slerp(Heading, dir, 1f - Mathf.Exp(-10f * dt));
                }
            }

            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2.5f;
            verticalVel = Mathf.Max(-26f, verticalVel - 26f * dt);
            cc.Move((horiz + Vector3.up * verticalVel) * dt);
            moveSpeed = horiz.magnitude;
            airborne = !cc.isGrounded;

            if (transform.position.y < -14f)
                Teleport(leader.transform.position + Vector3.up * 0.5f);

            UpdateVisual(dt);
            UpdateDropShadow();
        }

        void TickLaunch(float dt)
        {
            launchElapsed += dt;
            float u = Mathf.Clamp01(launchElapsed / launchDuration);
            Vector3 pos = Vector3.Lerp(launchStart, launchTarget, u);
            pos.y += Mathf.Sin(u * Mathf.PI) * launchArcHeight;

            if (cc) cc.enabled = false;
            transform.position = pos;
            if (cc) cc.enabled = true;

            moveSpeed = 12f;
            airborne = true;

            if (u >= 1f)
            {
                IsLaunching = false;
                verticalVel = -2f;
                BattleSoundManager.Play(BattleSfx.ShieldImpact, 0.50f, 0.1f, 0.1f);
            }
        }

        void PerformAttack()
        {
            attackSerial++;
            nextAttackAt = Time.time + (isMage ? 0.44f : 0.42f);
            attackUntil = Time.time + (isMage ? 0.36f : 0.46f);

            if (isMage)
            {
                BattleSoundManager.Play(BattleSfx.MagicProyectileNormal, 0.78f);
                Vector3 spawn = transform.position + Vector3.up * 1.15f + Heading * 0.9f;
                Platformer3DMagicBolt.Spawn(spawn, Heading, 30);
                return;
            }

            BattleSoundManager.Play(BattleSfx.SwordAttack, 0.85f);
            Vector3 hitCenter = transform.position + Vector3.up * 1.0f + Heading * 1.35f;
            bool hitSomething = false;
            foreach (var col in Physics.OverlapSphere(hitCenter, 1.85f, ~0, QueryTriggerInteraction.Collide))
            {
                var chest = col.GetComponentInParent<Platformer3DChest>();
                if (chest && chest.TryOpen()) hitSomething = true;

                var enemy = col.GetComponentInParent<Platformer3DEnemy>();
                if (enemy && enemy.Alive)
                {
                    enemy.TakeDamage(32, transform.position);
                    hitSomething = true;
                }
            }
            if (hitSomething) BattleSoundManager.Play(BattleSfx.SwordHit, 0.90f);
        }

        void UpdateDropShadow()
        {
            if (!shadowDisc) return;
            if (Physics.Raycast(transform.position + Vector3.up * 0.35f, Vector3.down, out var hit, 22f, ~0, QueryTriggerInteraction.Ignore))
            {
                shadowDisc.gameObject.SetActive(true);
                shadowDisc.position = hit.point + Vector3.up * 0.03f;
                float s = Mathf.Clamp(1.05f - hit.distance * 0.045f, 0.32f, 1.05f);
                shadowDisc.localScale = new Vector3(s, 0.015f, s);
            }
            else
            {
                shadowDisc.gameObject.SetActive(false);
            }
        }

        void LateUpdate()
        {
            // Match exact Level 1 & Level 2 library rig alignment (JogEquipped / SwordAttack) so animations are 100% identical!
            if (!isMage && warriorVis && warriorVis.libraryAttack && warriorVis.libraryAttack.gameObject.activeSelf && activeAnim == warriorVis.libraryAttack && activeAnim.isHuman)
            {
                bool jogging = activeAnim.GetCurrentAnimatorStateInfo(0).IsName("JogEquipped");
                warriorVis.AlignLibraryPose(Heading, jogging);
            }
        }

        void UpdateVisual(float dt)
        {
            if (!visualRoot) return;
            Vector3 flatDir = new Vector3(Heading.x, 0f, Heading.z);
            if (flatDir.sqrMagnitude > 0.001f)
                visualRoot.transform.localRotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
            if (IsLaunching)
                visualRoot.transform.Rotate(0f, 540f * dt, 0f, Space.Self);

            bool attacking = Time.time < attackUntil;
            bool moving = moveSpeed > 0.20f;
            Animator next = null;
            string clip = "Idle";

            if (isMage && mageVis)
            {
                next = mageVis.animator;
                clip = attacking ? (airborne ? "AirCast" : "Cast") : airborne ? "Jump" : moving ? "Walk" : "Idle";
            }
            else if (!isMage && warriorVis)
            {
                if (!wasAirborne && airborne) jumpStartUntil = Time.time + 0.16f;
                if (wasAirborne && !airborne) landUntil = Time.time + 0.24f;
                wasAirborne = airborne;

                bool useAerial = !IsDown && attacking && airborne && warriorVis.equipped && warriorVis.equipped.HasState(0, Animator.StringToHash("SwordAerialA"));
                bool jogging = !IsDown && !blocking && !airborne && !attacking && moveSpeed > 0.20f && warriorVis.libraryAttack;
                bool swordLib = !IsDown && attacking && !useAerial && warriorVis.libraryAttack;
                bool useLibrary = jogging || swordLib;
                warriorVis.bare.gameObject.SetActive(false);
                warriorVis.equipped.gameObject.SetActive(!useLibrary);
                if (warriorVis.libraryAttack) warriorVis.libraryAttack.gameObject.SetActive(useLibrary);
                if (warriorVis.libraryBare) warriorVis.libraryBare.gameObject.SetActive(false);
                warriorVis.SetLibraryGear(true);
                next = useLibrary ? warriorVis.libraryAttack : warriorVis.equipped;
                if (useAerial) clip = "SwordAerialA";
                else if (swordLib) clip = "SwordAttack";
                else if (jogging) clip = "JogEquipped";
                else if (airborne) clip = (Time.time < jumpStartUntil && warriorVis.equipped.HasState(0, Animator.StringToHash("JumpStartEquipped"))) ? "JumpStartEquipped" : "JumpEquipped";
                else if (Time.time < landUntil && warriorVis.equipped.HasState(0, Animator.StringToHash("LandEquipped"))) clip = "LandEquipped";
                else if (blocking) clip = "Guard";
                else clip = moving ? "RunEquipped" : "ReadyEquipped";
            }

            if (activeAnim != next) { activeAnim = next; animState = null; }
            bool freshAttack = lastPlayedAttackSerial != attackSerial;
            lastPlayedAttackSerial = attackSerial;

            if (activeAnim)
            {
                if (animState != clip || (freshAttack && attacking))
                {
                    if (animState == null) activeAnim.Play(clip, 0, 0f);
                    else activeAnim.CrossFadeInFixedTime(clip, 0.08f, 0, 0f);
                    activeAnim.Update(0f);
                    animState = clip;
                }
            }

            if (cachedRenderers != null)
            {
                bool flash = Time.time < immuneUntil && Mathf.FloorToInt(Time.time * 12f) % 2 == 0;
                foreach (var r in cachedRenderers)
                {
                    if (!r) continue;
                    if (flash)
                    {
                        flashMpb.SetColor("_BaseColor", new Color(1f, 0.55f, 0.50f));
                        r.SetPropertyBlock(flashMpb);
                    }
                    else r.SetPropertyBlock(null);
                }
            }
        }
    }
}
