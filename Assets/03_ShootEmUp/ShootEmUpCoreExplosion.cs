using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Dramatic shader-driven plasma fireball + shockwave explosion for FortressCore and DragonBoss!
    public sealed class ShootEmUpCoreExplosion : MonoBehaviour
    {
        static Shader cachedExplosionShader;
        static AudioClip cachedBoomClip;

        readonly List<Material> runtimeMats = new List<Material>();
        Transform outerSphere;
        Transform innerSphere;
        Transform ringA;
        Transform ringB;
        Light flashLight;

        float elapsed;
        float duration = 2.6f;
        float baseScale = 6.5f;
        Action onFinished;
        bool finishedInvoked;

        public static ShootEmUpCoreExplosion Spawn(Vector3 position, float maxRadius = 6.8f, Color? coreAccent = null, float durationSec = 2.6f, Action onComplete = null)
        {
            var go = new GameObject("Explosion Shader Nucleo");
            go.transform.position = position;
            var fx = go.AddComponent<ShootEmUpCoreExplosion>();
            fx.baseScale = maxRadius;
            fx.duration = Mathf.Max(0.8f, durationSec);
            fx.onFinished = onComplete;
            fx.Build(coreAccent ?? new Color(0.25f, 0.92f, 1.0f));
            return fx;
        }

        void Build(Color accent)
        {
            if (!cachedExplosionShader)
                cachedExplosionShader = Shader.Find("BattleInKingdoms/SciFiCoreExplosion");

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");

            // 1. Primary boiling explosion shader sphere
            var s1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s1.GetComponent<Collider>());
            s1.name = "FireballShaderOuter";
            s1.transform.SetParent(transform, false);
            var m1 = new Material(cachedExplosionShader ? cachedExplosionShader : unlit);
            m1.SetFloat("_Progress", 0f);
            m1.SetColor("_CoreColor", new Color(3.6f, 3.8f, 4.0f, 1f));
            m1.SetColor("_MidColor", new Color(3.0f, 1.45f, 0.25f, 1f));
            m1.SetColor("_OuterColor", new Color(accent.r * 2.2f, accent.g * 0.65f, accent.b * 1.8f, 1f));
            s1.GetComponent<Renderer>().sharedMaterial = m1;
            runtimeMats.Add(m1);
            outerSphere = s1.transform;

            // 2. Inner high-energy cyan/white core sphere
            var s2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s2.GetComponent<Collider>());
            s2.name = "FireballShaderInner";
            s2.transform.SetParent(transform, false);
            var m2 = new Material(cachedExplosionShader ? cachedExplosionShader : unlit);
            m2.SetFloat("_Progress", 0f);
            m2.SetFloat("_NoiseScale", 4.6f);
            m2.SetColor("_CoreColor", new Color(4.0f, 4.0f, 4.0f, 1f));
            m2.SetColor("_MidColor", accent * 3.4f);
            m2.SetColor("_OuterColor", new Color(2.4f, 0.9f, 0.15f, 1f));
            s2.GetComponent<Renderer>().sharedMaterial = m2;
            runtimeMats.Add(m2);
            innerSphere = s2.transform;

            // 3. Expanding shockwave rings
            var rmat = new Material(unlit ? unlit : Shader.Find("Sprites/Default"));
            rmat.SetColor("_BaseColor", accent * 2.8f);
            runtimeMats.Add(rmat);
            ringA = CreateRing("ShockwaveRingA", 1.0f, 0.08f, rmat);
            ringB = CreateRing("ShockwaveRingB", 1.0f, 0.06f, rmat);
            ringB.localRotation = Quaternion.Euler(70f, 25f, 0f);

            // 4. Blinding point light pulse
            var lgo = new GameObject("ExplosionLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0f, -1.5f);
            flashLight = lgo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = Color.Lerp(new Color(1f, 0.72f, 0.35f), accent, 0.35f);
            flashLight.range = 24f;
            flashLight.intensity = 14f;

            // 5. Radial fiery plasma burst sparks
            var pgo = new GameObject("ExplosionDebrisSparks");
            pgo.transform.SetParent(transform, false);
            var ps = pgo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 14.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.48f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.30f), accent);
            main.gravityModifier = 0.25f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.0f, 75),
                new ParticleSystem.Burst(0.35f, 55),
                new ParticleSystem.Burst(0.85f, 40)
            });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;
            var pr = pgo.GetComponent<ParticleSystemRenderer>();
            if (pr) pr.sharedMaterial = rmat;
            ps.Play();

            PlayBoomAudio();
        }

        Transform CreateRing(string name, float radius, float thickness, Material mat)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(transform, false);
            const int segs = 24;
            float segLen = (2f * Mathf.PI * radius) / segs * 1.15f;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(holder, false);
                c.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                c.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                c.transform.localScale = new Vector3(thickness, segLen, thickness);
                c.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return holder;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Fast explosive expansion easing out cleanly
            float expand = 1f - Mathf.Pow(1f - t, 3.0f);
            float outerSize = Mathf.Lerp(1.2f, baseScale * 1.65f, expand);
            float innerSize = Mathf.Lerp(0.8f, baseScale * 1.05f, expand);

            if (outerSphere)
            {
                outerSphere.localScale = Vector3.one * outerSize;
                outerSphere.Rotate(24f * Time.deltaTime, 48f * Time.deltaTime, 18f * Time.deltaTime);
            }
            if (innerSphere)
            {
                innerSphere.localScale = Vector3.one * innerSize;
                innerSphere.Rotate(-36f * Time.deltaTime, 28f * Time.deltaTime, -22f * Time.deltaTime);
            }

            foreach (var m in runtimeMats)
                if (m && m.HasProperty("_Progress"))
                    m.SetFloat("_Progress", t);

            float ringFade = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
            if (ringA)
            {
                float rs = Mathf.Lerp(0.8f, baseScale * 1.55f, expand);
                ringA.localScale = Vector3.one * rs;
                ringA.Rotate(0f, 0f, 95f * Time.deltaTime);
                ringA.gameObject.SetActive(ringFade > 0.03f);
            }
            if (ringB)
            {
                float rs2 = Mathf.Lerp(0.6f, baseScale * 1.35f, Mathf.Clamp01(t * 1.25f));
                ringB.localScale = Vector3.one * rs2;
                ringB.Rotate(35f * Time.deltaTime, 85f * Time.deltaTime, 0f);
                ringB.gameObject.SetActive(ringFade > 0.03f);
            }

            if (flashLight)
                flashLight.intensity = 16f * Mathf.Pow(1f - t, 1.6f);

            if (t >= 1f)
            {
                if (!finishedInvoked)
                {
                    finishedInvoked = true;
                    onFinished?.Invoke();
                }
                Destroy(gameObject);
            }
        }

        void OnDestroy()
        {
            if (!finishedInvoked)
            {
                finishedInvoked = true;
                onFinished?.Invoke();
            }
            foreach (var m in runtimeMats)
                if (m) Destroy(m);
            runtimeMats.Clear();
        }

        void PlayBoomAudio()
        {
            if (!cachedBoomClip)
            {
                int sr = 22050;
                int len = Mathf.RoundToInt(sr * 2.2f);
                var data = new float[len];
                var rng = new System.Random(777);
                float phase = 0f;
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float u = i / (float)len;
                    float freq = Mathf.Lerp(130f, 28f, Mathf.Pow(u, 0.55f));
                    phase += (2f * Mathf.PI * freq) / sr;
                    float sub = Mathf.Sin(phase) * 0.7f;
                    float rawNoise = (float)rng.NextDouble() * 2f - 1f;
                    lp = Mathf.Lerp(lp, rawNoise, Mathf.Lerp(0.28f, 0.05f, u));
                    float env = Mathf.Min(1f, u / 0.02f) * Mathf.Pow(1f - u, 1.45f);
                    data[i] = Mathf.Clamp((sub + lp * 0.85f) * env * 0.85f, -1f, 1f);
                }
                cachedBoomClip = AudioClip.Create("SciFiCoreExplosionBoom", len, 1, sr, false);
                cachedBoomClip.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(cachedBoomClip, transform.position, 0.92f);
        }
    }
}
