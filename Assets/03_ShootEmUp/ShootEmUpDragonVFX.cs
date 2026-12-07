using System.Collections.Generic;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    /// <summary>
    /// Drives the rigged 3D BossDragon's Animator clips (Fly_Idle, Attack_FireBreath,
    /// Attack_RoarBarrage, Hit_Hurt, Death) plus GPU-shader Inferno Breath cone,
    /// molten wingtip/tail/mouth auras, Enrage Phase 2 overdrive, and Hellfire Shockwave rings!
    /// </summary>
    public sealed class ShootEmUpDragonVFX : MonoBehaviour
    {
        Animator animator;
        Transform jawBone, headBone, chestBone, wingLTip, wingRTip, tailTip;

        Transform breathRoot;
        Renderer breathOuterRenderer, breathInnerRenderer;
        MaterialPropertyBlock breathOuterMpb, breathInnerMpb;

        Renderer mouthOrbRenderer, chestAuraRenderer;
        readonly List<Renderer> tipAuraRenderers = new List<Renderer>();
        MaterialPropertyBlock auraMpb;
        Light mouthLight;

        string currentState = "";
        float breathTargetIntensity;
        float breathCurrentIntensity;
        float breathHoldUntil;
        float attackAnimUntil;
        float hitAnimUntil;
        float nextHitAnimAt;
        bool isDead;
        bool wasEnraged;
        float enrageBlend;
        float nextWingFlapSfxAt;
        Vector2 breathAimDir = Vector2.left;

        static Mesh cachedConeMesh;
        static Material cachedBreathMat;
        static Material cachedAuraMat;

        public Transform JawTransform => jawBone ? jawBone : (headBone ? headBone : transform);

        void Awake()
        {
            animator = GetComponentInChildren<Animator>(true);
            FindBones();
            BuildVfxHierarchy();
        }

        void FindBones()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t) continue;
                string n = t.name;
                if (n == "Jaw") jawBone = t;
                else if (n == "Head") headBone = t;
                else if (n == "Chest") chestBone = t;
                else if (n == "Wing_L_Tip") wingLTip = t;
                else if (n == "Wing_R_Tip") wingRTip = t;
                else if (n == "Tail4") tailTip = t;
            }
        }

        void BuildVfxHierarchy()
        {
            breathOuterMpb = new MaterialPropertyBlock();
            breathInnerMpb = new MaterialPropertyBlock();
            auraMpb = new MaterialPropertyBlock();

            var breathMat = GetBreathMaterial();
            var auraMat = GetAuraMaterial();
            var coneMesh = GetOrCreateFlameConeMesh();

            // 1. Volumetric 2-layer Inferno Breath Cone anchored to the Dragon's Jaw!
            var mouthAnchor = jawBone ? jawBone : (headBone ? headBone : transform);
            breathRoot = new GameObject("DragonInfernoBreath").transform;
            breathRoot.SetParent(mouthAnchor, false);
            breathRoot.localPosition = Vector3.zero;

            if (breathMat && coneMesh)
            {
                // Bone space inherits DragonModel's 15.5x scale -> compact crisp flame plume (~3.7m long, never swallows the dragon!)
                breathOuterRenderer = CreateConeLayer(breathRoot, "FlameConeOuter", coneMesh, breathMat, new Vector3(0.045f, 0.24f, 0.045f));
                breathInnerRenderer = CreateConeLayer(breathRoot, "FlameConeInner", coneMesh, breathMat, new Vector3(0.022f, 0.17f, 0.022f));
            }

            // 2. Crisp Charge Orb inside the Dragon's Mouth + subtle wingtip/tail embers (never obscuring the 3D dragon!)
            if (auraMat)
            {
                mouthOrbRenderer = CreateAuraQuad(mouthAnchor, "MouthChargeOrb", auraMat, 0.032f);
                if (chestBone)
                    chestAuraRenderer = CreateAuraQuad(chestBone, "ChestMoltenAura", auraMat, 0.042f);
                if (wingLTip) tipAuraRenderers.Add(CreateAuraQuad(wingLTip, "WingLFlame", auraMat, 0.024f));
                if (wingRTip) tipAuraRenderers.Add(CreateAuraQuad(wingRTip, "WingRFlame", auraMat, 0.024f));
                if (tailTip)  tipAuraRenderers.Add(CreateAuraQuad(tailTip,  "TailFlame",  auraMat, 0.028f));
            }

            var lightGo = new GameObject("DragonMouthFireLight");
            lightGo.transform.SetParent(mouthAnchor, false);
            lightGo.transform.localPosition = Vector3.zero;
            mouthLight = lightGo.AddComponent<Light>();
            mouthLight.type = LightType.Point;
            mouthLight.color = new Color(1.0f, 0.45f, 0.08f);
            mouthLight.range = 10f;
            mouthLight.intensity = 1.6f;
        }

        Renderer CreateConeLayer(Transform parent, string name, Mesh mesh, Material mat, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        Renderer CreateAuraQuad(Transform parent, string name, Material mat, float scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        public void TriggerFireBreath(Vector2 aimDir, bool isBarrage, bool enraged)
        {
            if (isDead) return;
            BattleSoundManager.Play(BattleSfx.DragonFire, enraged ? 1.0f : 0.90f, 0.05f, 0.25f);
            BattleSoundManager.Play(isBarrage ? BattleSfx.DragonSound2 : BattleSfx.DragonSound1, 0.85f, 0.06f, 0.8f);
            breathAimDir = aimDir.sqrMagnitude > 0.01f ? aimDir.normalized : Vector2.left;
            breathHoldUntil = Time.time + (isBarrage ? 0.95f : 0.72f);
            breathTargetIntensity = enraged ? 2.4f : 1.85f;
            attackAnimUntil = Time.time + (isBarrage ? 1.55f : 1.35f);
            PlayState(isBarrage ? "Attack_RoarBarrage" : "Attack_FireBreath", 0.08f, true);
        }

        public void TriggerHit()
        {
            if (isDead) return;
            if (Time.time < attackAnimUntil - 0.15f) return; // Don't cancel mid-breath roar!
            if (Time.time < nextHitAnimAt) return; // Occasional stagger only, never stunlock!
            nextHitAnimAt = Time.time + 4.2f;
            hitAnimUntil = Time.time + 0.48f;
            PlayState("Hit_Hurt", 0.06f, true);
        }

        public void TriggerDeath(Vector3 worldCenter)
        {
            if (isDead) return;
            isDead = true;
            // Immediately cut ALL active dragon roars, fire breath, and wing-flapping SFX the instant it dies!
            BattleSoundManager.StopSfx(
                BattleSfx.FlappingWingsDragon,
                BattleSfx.DragonFire,
                BattleSfx.DragonSound1,
                BattleSfx.DragonSound2);
            BattleSoundManager.Play(BattleSfx.ExplosionBomb, 0.92f, 0.04f, 0.05f);
            breathHoldUntil = 0f;
            breathTargetIntensity = 0f;
            PlayState("Death", 0.08f, true);
            SpawnHellfireShockwave(worldCenter, 11.5f, 0.95f, true);
            SpawnHellfireShockwave(worldCenter + new Vector3(-0.6f, 0.4f, -0.4f), 7.8f, 0.65f, false);
        }

        public void ResetVisual()
        {
            isDead = false;
            wasEnraged = false;
            enrageBlend = 0f;
            breathCurrentIntensity = 0f;
            breathTargetIntensity = 0f;
            breathHoldUntil = 0f;
            attackAnimUntil = 0f;
            hitAnimUntil = 0f;
            currentState = "";
            PlayState("Fly_Idle", 0.05f, true);
        }

        public void SyncState(bool windingUp, bool enraged, Vector2 aimDir, float dt)
        {
            if (isDead || !gameObject.activeInHierarchy)
            {
                breathCurrentIntensity = Mathf.MoveTowards(breathCurrentIntensity, 0f, dt * 8f);
                return;
            }
            if (Time.time >= nextWingFlapSfxAt)
            {
                nextWingFlapSfxAt = Time.time + (enraged ? 1.45f : 1.85f);
                BattleSoundManager.Play(BattleSfx.FlappingWingsDragon, 0.45f, 0.06f, 0.8f);
            }
            if (enraged && !wasEnraged && !isDead)
            {
                wasEnraged = true;
                BattleSoundManager.Play(BattleSfx.DragonSound2, 1.0f, 0.03f, 0.2f);
                SpawnHellfireShockwave(transform.position, 9.5f, 0.75f, true);
            }

            enrageBlend = Mathf.MoveTowards(enrageBlend, enraged ? 1f : 0f, dt * 1.8f);
            if (aimDir.sqrMagnitude > 0.01f)
                breathAimDir = Vector2.Lerp(breathAimDir, aimDir.normalized, Mathf.Clamp01(dt * 9f)).normalized;

            if (!isDead)
            {
                if (Time.time >= attackAnimUntil && Time.time >= hitAnimUntil)
                    PlayState("Fly_Idle", 0.16f, false);
            }

            // Drive breath cone intensity (warm charge during windup -> full inferno roar on fire -> smooth fade)
            float desiredBreath = isDead ? 0f
                : (Time.time < breathHoldUntil) ? breathTargetIntensity
                : windingUp ? (enraged ? 0.65f : 0.45f)
                : 0f;
            breathCurrentIntensity = Mathf.MoveTowards(breathCurrentIntensity, desiredBreath, dt * (desiredBreath > breathCurrentIntensity ? 9.5f : 4.2f));

            UpdateShadersAndLights(windingUp, enraged);
        }

        void UpdateShadersAndLights(bool windingUp, bool enraged)
        {
            var cam = Camera.main;
            Quaternion billboard = cam ? cam.transform.rotation : Quaternion.identity;

            // Aim the flame cone strictly along the 2D breath aim direction from the Jaw bone!
            if (breathRoot)
            {
                bool active = breathCurrentIntensity > 0.02f;
                breathRoot.gameObject.SetActive(active);
                if (active)
                {
                    Vector3 worldDir = new Vector3(breathAimDir.x, breathAimDir.y, 0f).normalized;
                    breathRoot.rotation = Quaternion.FromToRotation(Vector3.up, worldDir);
                    float pulse = 0.92f + Mathf.Sin(Time.time * 28f) * 0.10f;
                    float lenScale = Mathf.Lerp(0.42f, enraged ? 1.25f : 1.0f, Mathf.Clamp01(breathCurrentIntensity * 0.55f));
                    breathRoot.localScale = new Vector3(pulse, lenScale, pulse);

                    if (breathOuterRenderer)
                    {
                        breathOuterMpb.SetFloat("_Intensity", breathCurrentIntensity);
                        breathOuterMpb.SetFloat("_Enrage", enrageBlend);
                        breathOuterRenderer.SetPropertyBlock(breathOuterMpb);
                    }
                    if (breathInnerRenderer)
                    {
                        breathInnerMpb.SetFloat("_Intensity", breathCurrentIntensity * 1.35f);
                        breathInnerMpb.SetFloat("_Enrage", enrageBlend * 0.4f);
                        breathInnerRenderer.SetPropertyBlock(breathInnerMpb);
                    }
                }
            }

            // Billboarded glowing magma auras on mouth, chest, wingtips & tail (compact & crisp!)
            float auraPulse = 0.85f + Mathf.Sin(Time.time * (enraged ? 14f : 7f)) * 0.15f;
            if (mouthOrbRenderer)
            {
                float mouthInt = isDead ? 0f : (Time.time < breathHoldUntil ? 1.85f : windingUp ? 1.35f : (0.35f + enrageBlend * 0.35f));
                mouthOrbRenderer.transform.rotation = billboard;
                mouthOrbRenderer.transform.localScale = Vector3.one * (0.024f + mouthInt * 0.016f) * auraPulse;
                auraMpb.SetFloat("_Intensity", mouthInt);
                auraMpb.SetFloat("_Enrage", enrageBlend);
                auraMpb.SetFloat("_RingMode", 0f);
                mouthOrbRenderer.SetPropertyBlock(auraMpb);
            }

            if (chestAuraRenderer)
            {
                float chestInt = isDead ? 0f : (0.28f + enrageBlend * 0.65f) * auraPulse;
                chestAuraRenderer.transform.rotation = billboard;
                auraMpb.SetFloat("_Intensity", chestInt);
                auraMpb.SetFloat("_Enrage", enrageBlend);
                auraMpb.SetFloat("_RingMode", 0f);
                chestAuraRenderer.SetPropertyBlock(auraMpb);
            }

            float tipInt = isDead ? 0f : (0.30f + enrageBlend * 0.70f) * auraPulse;
            for (int i = 0; i < tipAuraRenderers.Count; i++)
            {
                var r = tipAuraRenderers[i];
                if (!r) continue;
                r.transform.rotation = billboard;
                auraMpb.SetFloat("_Intensity", tipInt);
                auraMpb.SetFloat("_Enrage", enrageBlend);
                auraMpb.SetFloat("_RingMode", 0f);
                r.SetPropertyBlock(auraMpb);
            }

            if (mouthLight)
            {
                mouthLight.color = Color.Lerp(new Color(1.0f, 0.48f, 0.10f), new Color(1.0f, 0.14f, 0.36f), enrageBlend * 0.7f);
                mouthLight.intensity = isDead ? 0f : (1.5f + breathCurrentIntensity * 2.4f + enrageBlend * 1.2f) * auraPulse;
                mouthLight.range = 9f + breathCurrentIntensity * 4.5f;
            }
        }

        void PlayState(string stateName, float fade, bool forceRestart)
        {
            if (!animator || !animator.runtimeAnimatorController) return;
            if (!forceRestart && currentState == stateName) return;
            int hash = Animator.StringToHash(stateName);
            if (!animator.HasState(0, hash)) return;
            currentState = stateName;
            animator.CrossFadeInFixedTime(hash, fade, 0, 0f);
        }

        public static void SpawnHellfireShockwave(Vector3 worldPos, float maxScale, float duration, bool enraged)
        {
            var mat = GetAuraMaterial();
            if (!mat) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "DragonHellfireShockwave";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = worldPos + new Vector3(0f, 0f, -0.35f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var fx = go.AddComponent<DragonShockwaveRunner>();
            fx.Init(mr, maxScale, duration, enraged ? 1f : 0f);
        }

        static Material GetBreathMaterial()
        {
            if (cachedBreathMat) return cachedBreathMat;
            cachedBreathMat = Resources.Load<Material>("VFX/DragonInfernoBreath");
            if (!cachedBreathMat)
            {
                var sh = Shader.Find("BattleInKingdoms/Dragon Inferno Breath");
                if (sh) cachedBreathMat = new Material(sh);
            }
            return cachedBreathMat;
        }

        static Material GetAuraMaterial()
        {
            if (cachedAuraMat) return cachedAuraMat;
            cachedAuraMat = Resources.Load<Material>("VFX/DragonMoltenAura");
            if (!cachedAuraMat)
            {
                var sh = Shader.Find("BattleInKingdoms/Dragon Molten Aura");
                if (sh) cachedAuraMat = new Material(sh);
            }
            return cachedAuraMat;
        }

        static Mesh GetOrCreateFlameConeMesh()
        {
            if (cachedConeMesh) return cachedConeMesh;
            const int segs = 20;
            const int rings = 8;
            var verts = new Vector3[(rings + 1) * (segs + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[rings * segs * 6];

            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                // Tapered roaring flame plume: narrow at mouth (0.10), widens into roaring billow (0.85), soft tip (0.55)
                float radius = Mathf.Lerp(0.08f, 0.78f, Mathf.Pow(v, 0.72f)) * (1f - 0.25f * v * v);
                float y = v;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float cz = Mathf.Sin(ang);
                    verts[vi] = new Vector3(cx * radius, y, cz * radius);
                    norms[vi] = new Vector3(cx, 0.15f, cz).normalized;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + stride;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            cachedConeMesh = new Mesh { name = "DragonInfernoConeMesh" };
            cachedConeMesh.vertices = verts;
            cachedConeMesh.normals = norms;
            cachedConeMesh.uv = uvs;
            cachedConeMesh.triangles = tris;
            cachedConeMesh.RecalculateBounds();
            return cachedConeMesh;
        }
    }

    sealed class DragonShockwaveRunner : MonoBehaviour
    {
        Renderer mr;
        MaterialPropertyBlock mpb;
        float maxScale, duration, enrage, age;

        public void Init(Renderer renderer, float scale, float dur, float enr)
        {
            mr = renderer;
            maxScale = scale;
            duration = Mathf.Max(0.15f, dur);
            enrage = enr;
            mpb = new MaterialPropertyBlock();
            transform.localScale = Vector3.one * 0.6f;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            if (t >= 1f) { Destroy(gameObject); return; }

            var cam = Camera.main;
            if (cam) transform.rotation = cam.transform.rotation;

            float ease = 1f - Mathf.Pow(1f - t, 2.4f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.8f, maxScale, ease);
            if (mr)
            {
                mpb.SetFloat("_Intensity", (1f - t) * 2.5f);
                mpb.SetFloat("_Enrage", enrage);
                mpb.SetFloat("_RingMode", 1f);
                mr.SetPropertyBlock(mpb);
            }
        }
    }
}
