using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Classic Rastan (Taito 1987) hero death animation & golden-orange fire pillar disintegration,
/// PLUS matching reverse bottom-up materialization & radiant resurrection light pillar on revive
/// for Level 1 & Level 2 heroes: Unarmored Warrior, Armored Warrior (shield-safe pose), and Mage.
/// </summary>
public sealed class VillageRastanDeathEffect : MonoBehaviour
{
    public enum Variant { BareWarrior, ArmoredWarrior, Mage }
    enum FxMode { None, Death, Revive }

    const float DeathDuration = 1.48f;
    const float ReviveDuration = 1.18f;

    FxMode mode = FxMode.None;
    float elapsed;
    Variant variant;
    Transform visualRoot;
    Vector3 visualRestLocalPos;
    bool hasSavedLocalPos;

    // Cached bone references & base rotations for non-cumulative Rastan motion
    Transform spine, chest, head;
    Transform leftUpperArm, leftLowerArm, rightUpperArm, rightLowerArm;
    Transform leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg;
    readonly Dictionary<Transform, Quaternion> savedBoneRotations = new Dictionary<Transform, Quaternion>();

    // Original renderer materials so revive/respawn restores 100% cleanly
    readonly List<Renderer> trackedRenderers = new List<Renderer>();
    readonly List<Material[]> savedSharedMaterials = new List<Material[]>();
    readonly List<Material> runtimeDissolveMats = new List<Material>();

    // Rastan pillar + embers + dynamic light
    GameObject pillarRoot;
    Renderer pillarRenderer;
    Material pillarMat;
    Light fireLight;
    float heroBaseY;
    float heroTopY;

    public bool IsPlaying => mode != FxMode.None;
    public bool IsDeathPlaying => mode == FxMode.Death;
    public bool IsReviving => mode == FxMode.Revive;

    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    static readonly int MinYId = Shader.PropertyToID("_MinY");
    static readonly int MaxYId = Shader.PropertyToID("_MaxY");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    static readonly int FillHeightId = Shader.PropertyToID("_FillHeight");
    static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    static readonly int MidColorId = Shader.PropertyToID("_MidColor");
    static readonly int OuterColorId = Shader.PropertyToID("_OuterColor");
    static readonly int FireCoreColorId = Shader.PropertyToID("_FireCoreColor");
    static readonly int FireEdgeColorId = Shader.PropertyToID("_FireEdgeColor");

    public void SyncState(bool isDown, Transform activeModelRoot, Variant heroVariant)
    {
        if (isDown)
        {
            if (mode != FxMode.Death)
                Begin(activeModelRoot, heroVariant, FxMode.Death);
        }
        else
        {
            if (mode == FxMode.Death)
                Begin(activeModelRoot, heroVariant, FxMode.Revive);
            else if (mode == FxMode.Revive && activeModelRoot && visualRoot && activeModelRoot != visualRoot)
                EndAndRestore();
        }
    }

    public void TriggerRevive(Transform targetRoot, Variant heroVariant)
    {
        Begin(targetRoot, heroVariant, FxMode.Revive);
    }

    void Begin(Transform targetRoot, Variant heroVariant, FxMode targetMode)
    {
        EndAndRestore();
        if (!targetRoot) return;

        mode = targetMode;
        elapsed = 0f;
        variant = heroVariant;
        visualRoot = targetRoot;
        visualRestLocalPos = visualRoot.localPosition;
        hasSavedLocalPos = true;

        bool revive = mode == FxMode.Revive;
        CacheBones(visualRoot);
        ApplyDissolveMaterials(visualRoot, revive);
        SpawnPillar(revive);
    }

