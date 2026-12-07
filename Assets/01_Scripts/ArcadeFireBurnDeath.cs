using System.Collections.Generic;
using UnityEngine;

// Organic real-flame mid-fall enemy death VFX (Level 1 & Level 3 ground enemies):
// Staggers briefly (~0.24s), freezes mid-fall, erupts in layered rising organic fire tongues + embers
// while dissolving the enemy bottom-to-top in bright flames (ZERO geometric cylinder tube!).
public sealed class ArcadeFireBurnDeath : MonoBehaviour
{
    public const float DefaultDuration = 0.96f;

    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    static readonly int MinYId = Shader.PropertyToID("_MinY");
    static readonly int MaxYId = Shader.PropertyToID("_MaxY");
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    static Material sharedFlameMat;
    static Texture2D sharedSoftFlameTex;

    readonly List<Renderer> trackedRenderers = new List<Renderer>();
    readonly List<Material[]> originalMaterials = new List<Material[]>();
    readonly List<Material> runtimeDissolveMats = new List<Material>();

    Animator targetAnim;
    GameObject fireRoot;
    Light fireLight;
    float duration = DefaultDuration;
    float elapsed;
    bool frozeMidFall;
    bool active;

    static Material GetFlameParticleMaterial()
    {
        if (sharedFlameMat) return sharedFlameMat;
        var resMat = Resources.Load<Material>("VFX/ArcaneSpark");
        if (resMat)
        {
            sharedFlameMat = new Material(resMat) { hideFlags = HideFlags.HideAndDontSave };
            if (!sharedSoftFlameTex) sharedSoftFlameTex = MakeSoftFlameTexture();
            if (sharedFlameMat.HasProperty("_BaseMap")) sharedFlameMat.SetTexture("_BaseMap", sharedSoftFlameTex);
            if (sharedFlameMat.HasProperty("_MainTex")) sharedFlameMat.SetTexture("_MainTex", sharedSoftFlameTex);
            return sharedFlameMat;
        }
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (sh)
        {
            sharedFlameMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            if (!sharedSoftFlameTex) sharedSoftFlameTex = MakeSoftFlameTexture();
            if (sharedFlameMat.HasProperty("_BaseMap")) sharedFlameMat.SetTexture("_BaseMap", sharedSoftFlameTex);
            if (sharedFlameMat.HasProperty("_MainTex")) sharedFlameMat.SetTexture("_MainTex", sharedSoftFlameTex);
            // Additive blending so overlapping flames glow white-hot in the core and crimson-orange at edges!
            if (sharedFlameMat.HasProperty("_Surface")) sharedFlameMat.SetFloat("_Surface", 1f);
            if (sharedFlameMat.HasProperty("_Blend")) sharedFlameMat.SetFloat("_Blend", 2f);
            sharedFlameMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            sharedFlameMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            sharedFlameMat.SetInt("_ZWrite", 0);
            sharedFlameMat.renderQueue = 3100;
        }
        return sharedFlameMat;
    }

    static Texture2D MakeSoftFlameTexture()
    {
        const int sz = 64;
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < sz; y++)
        {
            float ny = (y / (float)(sz - 1)) * 2f - 1f; // -1 bottom .. +1 top
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                // Teardrop organic flame wisp: fuller at base, tapering upward like a real licking flame!
                float widthScale = Mathf.Lerp(0.88f, 0.28f, Mathf.Clamp01((ny + 1f) * 0.5f));
                float dx = nx / Mathf.Max(0.18f, widthScale);
                float dy = (ny + 0.15f) * 0.92f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.85f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        t.Apply();
        return t;
    }

    public void Begin(GameObject visualRoot, float durationSec = DefaultDuration)
    {
        if (!visualRoot || active) return;
        duration = Mathf.Max(0.45f, durationSec);
        targetAnim = visualRoot.GetComponentInChildren<Animator>(true);

        var dissolveTmpl = Resources.Load<Material>("VFX/RastanDeathDissolve");
        Shader dissolveShader = dissolveTmpl ? dissolveTmpl.shader : Shader.Find("BattleInKingdoms/RastanDeathDissolve");

        var renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            if (renderers[i]) b.Encapsulate(renderers[i].bounds);
        float minY = b.min.y - 0.05f;
        float maxY = Mathf.Max(minY + 0.6f, b.max.y + 0.10f);

        trackedRenderers.Clear();
        originalMaterials.Clear();
        runtimeDissolveMats.Clear();

        if (dissolveShader)
        {
            foreach (var r in renderers)
            {
                if (!r) continue;
                trackedRenderers.Add(r);
                var orig = r.sharedMaterials;
                originalMaterials.Add(orig);

                var mats = new Material[orig.Length];
                for (int m = 0; m < orig.Length; m++)
                {
                    var dmat = dissolveTmpl
                        ? new Material(dissolveTmpl) { hideFlags = HideFlags.HideAndDontSave }
                        : new Material(dissolveShader) { hideFlags = HideFlags.HideAndDontSave };
                    if (orig[m])
                    {
                        if (orig[m].HasProperty(BaseMapId)) dmat.SetTexture(BaseMapId, orig[m].GetTexture(BaseMapId));
                        if (orig[m].HasProperty(BaseColorId)) dmat.SetColor(BaseColorId, orig[m].GetColor(BaseColorId));
                    }
                    dmat.SetFloat(MinYId, minY);
                    dmat.SetFloat(MaxYId, maxY);
                    dmat.SetFloat(DissolveId, 0f);
                    mats[m] = dmat;
                    runtimeDissolveMats.Add(dmat);
                }
                r.SetPropertyBlock(null);
                r.sharedMaterials = mats;
            }
        }

        SpawnOrganicFlames(b);
        elapsed = 0f;
        frozeMidFall = false;
        active = true;
    }

