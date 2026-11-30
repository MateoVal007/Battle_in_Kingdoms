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
        float landUntil;

        // Flight & 360-degree Forgotten Worlds aim visuals
        GameObject flightPack;
        Transform aimPivot;
        Transform satelliteOrb;
        GameObject comboAura;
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

            // 360-degree orbiting Satellite + Aim Pointer (Forgotten Worlds signature!)
            aimPivot = new GameObject("Mira 360").transform;
            aimPivot.SetParent(transform, false);
            aimPivot.localPosition = new Vector3(0f, 1.0f, 0f);

            var sat = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sat.name = "Satelite Orbital";
            Destroy(sat.GetComponent<Collider>());
            sat.transform.SetParent(aimPivot, false);
            sat.transform.localPosition = new Vector3(1.15f, 0f, 0f);
            sat.transform.localScale = Vector3.one * 0.34f;
            if (manager.accentGoldMat) sat.GetComponent<Renderer>().sharedMaterial = manager.accentGoldMat;
            satelliteOrb = sat.transform;

            var pointer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pointer.name = "Puntero 360";
            Destroy(pointer.GetComponent<Collider>());
            pointer.transform.SetParent(aimPivot, false);
            pointer.transform.localPosition = new Vector3(1.65f, 0f, 0f);
            pointer.transform.localScale = new Vector3(0.55f, 0.09f, 0.09f);
            aimPivot.gameObject.SetActive(false);

            comboAura = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            comboAura.name = "Aura Combinada";
            Destroy(comboAura.GetComponent<Collider>());
            comboAura.transform.SetParent(transform, false);
            comboAura.transform.localPosition = Vector3.up;
            comboAura.transform.localScale = Vector3.one * 2.15f;
            if (manager.flightAuraMat) comboAura.GetComponent<Renderer>().sharedMaterial = manager.flightAuraMat;
            comboAura.SetActive(false);
        }

        void RefreshAccentMaterials()
        {
            if (!manager || !flightPack || !aimPivot) return;
            Material accent = hero.IsValkyrie
                ? (manager.valkyrieShotMat ? manager.valkyrieShotMat : manager.accentGoldMat)
                : (manager.animalShotMat ? manager.animalShotMat : manager.accentGoldMat);
            if (!accent) return;

            foreach (var r in flightPack.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = accent;
            var ptr = aimPivot.Find("Puntero 360");
            if (ptr)
            {
                var r = ptr.GetComponent<Renderer>();
                if (r) r.sharedMaterial = accent;
            }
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
                float wingFlap = Mathf.Sin(Time.time * 14f + hero.id) * 14f;
                flightPack.transform.localRotation = Quaternion.Euler(0f, 0f, wingFlap * 0.25f);
                if (satelliteOrb) satelliteOrb.Rotate(0f, 180f * Time.deltaTime, 90f * Time.deltaTime);

                Vector2 aim = hero.AimDirection;
                float yaw = (aim.x >= -0.05f ? 90f : -90f) + offset;
                float tiltPitch = -aim.y * 28f;
                modelRoot.transform.localRotation = Quaternion.Euler(tiltPitch, yaw, 0f);
                modelRoot.transform.localPosition = Vector3.zero;
            }
            else
            {
                float yaw = hero.IsClimbing ? 0f : ((hero.Facing >= 0f ? 90f : -90f) + offset);
                float crouchRecoil = (hero.IsCrouching && hero.AttackAge < 0.14f) ? -8f : 0f;
                modelRoot.transform.localRotation = Quaternion.Euler(crouchRecoil, yaw, 0f);
                modelRoot.transform.localPosition = Vector3.zero;
            }

            UpdateAnimator();

            if (humanoid && (humanoid.leftWing || humanoid.rightWing))
                humanoid.AnimateWings(flying || hero.IsGliding, Mathf.Clamp01(hero.MoveSpeed / 6f));

            comboAura.SetActive((manager.ComboActive || hero.PowerBoostLeft > 0f) && !hero.IsDown);

            bool reviving = deathEffect && deathEffect.IsReviving;
            bool flash = !hero.IsDown && !reviving && Time.time < hero.ImmuneUntil && Mathf.FloorToInt(Time.time * 12f) % 2 == 0;
            bool chargedGlow = hero.IsAnimal && hero.ChargeProgress > 0.35f && !hero.IsDown && !reviving;
            if (cachedRenderers == null) cachedRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            if (!hero.IsDown && !flash && !chargedGlow)
            {
                foreach (var r in cachedRenderers)
                    if (r) r.SetPropertyBlock(null);
            }
            else
            {
                Color tint = hero.IsDown ? new Color(0.42f, 0.42f, 0.42f)
                           : flash ? new Color(1f, 0.52f, 0.48f)
                           : Color.Lerp(Color.white, new Color(1f, 0.94f, 0.55f), hero.ChargeProgress);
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
            if (wasAirborne && !airborne) landUntil = Time.time + 0.18f;
            wasAirborne = airborne;

            bool attacked = lastAttackSerial != hero.AttackSerial;
            lastAttackSerial = hero.AttackSerial;
            bool doubleJumped = lastDoubleJumpSerial != hero.DoubleJumpSerial;
            lastDoubleJumpSerial = hero.DoubleJumpSerial;
            bool moving = hero.MoveSpeed > 0.18f;

            string clip;
            if (hero.IsDown) clip = "Down";
            else if (hero.IsClimbing) clip = "Climb";
            else if (hero.IsFlying) clip = hero.AttackAge < 0.24f ? (hero.LastAttackWasCharged ? "ChargedShoot" : "Shoot") : "FlightIdle";
            else if (hero.IsGliding) clip = hero.AttackAge < 0.24f ? "Shoot" : "Glide";
            else if (hero.IsCrouching) clip = moving ? "CrouchWalk" : "CrouchIdle";
            else if (hero.AttackAge < 0.26f) clip = hero.LastAttackWasCharged ? "ChargedShoot" : "Shoot";
            else if (hero.LastHitAge < 0.22f) clip = "Hit";
            else if (airborne) clip = "Jump";
            else if (Time.time < landUntil) clip = "Land";
            else if (moving) clip = hero.MoveSpeed > 6.5f ? "Run" : "Walk";
            else clip = "Idle";

            anim.speed = (hero.IsClimbing && hero.MoveSpeed < 0.08f) ? 0f : 1f;
            bool forceRestart = !hero.IsDown && ((attacked && !hero.IsCrouching && hero.AttackAge < 0.20f) || (doubleJumped && clip == "Jump"));
            if (currentState != clip || forceRestart)
            {
                if (currentState == null || doubleJumped) anim.Play(clip, 0, 0f);
                else anim.CrossFadeInFixedTime(clip, 0.07f, 0, 0f);
                currentState = clip;
            }
        }
    }
}
