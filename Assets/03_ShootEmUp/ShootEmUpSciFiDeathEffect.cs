using System.Collections.Generic;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Level 3 Sci-Fi Energy Overload & Plasma Disintegration death VFX + matching Reverse Holographic Reconstruction revive VFX
    // for Animal Ágil (emerald-cyan) and Valkiria (gold-cyan).
    public sealed class ShootEmUpSciFiDeathEffect : MonoBehaviour
    {
        public const float TotalDuration = 1.85f;
        public const float ReviveDuration = 1.25f;

        enum FxMode { None, Death, Revive }

        static Shader cachedDissolveShader;
        static AudioClip cachedDeathClip;
        static AudioClip cachedReviveClip;

        readonly List<Renderer> targetRenderers = new List<Renderer>();
        readonly List<Material[]> originalMaterials = new List<Material[]>();
        readonly List<Material> runtimeDissolveMats = new List<Material>();
        readonly List<Transform> scanRings = new List<Transform>();

        GameObject fxRoot;
        Transform floorPad;
        Light glowLight;
        ParticleSystem sparkSystem;
        Transform modelRoot;
        ShootEmUpHumanoidVisual humanoid;

        FxMode mode = FxMode.None;
        bool isValkyrie;
        float elapsed;
        float minY;
        float maxY;
        Quaternion savedModelRot;
        Vector3 savedModelPos;

        public bool IsPlaying => mode != FxMode.None;
        public bool IsDeathPlaying => mode == FxMode.Death;
        public bool IsReviving => mode == FxMode.Revive;

        public void BeginDeath(Transform targetModelRoot, ShootEmUpHumanoidVisual targetHumanoid, bool valkyrie)
        {
            if (mode == FxMode.Death) return;
            StartEffect(targetModelRoot, targetHumanoid, valkyrie, FxMode.Death);
        }

        public void BeginRevive(Transform targetModelRoot, ShootEmUpHumanoidVisual targetHumanoid, bool valkyrie)
        {
            StartEffect(targetModelRoot, targetHumanoid, valkyrie, FxMode.Revive);
        }

        void StartEffect(Transform targetModelRoot, ShootEmUpHumanoidVisual targetHumanoid, bool valkyrie, FxMode nextMode)
        {
            ResetVisual();
            modelRoot = targetModelRoot;
            humanoid = targetHumanoid;
            isValkyrie = valkyrie;
            elapsed = 0f;
            mode = nextMode;
            bool revive = mode == FxMode.Revive;

            if (modelRoot)
            {
                savedModelRot = modelRoot.localRotation;
                savedModelPos = modelRoot.localPosition;
            }

            if (!cachedDissolveShader)
                cachedDissolveShader = Shader.Find("BattleInKingdoms/SciFiDeathDissolve");

            Color edgeCol = revive
                ? (isValkyrie ? new Color(1.0f, 0.90f, 0.35f) * 3.0f : new Color(0.22f, 1.0f, 0.85f) * 3.0f)
                : (isValkyrie ? new Color(1.0f, 0.78f, 0.22f) * 2.8f : new Color(0.10f, 1.0f, 0.75f) * 2.8f);
            Color coreCol = revive
                ? new Color(0.92f, 1.0f, 0.98f) * 4.0f
                : (isValkyrie ? new Color(1.0f, 0.96f, 0.78f) * 3.8f : new Color(0.75f, 1.0f, 0.98f) * 3.8f);
            Color lightCol = revive
                ? (isValkyrie ? new Color(1.0f, 0.92f, 0.45f) : new Color(0.25f, 1.0f, 0.88f))
                : (isValkyrie ? new Color(1.0f, 0.80f, 0.28f) : new Color(0.15f, 1.0f, 0.78f));

            targetRenderers.Clear();
            originalMaterials.Clear();
            runtimeDissolveMats.Clear();

            minY = transform.position.y;
            maxY = transform.position.y + 2.0f;
            bool gotBounds = false;

            if (modelRoot)
            {
                foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r || r is ParticleSystemRenderer) continue;
                    r.enabled = true;
                    if (!gotBounds)
                    {
                        minY = r.bounds.min.y;
                        maxY = r.bounds.max.y;
                        gotBounds = true;
                    }
                    else
                    {
                        minY = Mathf.Min(minY, r.bounds.min.y);
                        maxY = Mathf.Max(maxY, r.bounds.max.y);
                    }

                    targetRenderers.Add(r);
                    var shared = r.sharedMaterials;
                    originalMaterials.Add(shared);

                    if (cachedDissolveShader)
                    {
                        var swapped = new Material[shared.Length];
                        for (int i = 0; i < shared.Length; i++)
                        {
                            var src = shared[i];
                            var dm = new Material(cachedDissolveShader);
                            if (src)
                            {
                                Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                                            : src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                                if (tex) dm.SetTexture("_BaseMap", tex);
                                Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                                dm.SetColor("_BaseColor", col);
                            }
                            dm.SetFloat("_DissolveY", revive ? maxY + 0.45f : minY - 0.45f);
                            dm.SetColor("_EdgeColor", edgeCol);
                            dm.SetColor("_CoreColor", coreCol);
                            dm.SetFloat("_OverloadGlow", revive ? 0.65f : 0.35f);
                            swapped[i] = dm;
                            runtimeDissolveMats.Add(dm);
                        }
                        r.materials = swapped;
                    }
                }
            }

            BuildFxObjects(lightCol, edgeCol, revive);
            PlaySynthAudio(revive);
        }

        void BuildFxObjects(Color lightCol, Color hdrCol, bool revive)
        {
            if (fxRoot) Destroy(fxRoot);
            scanRings.Clear();

            fxRoot = new GameObject(revive ? "SciFiReviveVFX" : "SciFiDeathVFX");
            fxRoot.transform.position = new Vector3(transform.position.x, minY, transform.position.z);

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var ringMat = new Material(unlit ? unlit : Shader.Find("Sprites/Default"));
            ringMat.SetColor("_BaseColor", hdrCol);
            runtimeDissolveMats.Add(ringMat);

            floorPad = CreateEnergyRing(fxRoot.transform, "OverloadFloorRing", 0.72f, 0.032f, ringMat);
            floorPad.localPosition = new Vector3(0f, 0.04f, 0f);

            for (int i = 0; i < 3; i++)
            {
                var ring = CreateEnergyRing(fxRoot.transform, $"ScanRing_{i}", 0.62f + i * 0.06f, 0.025f, ringMat);
                ring.localPosition = new Vector3(0f, revive ? (maxY - minY) : 0.05f, 0f);
                scanRings.Add(ring);
            }

            var lgo = new GameObject("PlasmaGlowLight");
            lgo.transform.SetParent(fxRoot.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.8f, -0.5f);
            glowLight = lgo.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = lightCol;
            glowLight.range = 7.0f;
            glowLight.intensity = 5.0f;

            var pgo = new GameObject("PlasmaSparks");
            pgo.transform.SetParent(fxRoot.transform, false);
            pgo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            sparkSystem = pgo.AddComponent<ParticleSystem>();
            sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparkSystem.main;
            main.playOnAwake = false;
            main.duration = revive ? ReviveDuration : TotalDuration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.88f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(lightCol, Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.35f;

            var em = sparkSystem.emission;
            em.rateOverTime = revive ? 65f : 55f;

            var shape = sparkSystem.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.48f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = sparkSystem.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(lightCol, 0.45f), new GradientColorKey(lightCol, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var pr = pgo.GetComponent<ParticleSystemRenderer>();
            if (pr)
            {
                var pmat = new Material(unlit ? unlit : Shader.Find("Sprites/Default"));
                pmat.SetColor("_BaseColor", hdrCol);
                runtimeDissolveMats.Add(pmat);
                pr.sharedMaterial = pmat;
            }
            sparkSystem.Play();
        }

        static Transform CreateEnergyRing(Transform parent, string name, float radius, float thickness, Material mat)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            const int segs = 18;
            float segLen = (2f * Mathf.PI * radius) / segs * 1.12f;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(holder, false);
                c.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                c.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                c.transform.localScale = new Vector3(thickness, thickness, segLen);
                c.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return holder;
        }

        void LateUpdate()
        {
            if (mode == FxMode.None) return;

            elapsed += Time.deltaTime;
            if (mode == FxMode.Death)
                TickDeath();
            else
                TickRevive();
        }

        void TickDeath()
        {
            float t = Mathf.Clamp01(elapsed / TotalDuration);

            float dissolveProg = Mathf.Clamp01((t - 0.14f) / 0.74f);
            float dissolveY = Mathf.Lerp(minY - 0.35f, maxY + 0.45f, dissolveProg);
            float overload = Mathf.Sin(Mathf.Clamp01(t / 0.85f) * Mathf.PI);

            foreach (var m in runtimeDissolveMats)
            {
                if (!m || !m.HasProperty("_DissolveY")) continue;
                m.SetFloat("_DissolveY", dissolveY);
                m.SetFloat("_OverloadGlow", 0.35f + overload * 0.65f);
            }

            if (modelRoot)
            {
                float arch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
                float vib = Mathf.Sin(elapsed * 42f) * (1f - t) * 4.5f;
                float lift = Mathf.Sin(Mathf.Clamp01((t - 0.12f) / 0.82f) * Mathf.PI) * 0.24f;
                modelRoot.localPosition = savedModelPos + new Vector3(0f, lift, 0f);
                modelRoot.localRotation = savedModelRot * Quaternion.Euler(-22f * arch, 0f, vib);
            }
            if (humanoid && (humanoid.leftWing || humanoid.rightWing))
                humanoid.AnimateWings(true, 1.5f);

            UpdateRingsAndLight(dissolveY, minY, t, overload);

            if (t >= 1f)
            {
                foreach (var r in targetRenderers)
                    if (r) r.enabled = false;
                if (glowLight) glowLight.intensity = 0f;
            }
        }

        void TickRevive()
        {
            float t = Mathf.Clamp01(elapsed / ReviveDuration);
            float curMinY = transform.position.y;
            float span = Mathf.Max(1.8f, maxY - minY);
            float curMaxY = curMinY + span;

            // Track hero position so holographic rings stay anchored during movement
            if (fxRoot)
                fxRoot.transform.position = new Vector3(transform.position.x, curMinY, transform.position.z);

            // Reverse sweep: holographic reconstruction from maxY+0.45 down to minY-0.35!
            float reconProg = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.05f) / 0.78f));
            float dissolveY = Mathf.Lerp(curMaxY + 0.45f, curMinY - 0.35f, reconProg);
            float pulse = Mathf.Sin(t * Mathf.PI);

            foreach (var m in runtimeDissolveMats)
            {
                if (!m || !m.HasProperty("_DissolveY")) continue;
                m.SetFloat("_DissolveY", dissolveY);
                m.SetFloat("_OverloadGlow", 0.25f + pulse * 0.85f);
            }

            // Gentle holographic materialize hover-settle easing smoothly into live gameplay!
            if (modelRoot)
            {
                float settle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.82f));
                modelRoot.localPosition = new Vector3(0f, settle * 0.28f, 0f);
            }
            if (humanoid && (humanoid.leftWing || humanoid.rightWing) && t < 0.75f)
                humanoid.AnimateWings(true, 1.25f * (1f - t));

            UpdateRingsAndLight(dissolveY, curMinY, t, pulse);

            if (t >= 1f)
                ResetVisual();
        }

        void UpdateRingsAndLight(float dissolveY, float baseY, float t, float intensityMul)
        {
            if (!fxRoot) return;
            float localWaveY = Mathf.Max(0.05f, dissolveY - baseY);
            float endFade = 1f - Mathf.Clamp01((t - 0.78f) / 0.22f);

            if (floorPad)
            {
                float ps = (0.45f + 0.85f * Mathf.Clamp01(t / 0.25f)) * Mathf.Max(0.01f, endFade);
                floorPad.localScale = new Vector3(ps, 1f, ps);
                floorPad.gameObject.SetActive(endFade > 0.02f);
            }

            for (int i = 0; i < scanRings.Count; i++)
            {
                var r = scanRings[i];
                if (!r) continue;
                float ry = Mathf.Max(0.04f, localWaveY + (i - 1) * 0.18f);
                float rs = (0.78f + 0.18f * Mathf.Sin(elapsed * 7f + i * 2f)) * Mathf.Max(0.01f, endFade);
                r.localPosition = new Vector3(0f, ry, 0f);
                r.localScale = new Vector3(rs, 1f, rs);
                r.localRotation = Quaternion.Euler(
                    Mathf.Sin(elapsed * 6f + i) * 9f,
                    elapsed * 200f + i * 60f,
                    Mathf.Cos(elapsed * 5f + i) * 9f);
                r.gameObject.SetActive(t >= 0.03f && endFade > 0.02f);
            }

            if (glowLight)
            {
                glowLight.transform.localPosition = new Vector3(0f, localWaveY, -0.55f);
                glowLight.intensity = 5.5f * intensityMul;
            }

            if (sparkSystem)
                sparkSystem.transform.localPosition = new Vector3(0f, localWaveY, 0f);
        }

        public void ResetVisual()
        {
            if (mode == FxMode.None && targetRenderers.Count == 0 && !fxRoot) return;
            bool wasDeath = mode == FxMode.Death;
            mode = FxMode.None;

            for (int i = 0; i < targetRenderers.Count; i++)
            {
                var r = targetRenderers[i];
                if (!r) continue;
                r.enabled = true;
                if (i < originalMaterials.Count && originalMaterials[i] != null)
                    r.sharedMaterials = originalMaterials[i];
            }
            targetRenderers.Clear();
            originalMaterials.Clear();

            foreach (var m in runtimeDissolveMats)
                if (m) Destroy(m);
            runtimeDissolveMats.Clear();

            if (fxRoot)
            {
                Destroy(fxRoot);
                fxRoot = null;
            }
            scanRings.Clear();

            if (modelRoot && wasDeath)
            {
                modelRoot.localPosition = savedModelPos;
                modelRoot.localRotation = savedModelRot;
            }
            else if (modelRoot)
            {
                modelRoot.localPosition = Vector3.zero;
            }
        }

        void OnDestroy() => ResetVisual();

        void PlaySynthAudio(bool revive)
        {
            if (revive)
            {
                if (!cachedReviveClip)
                {
                    int sr = 22050;
                    int len = Mathf.RoundToInt(sr * 1.15f);
                    var samples = new float[len];
                    float p1 = 0f, p2 = 0f;
                    for (int i = 0; i < len; i++)
                    {
                        float u = i / (float)len;
                        float f1 = Mathf.Lerp(220f, 660f, u * u);
                        float f2 = f1 * 1.5f;
                        p1 += (2f * Mathf.PI * f1) / sr;
                        p2 += (2f * Mathf.PI * f2) / sr;
                        float env = Mathf.Sin(Mathf.Min(1f, u / 0.14f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.15f);
                        samples[i] = (Mathf.Sin(p1) * 0.55f + Mathf.Sin(p2) * 0.32f) * env * 0.38f;
                    }
                    cachedReviveClip = AudioClip.Create("SciFiReviveChime", len, 1, sr, false);
                    cachedReviveClip.SetData(samples, 0);
                }
                AudioSource.PlayClipAtPoint(cachedReviveClip, transform.position, 0.68f);
                return;
            }

            if (!cachedDeathClip)
            {
                int sr = 22050;
                int len = Mathf.RoundToInt(sr * 1.4f);
                var samples = new float[len];
                float phase = 0f;
                var rng = new System.Random(1337);
                for (int i = 0; i < len; i++)
                {
                    float u = i / (float)len;
                    float freq = Mathf.Lerp(540f, 110f, u * u) + Mathf.Sin(u * 90f) * 65f * (1f - u);
                    phase += (2f * Mathf.PI * freq) / sr;
                    float env = Mathf.Sin(Mathf.Min(1f, u / 0.12f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.35f);
                    float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.35f;
                    samples[i] = (Mathf.Sin(phase) * 0.55f + noise) * env * 0.42f;
                }
                cachedDeathClip = AudioClip.Create("SciFiDeathOverload", len, 1, sr, false);
                cachedDeathClip.SetData(samples, 0);
            }
            AudioSource.PlayClipAtPoint(cachedDeathClip, transform.position, 0.72f);
        }
    }
}