    public void EndAndRestore()
    {
        if (mode == FxMode.None && trackedRenderers.Count == 0 && !pillarRoot) return;

        for (int i = 0; i < trackedRenderers.Count; i++)
        {
            var r = trackedRenderers[i];
            if (!r) continue;
            if (i < savedSharedMaterials.Count && savedSharedMaterials[i] != null)
                r.sharedMaterials = savedSharedMaterials[i];
            r.SetPropertyBlock(null);
            r.enabled = true;
        }
        trackedRenderers.Clear();
        savedSharedMaterials.Clear();

        for (int i = 0; i < runtimeDissolveMats.Count; i++)
            if (runtimeDissolveMats[i]) Destroy(runtimeDissolveMats[i]);
        runtimeDissolveMats.Clear();

        foreach (var kv in savedBoneRotations)
            if (kv.Key) kv.Key.localRotation = kv.Value;
        savedBoneRotations.Clear();

        if (visualRoot && hasSavedLocalPos)
            visualRoot.localPosition = visualRestLocalPos;

        if (visualRoot)
        {
            var anim = visualRoot.GetComponentInChildren<Animator>(true);
            if (anim && anim.isActiveAndEnabled)
            {
                anim.speed = 1f;
                anim.Rebind();
                anim.Update(0f);
            }
        }
        hasSavedLocalPos = false;
        visualRoot = null;

        if (pillarRoot) Destroy(pillarRoot);
        pillarRoot = null;
        pillarRenderer = null;
        fireLight = null;
        if (pillarMat) Destroy(pillarMat);
        pillarMat = null;

        spine = chest = head = null;
        leftUpperArm = leftLowerArm = rightUpperArm = rightLowerArm = null;
        leftUpperLeg = leftLowerLeg = rightUpperLeg = rightLowerLeg = null;

        mode = FxMode.None;
        elapsed = 0f;
    }

    void OnDestroy() => EndAndRestore();

    void LateUpdate()
    {
        if (mode == FxMode.None || !visualRoot) return;

        elapsed += Time.deltaTime;
        if (mode == FxMode.Death)
            TickDeath();
        else
            TickRevive();
    }

