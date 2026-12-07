using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public sealed class ShootEmUpHeroView : MonoBehaviour
    {
        ShootEmUpHero hero;
        ShootEmUpManager manager;

        GameObject modelRoot;
        ShootEmUpHumanoidVisual humanoid;
        Animator activeAnim;
        string currentState;
        int lastAttackSerial;
        int lastDoubleJumpSerial;
        bool wasAirborne;
        float jumpStartUntil;
        float landUntil;

        // Flight & 360-degree Forgotten Worlds aim visuals
        GameObject flightPack;
        Transform aimPivot;
        Transform aimArrowRoot;
        LineRenderer aimArrowGlow;
        LineRenderer aimArrowCore;
        LineRenderer aimShaftGlow;
        LineRenderer aimShaftCore;
        ParticleSystem aimSparks;
        GameObject comboAura;
        Renderer shieldRenderer;
        MaterialPropertyBlock shieldMpb;
        MaterialPropertyBlock tintBlock;
        Renderer[] cachedRenderers;
        ShootEmUpSciFiDeathEffect deathEffect;
        bool wasDown;

        public string CurrentClipState => currentState;

        public void Initialize(ShootEmUpHero owner, ShootEmUpManager mgr)
        {
            hero = owner;
            manager = mgr;
            tintBlock = new MaterialPropertyBlock();
            deathEffect = GetComponent<ShootEmUpSciFiDeathEffect>();
            if (!deathEffect) deathEffect = gameObject.AddComponent<ShootEmUpSciFiDeathEffect>();

            BuildFlightVisuals();
            RebuildVisual();
        }

        public void RebuildVisual()
        {
            if (modelRoot)
            {
                Destroy(modelRoot);
                modelRoot = null;
            }

            humanoid = null;
            activeAnim = null;
            currentState = null;
            cachedRenderers = null;

            string prefabName = hero.IsValkyrie ? "VillageValkyrieVisual" : "VillageAnimalVisual";
            var prefab = Resources.Load<GameObject>(prefabName);
            if (prefab)
            {
                modelRoot = Instantiate(prefab, transform, false);
                modelRoot.transform.localPosition = Vector3.zero;
                modelRoot.transform.localScale = Vector3.one;
                humanoid = modelRoot.GetComponent<ShootEmUpHumanoidVisual>();
            }
            else
            {
                modelRoot = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(modelRoot.GetComponent<Collider>());
                modelRoot.transform.SetParent(transform, false);
                modelRoot.transform.localPosition = Vector3.up;
            }

            cachedRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            RefreshAccentMaterials();
        }

        void BuildFlightVisuals()
        {
            if (flightPack) return;

            // Sleek sci-fi jetpack wings for Animal Ágil during 360° flight (Valkiria uses her own 3D rigged wings!)
            flightPack = new GameObject("Propulsor Sci-Fi");
            flightPack.transform.SetParent(transform, false);
            flightPack.transform.localPosition = new Vector3(0f, 1.15f, 0.25f);

            foreach (float side in new[] { -1f, 1f })
            {
                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wing.name = side < 0 ? "Ala Energía Izq" : "Ala Energía Der";
                Destroy(wing.GetComponent<Collider>());
                wing.transform.SetParent(flightPack.transform, false);
                wing.transform.localPosition = new Vector3(side * 0.52f, 0.10f, 0.14f);
                wing.transform.localRotation = Quaternion.Euler(10f, side * -18f, side * 24f);
                wing.transform.localScale = new Vector3(0.92f, 0.26f, 0.08f);
            }
            flightPack.SetActive(false);

            // Sleek drawn glowing directional Energy Arrow + Spark Trail (replaces clunky satellite/cube!)
            aimPivot = new GameObject("Mira 360").transform;
            aimPivot.SetParent(transform, false);
            aimPivot.localPosition = new Vector3(0f, 1.0f, 0f);

            aimArrowRoot = new GameObject("Flecha Direccion").transform;
            aimArrowRoot.SetParent(aimPivot, false);
            aimArrowRoot.localPosition = Vector3.zero;

            Material arrowMat = CreateGlowLineMaterial();
            aimShaftGlow = CreateAimLine(aimArrowRoot, "EjeGlow", arrowMat, 0.095f, 0.04f,
                new[] { new Vector3(0.92f, 0f, -0.05f), new Vector3(1.56f, 0f, -0.05f) });
            aimShaftCore = CreateAimLine(aimArrowRoot, "EjeCore", arrowMat, 0.036f, 0.018f,
                new[] { new Vector3(0.96f, 0f, -0.06f), new Vector3(1.58f, 0f, -0.06f) });

            aimArrowGlow = CreateAimLine(aimArrowRoot, "PuntaGlow", arrowMat, 0.11f, 0.11f,
                new[] { new Vector3(1.26f, 0.28f, -0.05f), new Vector3(1.68f, 0f, -0.05f), new Vector3(1.26f, -0.28f, -0.05f) });
            aimArrowCore = CreateAimLine(aimArrowRoot, "PuntaCore", arrowMat, 0.044f, 0.044f,
                new[] { new Vector3(1.28f, 0.27f, -0.06f), new Vector3(1.68f, 0f, -0.06f), new Vector3(1.28f, -0.27f, -0.06f) });

            aimSparks = BuildAimSparks(aimArrowRoot, arrowMat);
            aimPivot.gameObject.SetActive(false);

            comboAura = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            comboAura.name = "Escudo Hexagonal Sci-Fi";
            Destroy(comboAura.GetComponent<Collider>());
            comboAura.transform.SetParent(transform, false);
            comboAura.transform.localPosition = Vector3.up * 0.98f;
            comboAura.transform.localScale = Vector3.one * 2.22f;
            shieldRenderer = comboAura.GetComponent<Renderer>();
            shieldMpb = new MaterialPropertyBlock();
            var hexMat = Resources.Load<Material>("VFX/ShootEmUpHexShield");
            if (!hexMat)
            {
                var sh = Shader.Find("BattleInKingdoms/ShootEmUp Hex Shield");
                if (sh) hexMat = new Material(sh);
            }
            if (shieldRenderer)
            {
                shieldRenderer.sharedMaterial = hexMat ? hexMat : manager.flightAuraMat;
                shieldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shieldRenderer.receiveShadows = false;
            }
            comboAura.SetActive(false);
        }

        static Material CreateGlowLineMaterial()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Sprites/Default")
                     ?? Shader.Find("Unlit/Color");
            var mat = new Material(sh);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            return mat;
        }

        static LineRenderer CreateAimLine(Transform parent, string goName, Material mat, float startW, float endW, Vector3[] pts)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        static ParticleSystem BuildAimSparks(Transform parent, Material mat)
        {
            var go = new GameObject("ChispasDireccion");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(1.52f, 0f, -0.05f);
            go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // local +Z points along parent +X (aim dir)
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.095f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;

            var em = ps.emission;
            em.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.06f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

            var psr = ps.GetComponent<ParticleSystemRenderer>();
            if (psr)
            {
                psr.sharedMaterial = mat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            return ps;
        }

        void RefreshAccentMaterials()
        {
            if (!manager || !flightPack || !aimPivot) return;
            Material accent = hero.IsValkyrie
                ? (manager.valkyrieShotMat ? manager.valkyrieShotMat : manager.accentGoldMat)
                : (manager.animalShotMat ? manager.animalShotMat : manager.accentGoldMat);
            if (accent)
            {
                foreach (var r in flightPack.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = accent;
            }

            Color primary = hero.IsValkyrie
                ? new Color(1.00f, 0.80f, 0.24f, 0.92f)
                : new Color(0.24f, 0.96f, 1.00f, 0.92f);
            Color glow = new Color(primary.r, primary.g, primary.b, 0.50f);
            Color core = Color.Lerp(primary, Color.white, 0.65f);
            core.a = 0.98f;

            ApplyLineTint(aimArrowGlow, glow, new Color(primary.r, primary.g, primary.b, 0.85f));
            ApplyLineTint(aimArrowCore, core, Color.white);
            ApplyLineTint(aimShaftGlow, new Color(primary.r, primary.g, primary.b, 0.15f), new Color(primary.r, primary.g, primary.b, 0.72f));
            ApplyLineTint(aimShaftCore, new Color(core.r, core.g, core.b, 0.25f), Color.white);

            if (aimSparks)
            {
                var main = aimSparks.main;
                main.startColor = new ParticleSystem.MinMaxGradient(core, primary);
            }
        }

        static void ApplyLineTint(LineRenderer lr, Color start, Color end)
        {
            if (!lr) return;
            lr.startColor = start;
            lr.endColor = end;
        }

        void LateUpdate()
        {
            if (!hero || !modelRoot) return;

            // Trigger Sci-Fi Death disintegration or matching Reverse Holographic Revive!
            if (hero.IsDown && !wasDown)
            {
                wasDown = true;
                if (deathEffect) deathEffect.BeginDeath(modelRoot.transform, humanoid, hero.IsValkyrie);
            }
            else if (!hero.IsDown && wasDown)
            {
                wasDown = false;
                if (deathEffect) deathEffect.BeginRevive(modelRoot.transform, humanoid, hero.IsValkyrie);
            }

            if (hero.IsDown)
            {
                if (flightPack) flightPack.SetActive(false);
                if (aimPivot) aimPivot.gameObject.SetActive(false);
                if (comboAura) comboAura.SetActive(false);
                UpdateAnimator();
                return;
            }

            bool flying = hero.IsFlying && !hero.IsDown;
            bool hasOwnWings = hero.IsValkyrie && humanoid && (humanoid.leftWing || humanoid.rightWing);
            flightPack.SetActive(flying && !hasOwnWings);
            aimPivot.gameObject.SetActive(flying);

            float offset = humanoid ? humanoid.facingYawOffset : 0f;

            if (flying)
            {
                aimPivot.localRotation = Quaternion.Euler(0f, 0f, hero.AimAngleDeg);
                if (aimArrowRoot)
                {
                    float pulse = Mathf.Sin(Time.time * 7.5f + hero.id) * 0.08f;
                    float kick = hero.AttackAge < 0.14f ? (1f - hero.AttackAge / 0.14f) * 0.22f : 0f;
                    float chargeBoost = hero.IsAnimal ? hero.ChargeProgress * 0.20f : 0f;
                    aimArrowRoot.localPosition = new Vector3(pulse + kick, 0f, 0f);
                    aimArrowRoot.localScale = Vector3.one * (1f + chargeBoost + kick * 0.65f);
                }
                float wingFlap = Mathf.Sin(Time.time * 14f + hero.id) * 14f;
                flightPack.transform.localRotation = Quaternion.Euler(0f, 0f, wingFlap * 0.25f);

                Vector2 aim = hero.AimDirection;
                float yaw = (aim.x >= -0.05f ? 90f : -90f) + offset;
                float tiltPitch = -aim.y * 28f;
                modelRoot.transform.localRotation = Quaternion.Euler(tiltPitch, yaw, 0f);
                modelRoot.transform.localPosition = Vector3.zero;
            }
            else
            {
                float yaw = hero.IsClimbing ? (0f + offset) : ((hero.Facing >= 0f ? 90f : -90f) + offset);
                float crouchRecoil = (hero.IsCrouching && hero.AttackAge < 0.14f) ? -8f : 0f;
                modelRoot.transform.localRotation = Quaternion.Euler(crouchRecoil, yaw, 0f);
                modelRoot.transform.localPosition = hero.IsClimbing
                    ? new Vector3(0f, Mathf.Abs(Mathf.Sin(hero.transform.position.y * 3.8f)) * 0.045f, 0.06f)
                    : Vector3.zero;
            }

            UpdateAnimator();

            if (hero.IsClimbing && humanoid && humanoid.animator)
                ApplyProceduralLadderClimbPose(humanoid.animator);

            if (humanoid && (humanoid.leftWing || humanoid.rightWing))
                humanoid.AnimateWings(flying || hero.IsGliding, Mathf.Clamp01(hero.MoveSpeed / 6f));

            // Hexagonal Energy Shield ONLY renders when you ACTUALLY have Shield active (Combo [C] or Shield Item armor > 0)!
            // NEVER turns on during normal post-hit invulnerability (ImmuneUntil) so taking damage never looks like a shield!
            bool comboShield = manager.ComboActive && !hero.IsDown;
            bool armorShield = !hero.IsDown && hero.armor > 0;
            bool shieldHitFlash = !hero.IsDown && (Time.time - hero.LastShieldHitAt) < 0.28f;
            bool showShield = comboShield || armorShield;
            comboAura.SetActive(showShield);
            if (showShield && shieldRenderer)
            {
                comboAura.transform.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);
                float modeBlend = comboShield ? 1f : 0f;
                float intensity = shieldHitFlash ? 1.90f
                    : comboShield ? 1.45f
                    : Mathf.Lerp(0.75f, 1.15f, hero.armor / Mathf.Max(1f, (float)manager.config.maxValkyrieArmor));
                shieldMpb.SetFloat("_ModeBlend", modeBlend);
                shieldMpb.SetFloat("_Intensity", intensity);
                shieldRenderer.SetPropertyBlock(shieldMpb);
            }

            bool reviving = deathEffect && deathEffect.IsReviving;
            bool flash = !hero.IsDown && !reviving && Time.time < hero.ImmuneUntil && Mathf.FloorToInt(Time.time * 12f) % 2 == 0;
            bool powerBoostGlow = hero.PowerBoostLeft > 0f && !hero.IsDown && !reviving;
            bool chargedGlow = hero.IsAnimal && hero.ChargeProgress > 0.35f && !hero.IsDown && !reviving;
            if (cachedRenderers == null) cachedRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            if (!hero.IsDown && !flash && !chargedGlow && !powerBoostGlow)
            {
                foreach (var r in cachedRenderers)
                    if (r) r.SetPropertyBlock(null);
            }
            else
            {
                Color tint = hero.IsDown ? new Color(0.42f, 0.42f, 0.42f)
                           : flash ? new Color(1f, 0.52f, 0.48f)
                           : chargedGlow ? Color.Lerp(Color.white, new Color(1f, 0.94f, 0.55f), hero.ChargeProgress)
                           : new Color(1.0f, 0.88f, 0.56f);
                tintBlock.SetColor("_BaseColor", tint);
                foreach (var r in cachedRenderers)
                    if (r) r.SetPropertyBlock(tintBlock);
            }
        }

        void UpdateAnimator()
        {
            if (!humanoid || !humanoid.animator) return;
            var anim = humanoid.animator;
            if (activeAnim != anim) { activeAnim = anim; currentState = null; }

            bool airborne = hero.Airborne && !hero.IsFlying && !hero.IsClimbing;
            if (!wasAirborne && airborne) jumpStartUntil = Time.time + 0.16f;
            if (wasAirborne && !airborne) landUntil = Time.time + 0.22f;
            wasAirborne = airborne;

            bool attacked = lastAttackSerial != hero.AttackSerial;
            lastAttackSerial = hero.AttackSerial;
            bool doubleJumped = lastDoubleJumpSerial != hero.DoubleJumpSerial;
            lastDoubleJumpSerial = hero.DoubleJumpSerial;
            bool moving = hero.MoveSpeed > 0.18f;
            bool animalBowAim = hero.IsAnimal && hero.ChargeProgress > 0.08f && anim.HasState(0, Animator.StringToHash("BowAim"));

            string clip;
            if (hero.IsDown) clip = "Down";
            else if (hero.IsClimbing) clip = "Idle"; // Driven cleanly by procedural Humanoid ladder-climb bones in LateUpdate!
            else if (hero.IsFlying) clip = hero.AttackAge < 0.24f ? (hero.LastAttackWasCharged ? "ChargedShoot" : "Shoot") : "FlightIdle";
            else if (hero.IsGliding) clip = hero.AttackAge < 0.24f ? "Shoot" : "Glide";
            else if (hero.IsCrouching) clip = moving ? "CrouchWalk" : "CrouchIdle";
            else if (hero.AttackAge < 0.26f) clip = hero.LastAttackWasCharged ? "ChargedShoot" : "Shoot";
            else if (animalBowAim && !airborne) clip = "BowAim";
            else if (hero.LastHitAge < 0.22f) clip = "Hit";
            else if (airborne) clip = (Time.time < jumpStartUntil && anim.HasState(0, Animator.StringToHash("JumpStart"))) ? "JumpStart" : "Jump";
            else if (Time.time < landUntil) clip = "Land";
            else if (moving) clip = hero.MoveSpeed > 6.5f ? "Run" : "Walk";
            else clip = "Idle";

            anim.speed = 1f;
            bool forceRestart = !hero.IsDown && ((attacked && !hero.IsCrouching && hero.AttackAge < 0.20f) || (doubleJumped && clip == "Jump"));
            if (currentState != clip || forceRestart)
            {
                if (currentState == null || doubleJumped) anim.Play(clip, 0, 0f);
                else anim.CrossFadeInFixedTime(clip, 0.07f, 0, 0f);
                currentState = clip;
            }
        }

        // Rig-independent procedural Humanoid ladder-climbing pose driven directly by vertical height (up, down, or paused on a rung!)
        void ApplyProceduralLadderClimbPose(Animator anim)
        {
            if (!anim || !anim.isHuman) return;

            float phase = hero.transform.position.y * 3.8f;
            float s = Mathf.Sin(phase);          // -1 .. +1 alternating rung cycle
            float lArmReach = 0.5f + 0.5f * s;   // 0 = pulling low, 1 = reaching high
            float rArmReach = 1f - lArmReach;
            float lLegStep  = 1f - lArmReach;    // natural contralateral gait (left leg steps up as right arm reaches!)
            float rLegStep  = lArmReach;

            Vector3 pitchAxis = modelRoot.transform.right;
            Vector3 rollAxis  = modelRoot.transform.forward;

            RotateBoneWorld(anim, HumanBodyBones.Spine, pitchAxis, 8f);
            RotateBoneWorld(anim, HumanBodyBones.Spine, rollAxis, s * 4.5f);
            RotateBoneWorld(anim, HumanBodyBones.Chest, pitchAxis, 5f);
            RotateBoneWorld(anim, HumanBodyBones.Head, pitchAxis, -14f); // Look slightly up the ladder

            // Arms reaching forward & upward onto rungs, bending elbows as they pull down
            RotateBoneWorld(anim, HumanBodyBones.LeftUpperArm,  pitchAxis, Mathf.Lerp(-76f, -146f, lArmReach));
            RotateBoneWorld(anim, HumanBodyBones.LeftLowerArm,  pitchAxis, Mathf.Lerp(-58f, -18f,  lArmReach));
            RotateBoneWorld(anim, HumanBodyBones.RightUpperArm, pitchAxis, Mathf.Lerp(-76f, -146f, rArmReach));
            RotateBoneWorld(anim, HumanBodyBones.RightLowerArm, pitchAxis, Mathf.Lerp(-58f, -18f,  rArmReach));

            // Legs stepping cleanly onto alternating rungs (thigh lifts forward/up, knee bends backward)
            RotateBoneWorld(anim, HumanBodyBones.LeftUpperLeg,  pitchAxis, Mathf.Lerp(-14f, -66f, lLegStep));
            RotateBoneWorld(anim, HumanBodyBones.LeftLowerLeg,  pitchAxis, Mathf.Lerp(16f,  72f,  lLegStep));
            RotateBoneWorld(anim, HumanBodyBones.RightUpperLeg, pitchAxis, Mathf.Lerp(-14f, -66f, rLegStep));
            RotateBoneWorld(anim, HumanBodyBones.RightLowerLeg, pitchAxis, Mathf.Lerp(16f,  72f,  rLegStep));
        }

        static void RotateBoneWorld(Animator anim, HumanBodyBones boneId, Vector3 worldAxis, float degrees)
        {
            Transform b = anim.GetBoneTransform(boneId);
            if (!b) return;
            b.rotation = Quaternion.AngleAxis(degrees, worldAxis) * b.rotation;
        }
    }
}
