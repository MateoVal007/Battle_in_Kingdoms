using UnityEngine;

// Presentation only: VillageBolt & SurvivalProjectile retain all projectile movement, damage and freezing logic.
// Supports both 2D side-view (Level 1) and full 360° 3D volumetric crossed-ribbon orientation (Level 2).
public sealed class VillageSpellVisual : MonoBehaviour
{
    static Mesh quad;
    static Mesh volumetric3DMesh;
    static Material runtimeArcaneMat;
    static Material runtimeArcaneSparkMat;
    static Material runtimeProtectionMat;
    [SerializeField] ParticleSystem sparks;
    [SerializeField] Transform coreTransform;
    [SerializeField] bool ice;
    [SerializeField] bool arcane;
    [SerializeField] bool is3D;
    bool impacted;

    public static Material GetProtectionShieldMaterial(Material fallback)
    {
        var asset = Resources.Load<Material>("VFX/MageProtectionShield");
        if (asset) return asset;
        if (!runtimeProtectionMat)
        {
            var sh = Shader.Find("BattleInKingdoms/Mage Protection Shield");
            if (sh) runtimeProtectionMat = new Material(sh) { name = "MageProtectionShield_Runtime" };
        }
        return runtimeProtectionMat ? runtimeProtectionMat : fallback;
    }