    void SpawnOrganicFlames(Bounds b)
    {
        fireRoot = new GameObject("EnemyOrganicFireDeath");
        fireRoot.transform.position = new Vector3(b.center.x, b.min.y + 0.15f, b.center.z);
        var mat = GetFlameParticleMaterial();

        // Layer 1: Rising licking fire tongues (bright white-gold core -> fiery orange -> deep crimson tips!)
        var flameGo = new GameObject("Flames");
        flameGo.transform.SetParent(fireRoot.transform, false);
        var ps = flameGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = duration * 0.78f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        main.maxParticles = 64;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.35f; // Buoyant upward flame lick!

        var em = ps.emission;
        em.rateOverTime = 78f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 20), new ParticleSystem.Burst(0.22f, 18) });

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(Mathf.Clamp(b.size.x, 0.5f, 1.2f), Mathf.Clamp(b.size.y * 0.65f, 0.5f, 1.4f), 0.45f);
        sh.position = new Vector3(0f, b.size.y * 0.35f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.98f, 0.72f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.60f, 0.08f), 0.32f),
                new GradientColorKey(new Color(0.95f, 0.18f, 0.02f), 0.72f),
                new GradientColorKey(new Color(0.35f, 0.04f, 0.01f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.95f, 0.14f),
                new GradientAlphaKey(0.85f, 0.58f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.22f, 1.15f),
            new Keyframe(1f, 0.12f)));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.65f;
        noise.frequency = 2.4f;
        noise.scrollSpeed = 2.5f;

        var psr = flameGo.GetComponent<ParticleSystemRenderer>();
        if (mat) psr.sharedMaterial = mat;
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();

        // Layer 2: Rising bright sparks & embers
        var emberGo = new GameObject("Embers");
        emberGo.transform.SetParent(fireRoot.transform, false);
        var eps = emberGo.AddComponent<ParticleSystem>();
        eps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var emain = eps.main;
        emain.duration = duration * 0.85f;
        emain.loop = false;
        emain.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.85f);
        emain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
        emain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        emain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.42f, 0.06f));
        emain.maxParticles = 36;
        emain.simulationSpace = ParticleSystemSimulationSpace.World;
        var eem = eps.emission;
        eem.rateOverTime = 35f;
        eem.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 14) });
        var esh = eps.shape;
        esh.shapeType = ParticleSystemShapeType.Cone;
        esh.angle = 28f;
        esh.radius = 0.38f;
        esh.rotation = new Vector3(-90f, 0f, 0f);
        var epsr = emberGo.GetComponent<ParticleSystemRenderer>();
        if (mat) epsr.sharedMaterial = mat;
        eps.Play();

        // Layer 3: Flickering warm fire light
        var lgo = new GameObject("FireLight");
        lgo.transform.SetParent(fireRoot.transform, false);
        lgo.transform.localPosition = new Vector3(0f, 0.7f, -0.75f);
        fireLight = lgo.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = new Color(1.0f, 0.48f, 0.08f);
        fireLight.range = 6.0f;
        fireLight.intensity = 5.5f;
        fireLight.shadows = LightShadows.None;

        // Auto-cleanup detached fire root so particles finish fading smoothly even after the enemy hides!
        Destroy(fireRoot, duration + 0.95f);
    }

    public void Restore()
    {
        active = false;
        if (targetAnim) targetAnim.speed = 1f;
        for (int i = 0; i < trackedRenderers.Count; i++)
        {
            if (trackedRenderers[i] && i < originalMaterials.Count && originalMaterials[i] != null)
            {
                trackedRenderers[i].SetPropertyBlock(null);
                trackedRenderers[i].sharedMaterials = originalMaterials[i];
                trackedRenderers[i].enabled = true;
            }
        }
        trackedRenderers.Clear();
        originalMaterials.Clear();
        for (int i = 0; i < runtimeDissolveMats.Count; i++)
            if (runtimeDissolveMats[i]) Destroy(runtimeDissolveMats[i]);
        runtimeDissolveMats.Clear();

        if (fireRoot) Destroy(fireRoot);
        fireRoot = null;
        fireLight = null;
    }

    void Update()
    {
        if (!active) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);

        // Stagger briefly (~0.24s) then freeze mid-fall as the organic fire flames consume the body!
        if (!frozeMidFall && elapsed >= 0.24f)
        {
            frozeMidFall = true;
            if (targetAnim) targetAnim.speed = 0f;
        }

        float dissolve = Mathf.SmoothStep(0f, 1.05f, Mathf.Clamp01((t - 0.14f) / 0.78f));
        for (int i = 0; i < runtimeDissolveMats.Count; i++)
            if (runtimeDissolveMats[i]) runtimeDissolveMats[i].SetFloat(DissolveId, dissolve);

        if (fireLight)
        {
            float flicker = 0.80f + 0.35f * Mathf.PerlinNoise(Time.time * 18f, 0.5f);
            fireLight.intensity = Mathf.Lerp(5.8f, 0f, Mathf.Clamp01((t - 0.30f) / 0.70f)) * flicker;
        }
    }

    void OnDestroy() => Restore();
}