    void TickDeath()
    {
        float t = Mathf.Clamp01(elapsed / DeathDuration);

        // 1. Classic Rastan agony body pose + gentle shudder + sinking into the rising fire column
        float agonyIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.30f));
        float sinkT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.16f) / 0.92f));
        float shudder = Mathf.Sin(elapsed * 22f) * (1f - t * 0.65f);

        visualRoot.localPosition = visualRestLocalPos + new Vector3(shudder * 0.032f, -sinkT * 0.48f, 0f);
        ApplyAgonyBonePose(agonyIn, sinkT, shudder);

        // 2. Sweep URP bottom-up Rastan dissolve cleanly from feet to head (0.12s -> 1.06s)
        float dissolveT = Mathf.Clamp01((elapsed - 0.12f) / 0.94f);
        float minY = heroBaseY - 0.08f;
        float maxY = heroTopY + 0.05f;
        for (int i = 0; i < runtimeDissolveMats.Count; i++)
        {
            var m = runtimeDissolveMats[i];
            if (!m) continue;
            m.SetFloat(DissolveId, dissolveT);
            m.SetFloat(MinYId, minY);
            m.SetFloat(MaxYId, maxY);
        }

        bool heroVisible = dissolveT < 0.99f;
        for (int i = 0; i < trackedRenderers.Count; i++)
            if (trackedRenderers[i]) trackedRenderers[i].enabled = heroVisible;

        // 3. Animate golden-orange Rastan fire pillar
        if (pillarRoot && pillarMat)
        {
            float riseT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.96f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 1.02f) / (DeathDuration - 1.02f)));
            float fillHeight = Mathf.Lerp(0.14f, 1.12f, riseT);
            float radiusScale = Mathf.Lerp(0.95f, 1.08f, Mathf.Sin(Mathf.Min(1f, elapsed / 0.9f) * Mathf.PI)) * Mathf.Lerp(0.28f, 1.0f, fadeOut);
            float opacity = Mathf.Clamp01(elapsed / 0.14f) * fadeOut * 0.90f;

            pillarMat.SetFloat(FillHeightId, fillHeight);
            pillarMat.SetFloat(OpacityId, opacity);
            pillarRoot.transform.localScale = new Vector3(radiusScale, 1f, radiusScale);

            if (pillarRenderer) pillarRenderer.enabled = opacity > 0.015f;
            if (fireLight)
            {
                fireLight.intensity = (2.8f + Mathf.Sin(elapsed * 28f) * 0.65f) * opacity;
                fireLight.enabled = opacity > 0.02f;
            }
        }
    }

    void TickRevive()
    {
        float t = Mathf.Clamp01(elapsed / ReviveDuration);

        // Keep pillar locked to hero feet even if player immediately starts walking after revive!
        if (pillarRoot)
            pillarRoot.transform.position = new Vector3(transform.position.x, transform.position.y, transform.position.z);

        // 1. Reverse Rastan materialization sweep: 1.0 -> 0.0 (re-forms hero out of radiant light!)
        float matProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.04f) / 0.78f));
        float dissolveT = 1f - matProgress;
        float currentBaseY = transform.position.y;
        float heightSpan = Mathf.Max(1.65f, heroTopY - heroBaseY);
        float minY = currentBaseY - 0.08f;
        float maxY = currentBaseY + heightSpan + 0.08f;

        for (int i = 0; i < runtimeDissolveMats.Count; i++)
        {
            var m = runtimeDissolveMats[i];
            if (!m) continue;
            m.SetFloat(DissolveId, dissolveT);
            m.SetFloat(MinYId, minY);
            m.SetFloat(MaxYId, maxY);
        }

        bool heroVisible = dissolveT < 0.985f;
        for (int i = 0; i < trackedRenderers.Count; i++)
            if (trackedRenderers[i]) trackedRenderers[i].enabled = heroVisible;

        // 2. Heroic rising rebirth pose: starts slightly lowered & skyward-arched, eases cleanly to 0 into live gameplay!
        float poseWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.92f));
        float riseY = -0.26f * poseWeight * poseWeight + Mathf.Sin(t * Mathf.PI) * 0.08f;
        visualRoot.localPosition = visualRestLocalPos + new Vector3(0f, riseY, 0f);
        ApplyReviveBonePose(poseWeight);

        // 3. Radiant golden-emerald resurrection pillar (flares up rapidly, then narrows & fades cleanly)
        if (pillarRoot && pillarMat)
        {
            float fadeIn = Mathf.Clamp01(elapsed / 0.12f);
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.62f) / (ReviveDuration - 0.62f)));
            float fillHeight = Mathf.Lerp(1.15f, 0.25f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.45f) / 0.70f)));
            float radiusScale = Mathf.Lerp(1.25f, 0.85f, t) * Mathf.Lerp(0.32f, 1.0f, fadeOut);
            float opacity = fadeIn * fadeOut * 0.92f;

            pillarMat.SetFloat(FillHeightId, fillHeight);
            pillarMat.SetFloat(OpacityId, opacity);
            pillarRoot.transform.localScale = new Vector3(radiusScale, 1f, radiusScale);

            if (pillarRenderer) pillarRenderer.enabled = opacity > 0.015f;
            if (fireLight)
            {
                fireLight.intensity = (3.8f + Mathf.Sin(elapsed * 20f) * 0.5f) * opacity;
                fireLight.enabled = opacity > 0.02f;
            }
        }

        if (t >= 1f)
            EndAndRestore();
    }

    void ApplyReviveBonePose(float weight)
    {
        if (weight <= 0.002f) return;
        // Overlay heroic chest-lift & outward arms directly on top of live Animator pose, fading smoothly to 0!
        float arch = 14f * weight;
        BlendOverlayRot(spine, -arch * 0.5f, 0f, 0f);
        BlendOverlayRot(chest, -arch * 0.65f, 0f, 0f);
        BlendOverlayRot(head, -20f * weight, 0f, 0f);

        if (variant == Variant.ArmoredWarrior)
        {
            BlendOverlayRot(leftUpperArm, -6f * weight, 0f, 16f * weight);
            BlendOverlayRot(rightUpperArm, -8f * weight, 0f, -26f * weight);
            BlendOverlayRot(rightLowerArm, 12f * weight, 0f, -10f * weight);
        }
        else
        {
            BlendOverlayRot(leftUpperArm, 10f * weight, -8f * weight, 34f * weight);
            BlendOverlayRot(leftLowerArm, 16f * weight, 0f, 18f * weight);
            BlendOverlayRot(rightUpperArm, -10f * weight, 8f * weight, -34f * weight);
            BlendOverlayRot(rightLowerArm, 16f * weight, 0f, -18f * weight);
        }
    }

    void BlendOverlayRot(Transform bone, float xDeg, float yDeg, float zDeg)
    {
        if (!bone) return;
        bone.localRotation = bone.localRotation * Quaternion.Euler(xDeg, yDeg, zDeg);
    }

    void ApplyAgonyBonePose(float agony, float progress, float shudder)
    {
        if (variant == Variant.ArmoredWarrior)
        {
            float arch = Mathf.Lerp(6f, 14f, progress) * agony;
            float twist = shudder * 7f;
            AddRot(spine, -arch * 0.55f, twist, 0f);
            AddRot(chest, -arch * 0.70f, twist * 0.6f, 0f);
            AddRot(head, -Mathf.Lerp(14f, 28f, progress) * agony, twist * 0.8f, 0f);

            AddRot(leftUpperArm, -8f * agony, 0f, Mathf.Lerp(10f, 24f, progress) * agony);
            AddRot(leftLowerArm, 6f * agony, 0f, 8f * agony);

            AddRot(rightUpperArm, -8f * agony, 0f, -Mathf.Lerp(14f, 34f, progress) * agony);
            AddRot(rightLowerArm, 14f * agony, 0f, -12f * agony);

            float knee = Mathf.Lerp(10f, 18f, agony) * (1f - progress * 0.45f);
            AddRot(leftUpperLeg, knee, 0f, 0f); AddRot(leftLowerLeg, -knee * 1.35f, 0f, 0f);
            AddRot(rightUpperLeg, knee, 0f, 0f); AddRot(rightLowerLeg, -knee * 1.35f, 0f, 0f);
        }
        else
        {
            float arch = Mathf.Lerp(10f, 20f, progress) * agony;
            float twist = shudder * 10f;
            AddRot(spine, -arch * 0.70f, twist, 0f);
            AddRot(chest, -arch * 0.85f, twist * 0.7f, 0f);
            AddRot(head, -Mathf.Lerp(18f, 36f, progress) * agony, twist, 0f);

            float armUp = Mathf.Lerp(18f, 52f, progress) * agony;
            AddRot(leftUpperArm, 14f * agony, -10f * agony, armUp);
            AddRot(leftLowerArm, 26f * agony, 0f, 28f * agony);
            AddRot(rightUpperArm, -14f * agony, 10f * agony, -armUp);
            AddRot(rightLowerArm, 26f * agony, 0f, -28f * agony);

            if (variant == Variant.BareWarrior)
            {
                float knee = Mathf.Lerp(12f, 24f, agony) * (1f - progress * 0.5f);
                AddRot(leftUpperLeg, knee, 0f, 0f); AddRot(leftLowerLeg, -knee * 1.4f, 0f, 0f);
                AddRot(rightUpperLeg, knee, 0f, 0f); AddRot(rightLowerLeg, -knee * 1.4f, 0f, 0f);
            }
        }
    }

    void AddRot(Transform bone, float xDeg, float yDeg, float zDeg)
    {
        if (!bone) return;
        Quaternion baseRot = savedBoneRotations.TryGetValue(bone, out var r) ? r : bone.localRotation;
        bone.localRotation = baseRot * Quaternion.Euler(xDeg, yDeg, zDeg);
    }

    void CacheBones(Transform root)
    {
        savedBoneRotations.Clear();
        var all = root.GetComponentsInChildren<Transform>(true);
        spine = CacheBone(all, "Spine");
        chest = CacheBone(all, "Chest");
        head = CacheBone(all, "Head");
        leftUpperArm = CacheBone(all, "LeftUpperArm");
        leftLowerArm = CacheBone(all, "LeftLowerArm");
        rightUpperArm = CacheBone(all, "RightUpperArm");
        rightLowerArm = CacheBone(all, "RightLowerArm");
        leftUpperLeg = CacheBone(all, "LeftUpperLeg");
        leftLowerLeg = CacheBone(all, "LeftLowerLeg");
        rightUpperLeg = CacheBone(all, "RightUpperLeg");
        rightLowerLeg = CacheBone(all, "RightLowerLeg");
    }

    Transform CacheBone(Transform[] all, string exactName)
    {
        var b = FindBone(all, exactName);
        if (b && !savedBoneRotations.ContainsKey(b))
            savedBoneRotations[b] = b.localRotation;
        return b;
    }

    static Transform FindBone(Transform[] all, string exactName)
    {
        for (int i = 0; i < all.Length; i++)
            if (all[i] && all[i].name == exactName) return all[i];
        return null;
    }

    void ApplyDissolveMaterials(Transform root, bool revive)
    {
        var template = Resources.Load<Material>("VFX/RastanDeathDissolve");
        Shader dissolveShader = template ? template.shader : Shader.Find("Kingdoms/RastanDeathDissolve");

        var renderers = root.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds totalBounds = default;

        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (!r || !r.gameObject.activeInHierarchy) continue;

            if (!hasBounds) { totalBounds = r.bounds; hasBounds = true; }
            else totalBounds.Encapsulate(r.bounds);

            var origMats = r.sharedMaterials;
            trackedRenderers.Add(r);
            savedSharedMaterials.Add(origMats);
            r.SetPropertyBlock(null);

            if (!dissolveShader) continue;
            var newMats = new Material[origMats.Length];
            for (int m = 0; m < origMats.Length; m++)
            {
                var orig = origMats[m];
                var inst = template ? new Material(template) : new Material(dissolveShader);
                if (orig)
                {
                    if (orig.HasProperty("_BaseMap") && orig.GetTexture("_BaseMap"))
                        inst.SetTexture("_BaseMap", orig.GetTexture("_BaseMap"));
                    else if (orig.HasProperty("_MainTex") && orig.GetTexture("_MainTex"))
                        inst.SetTexture("_BaseMap", orig.GetTexture("_MainTex"));

                    if (orig.HasProperty("_BaseColor"))
                        inst.SetColor("_BaseColor", orig.GetColor("_BaseColor"));
                    else if (orig.HasProperty("_Color"))
                        inst.SetColor("_BaseColor", orig.GetColor("_Color"));
                }
                inst.SetFloat(DissolveId, revive ? 1f : 0f);
                if (revive)
                {
                    if (inst.HasProperty(FireCoreColorId)) inst.SetColor(FireCoreColorId, new Color(0.95f, 1.0f, 0.86f, 1f));
                    if (inst.HasProperty(FireEdgeColorId)) inst.SetColor(FireEdgeColorId, new Color(0.32f, 0.96f, 0.68f, 1f));
                }
                runtimeDissolveMats.Add(inst);
                newMats[m] = inst;
            }
            r.sharedMaterials = newMats;
        }

        heroBaseY = hasBounds ? totalBounds.min.y : transform.position.y;
        heroTopY = hasBounds ? Mathf.Max(heroBaseY + 1.5f, totalBounds.max.y) : transform.position.y + 1.85f;
    }

    void SpawnPillar(bool revive)
    {
        pillarRoot = new GameObject(revive ? "Pilar Resurreccion Rastan" : "Pilar Fuego Rastan");
        pillarRoot.transform.position = new Vector3(transform.position.x, heroBaseY, transform.position.z);

        var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = revive ? "Columna Luz Resurreccion" : "Columna Llamas";
        var col = cyl.GetComponent<Collider>();
        if (col) Destroy(col);
        cyl.transform.SetParent(pillarRoot.transform, false);
        float pillarHeight = Mathf.Max(2.25f, (heroTopY - heroBaseY) + 0.55f);
        cyl.transform.localPosition = new Vector3(0f, pillarHeight * 0.5f, 0f);
        cyl.transform.localScale = new Vector3(1.18f, pillarHeight * 0.5f, 1.18f);

        pillarRenderer = cyl.GetComponent<Renderer>();
        var pillarTemplate = Resources.Load<Material>("VFX/RastanFirePillar");
        Shader pillarShader = pillarTemplate ? pillarTemplate.shader : Shader.Find("Kingdoms/RastanFirePillar");
        if (pillarShader)
        {
            pillarMat = pillarTemplate ? new Material(pillarTemplate) : new Material(pillarShader);
            pillarMat.SetFloat(OpacityId, 0f);
            pillarMat.SetFloat(FillHeightId, revive ? 1.12f : 0.12f);
            if (revive)
            {
                if (pillarMat.HasProperty(CoreColorId)) pillarMat.SetColor(CoreColorId, new Color(0.96f, 1.0f, 0.88f, 1f));
                if (pillarMat.HasProperty(MidColorId)) pillarMat.SetColor(MidColorId, new Color(0.32f, 0.96f, 0.72f, 1f));
                if (pillarMat.HasProperty(OuterColorId)) pillarMat.SetColor(OuterColorId, new Color(1.0f, 0.78f, 0.18f, 1f));
            }
            pillarRenderer.sharedMaterial = pillarMat;
        }
        pillarRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pillarRenderer.receiveShadows = false;

        var lightObj = new GameObject(revive ? "Luz Resurreccion Rastan" : "Luz Fuego Rastan");
        lightObj.transform.SetParent(pillarRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.0f, -0.45f);
        fireLight = lightObj.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = revive ? new Color(0.45f, 1.0f, 0.78f) : new Color(1f, 0.68f, 0.16f);
        fireLight.range = 7.0f;
        fireLight.intensity = revive ? 3.8f : 3.0f;

        var psObj = new GameObject(revive ? "Chispas Resurreccion" : "Brasas Rastan");
        psObj.transform.SetParent(pillarRoot.transform, false);
        psObj.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        var ps = psObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.duration = revive ? 0.95f : 1.1f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = revive
            ? new ParticleSystem.MinMaxGradient(new Color(0.85f, 1.0f, 0.92f), new Color(1.0f, 0.86f, 0.28f))
            : new ParticleSystem.MinMaxGradient(new Color(1f, 0.94f, 0.45f), new Color(1f, 0.42f, 0.05f));
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = revive ? 65f : 55f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.52f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
        var sparkMat = Resources.Load<Material>("VFX/FireSpark");
        if (sparkMat) psRenderer.sharedMaterial = sparkMat;
        ps.Play();
    }
}