    public static void AttachArcane(GameObject projectile, float direction, bool use3D = false)
    {
        var material = Resources.Load<Material>("VFX/MageArcane");
        if (!material)
        {
            if (!runtimeArcaneMat)
            {
                var sh = Shader.Find("BattleInKingdoms/Mage Arcane");
                if (sh) runtimeArcaneMat = new Material(sh) { name = "MageArcane_Runtime" };
            }
            material = runtimeArcaneMat;
        }
        var sparkMaterial = Resources.Load<Material>("VFX/ArcaneSpark");
        if (!sparkMaterial)
        {
            if (!runtimeArcaneSparkMat)
            {
                var sh = Shader.Find("BattleInKingdoms/Mage Spark");
                if (sh)
                {
                    runtimeArcaneSparkMat = new Material(sh) { name = "ArcaneSpark_Runtime" };
                    runtimeArcaneSparkMat.SetFloat("_Ice", 0.35f);
                }
            }
            sparkMaterial = runtimeArcaneSparkMat;
        }
        if (!material || !sparkMaterial) return;

        var effect = projectile.AddComponent<VillageSpellVisual>();
        effect.arcane = true;
        effect.is3D = use3D;
        var old = projectile.GetComponent<Renderer>();
        if (old) old.enabled = false;

        var core = BuildCoreObject(projectile.transform, "Arcano · núcleo y estela", material, direction, use3D, 2.35f, 1.15f);
        effect.coreTransform = core.transform;

        var scale = projectile.transform.lossyScale;
        var wake = new GameObject("Estela · chispas arcanas");
        wake.transform.SetParent(projectile.transform, false);
        wake.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f / Mathf.Max(0.01f, scale.z));
        effect.sparks = wake.AddComponent<ParticleSystem>();
        effect.sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = effect.sparks.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.18f, .85f);
        main.startSize = new ParticleSystem.MinMaxCurve(.04f, .095f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.76f, .32f, 1f), new Color(.22f, 1f, .82f));
        main.maxParticles = 48;
        main.gravityModifier = -.015f;
        var emission = effect.sparks.emission; emission.rateOverTime = 38;
        var shape = effect.sparks.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .13f;
        var colors = effect.sparks.colorOverLifetime; colors.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(.88f, .65f, 1f), 0f), new GradientColorKey(new Color(.2f, .95f, .82f), 1f) },
            new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(0f, 1f) });
        colors.color = gradient;
        var sizes = effect.sparks.sizeOverLifetime; sizes.enabled = true; sizes.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        var pr = effect.sparks.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = sparkMaterial; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false;
        effect.sparks.Play();
    }

    public static void Attach(GameObject projectile, bool frozen, float direction, bool use3D = false)
    {
        var material = Resources.Load<Material>(frozen ? "VFX/MageIce" : "VFX/MageFire");
        var sparkMaterial = Resources.Load<Material>(frozen ? "VFX/IceSpark" : "VFX/FireSpark");
        if (!material || !sparkMaterial) return;
        var effect = projectile.AddComponent<VillageSpellVisual>();
        effect.ice = frozen;
        effect.is3D = use3D;
        var old = projectile.GetComponent<Renderer>();
        if (old) old.enabled = false;

        var core = BuildCoreObject(projectile.transform, frozen ? "Hielo · núcleo y escarcha" : "Fuego · llama y halo", material, direction, use3D, 2.6f, 1.25f);
        effect.coreTransform = core.transform;

        var scale = projectile.transform.lossyScale;
        var wake = new GameObject(frozen ? "Estela · cristales de hielo" : "Estela · brasas");
        wake.transform.SetParent(projectile.transform, false);
        wake.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f / Mathf.Max(0.01f, scale.z));
        effect.sparks = wake.AddComponent<ParticleSystem>();
        effect.sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = effect.sparks.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.16f, .30f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.15f, .75f);
        main.startSize = new ParticleSystem.MinMaxCurve(.035f, frozen ? .095f : .075f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.startColor = frozen ? new Color(.35f, .85f, 1) : new Color(1, .42f, .045f);
        main.maxParticles = 48;
        main.gravityModifier = frozen ? .025f : -.025f;
        var emission = effect.sparks.emission; emission.rateOverTime = 40;
        var shape = effect.sparks.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .14f;
        var colors = effect.sparks.colorOverLifetime; colors.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(frozen ? new Color(.2f, .65f, 1) : new Color(1, .12f, .015f), 1) }, new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(0, 1) });
        colors.color = gradient;
        var sizes = effect.sparks.sizeOverLifetime; sizes.enabled = true; sizes.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
        var pr = effect.sparks.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = sparkMaterial; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false;
        effect.sparks.Play();
    }

    static GameObject BuildCoreObject(Transform parent, string name, Material material, float direction, bool use3D, float length, float width)
    {
        var core = new GameObject(name);
        core.transform.SetParent(parent, false);
        var scale = parent.lossyScale;
        float invX = 1f / Mathf.Max(0.01f, scale.x);
        float invY = 1f / Mathf.Max(0.01f, scale.y);
        float invZ = 1f / Mathf.Max(0.01f, scale.z);

        if (use3D)
        {
            // 3D volumetric crossed-ribbon mesh pointing along local +Z (tail at -Z, bright head at +Z)
            // Looks lush & volumetric from EVERY 360° angle in Level 2 — NEVER flat or edge-on!
            EnsureVolumetric3DMesh();
            core.transform.localScale = new Vector3(width * invX, width * invY, length * invZ);
            core.AddComponent<MeshFilter>().sharedMesh = volumetric3DMesh;
        }
        else
        {
            EnsureQuad();
            core.transform.localScale = new Vector3(length * invX, width * invY, invZ);
            core.AddComponent<MeshFilter>().sharedMesh = quad;
        }

        var renderer = core.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var properties = new MaterialPropertyBlock();
        properties.SetFloat("_Facing", use3D ? 1f : (direction < 0 ? -1f : 1f));
        properties.SetFloat("_Seed", Random.value * 50f);
        renderer.SetPropertyBlock(properties);
        return core;
    }

    public void Orient3D(Vector3 velocity)
    {
        if (!is3D || !coreTransform || velocity.sqrMagnitude < 0.0001f) return;
        // Align the volumetric 3D spell cleanly along the exact 3D flight direction with subtle lively roll!
        Quaternion look = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        coreTransform.rotation = look * Quaternion.Euler(0f, 0f, Time.time * 210f);
    }

    static void EnsureQuad()
    {
        if (quad) return;
        quad = new Mesh { name = "Spell quad" };
        quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
        quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.RecalculateBounds();
    }

    static void EnsureVolumetric3DMesh()
    {
        if (volumetric3DMesh) return;
        // Three double-sided intersecting ribbons rotated at 0°, 60°, 120° around the +Z travel axis.
        // UV.x goes 0 (tail at z = -0.58) -> 1 (bright spell head at z = +0.42), matching MageFire/MageIce/MageArcane!
        volumetric3DMesh = new Mesh { name = "Spell Volumetric 3D Star" };
        const int planes = 3;
        var verts = new Vector3[planes * 4];
        var uvs = new Vector2[planes * 4];
        var tris = new int[planes * 12]; // both sides of each ribbon so camera never culls any angle!

        for (int p = 0; p < planes; p++)
        {
            float ang = p * Mathf.PI / planes;
            Vector3 lateral = new Vector3(Mathf.Cos(ang) * 0.5f, Mathf.Sin(ang) * 0.5f, 0f);
            int v0 = p * 4;
            verts[v0 + 0] = -lateral + new Vector3(0f, 0f, -0.58f);
            verts[v0 + 1] = -lateral + new Vector3(0f, 0f,  0.42f);
            verts[v0 + 2] =  lateral + new Vector3(0f, 0f,  0.42f);
            verts[v0 + 3] =  lateral + new Vector3(0f, 0f, -0.58f);

            uvs[v0 + 0] = new Vector2(0f, 0f);
            uvs[v0 + 1] = new Vector2(1f, 0f);
            uvs[v0 + 2] = new Vector2(1f, 1f);
            uvs[v0 + 3] = new Vector2(0f, 1f);

            int t0 = p * 12;
            // Front face
            tris[t0 + 0] = v0 + 0; tris[t0 + 1] = v0 + 2; tris[t0 + 2] = v0 + 1;
            tris[t0 + 3] = v0 + 0; tris[t0 + 4] = v0 + 3; tris[t0 + 5] = v0 + 2;
            // Back face
            tris[t0 + 6] = v0 + 0; tris[t0 + 7] = v0 + 1; tris[t0 + 8] = v0 + 2;
            tris[t0 + 9] = v0 + 0; tris[t0 + 10] = v0 + 2; tris[t0 + 11] = v0 + 3;
        }

        volumetric3DMesh.vertices = verts;
        volumetric3DMesh.uv = uvs;
        volumetric3DMesh.triangles = tris;
        volumetric3DMesh.RecalculateNormals();
        volumetric3DMesh.RecalculateBounds();
    }

    public void Impact()
    {
        if (impacted || !sparks) return;
        impacted = true;
        sparks.transform.SetParent(null, true);
        var emission = sparks.emission; emission.enabled = false;
        sparks.Emit(ice ? 18 : 24);
        Destroy(sparks.gameObject, .7f);
    }
}
