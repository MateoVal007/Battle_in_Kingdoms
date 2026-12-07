using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class VillageEnemyBolt : MonoBehaviour
{
    public static readonly List<VillageEnemyBolt> Active = new List<VillageEnemyBolt>();

    public Vector3 velocity;
    public VillageEnemy owner;
    public bool arrow, dagger, bomb;
    public float bombFuse = EnemyBombVisual.Fuse;
    float age;
    EnemyBombVisual bombVisual;
    bool deflected;
    float deflectAge;
    Vector3 spinAxis;

    static Material matArrow, matDagger, matSpark;

    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
    }

    void OnDisable()
    {
        Active.Remove(this);
    }

    static Material LoadOrCreateGlowMat(ref Material cache, string resourceName, Color fallbackColor, float glow = 1.25f)
    {
        if (cache) return cache;
        cache = Resources.Load<Material>("VFX/" + resourceName);
        if (cache) return cache;

        var shader = Shader.Find("BattleInKingdoms/Projectile Glow")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Standard");
        cache = new Material(shader);
        if (cache.HasProperty("_BaseColor")) cache.SetColor("_BaseColor", fallbackColor);
        if (cache.HasProperty("_Glow")) cache.SetFloat("_Glow", glow);
        cache.color = fallbackColor;
        return cache;
    }

    public static VillageEnemyBolt CreateBomb(VillageEnemy owner, Vector3 from, Vector3 target)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Bomba del lanzabombas";
        go.transform.position = from;
        var c = go.GetComponent<Collider>();
        c.enabled = false;
        Destroy(c);
        var bolt = go.AddComponent<VillageEnemyBolt>();
        bolt.owner = owner;
        bolt.bomb = true;
        bolt.velocity = EnemyBombVisual.ThrowVelocity(from, target);
        bolt.bombVisual = go.AddComponent<EnemyBombVisual>();
        bolt.bombVisual.Present(bolt.bombFuse, false);
        return bolt;
    }

    void DeflectOffShield(VillageHero hero)
    {
        deflected = true;
        deflectAge = 0f;
        float awayX = hero.shieldUp
            ? (velocity.x >= 0 ? -1f : 1f) * Random.Range(3.5f, 6.5f)
            : hero.Facing * Random.Range(7.5f, 11.5f);
        float upY = hero.shieldUp ? Random.Range(9.5f, 13f) : Random.Range(6.5f, 10f);
        float outZ = Random.Range(-4.2f, -1.6f);
        velocity = new Vector3(awayX, upY, outZ);
        spinAxis = new Vector3(Random.Range(-480f, 480f), Random.Range(-420f, 420f), Random.Range(580f, 920f) * (awayX >= 0 ? -1f : 1f));
        SpawnDeflectSpark(transform.position);
    }

    static void SpawnDeflectSpark(Vector3 pos)
    {
        var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        spark.name = "Chispa de escudo";
        spark.transform.position = pos;
        spark.transform.localScale = Vector3.one * 0.28f;
        var c = spark.GetComponent<Collider>();
        if (c) Destroy(c);
        var r = spark.GetComponent<Renderer>();
        if (r)
        {
            r.sharedMaterial = LoadOrCreateGlowMat(ref matSpark, "ShieldSpark", new Color(1f, 0.92f, 0.52f, 1f), 1.5f);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        Destroy(spark, 0.14f);
    }

    bool IsOffCamera()
    {
        var cam = Camera.main;
        if (!cam) return false;
        var vp = cam.WorldToViewportPoint(transform.position);
        return vp.z < 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f;
    }

    void Update()
    {
        if (deflected)
        {
            float dt = Time.deltaTime;
            velocity += Vector3.down * 24f * dt;
            transform.position += velocity * dt;
            transform.Rotate(spinAxis * dt, Space.Self);
            deflectAge += dt;
            if (deflectAge > 0.95f || (deflectAge > 0.18f && IsOffCamera()))
                Destroy(gameObject);
            return;
        }

        if (!VillageOnline.CanSimulate) return;
        if (bomb)
        {
            float before = bombFuse;
            if (before > 0)
            {
                EnemyBombVisual.Advance(transform, ref velocity, Time.deltaTime);
                var heroes = VillageHero.Active;
                for (int i = 0; i < heroes.Count; i++)
                {
                    var hero = heroes[i];
                    if (!hero || hero.IsDown || !hero.CanBlockIncoming(transform.position.x, transform.position.y)) continue;
                    if (Vector3.Distance(hero.transform.position + Vector3.up * 0.2f, transform.position) < 1.05f)
                    {
                        hero.TryDamage(owner ? owner.damage : 12, true, transform.position.x, transform.position.y, out bool blocked);
                        if (blocked) { DeflectOffShield(hero); return; }
                    }
                }
            }
            bombFuse -= Time.deltaTime;
            if (before > 0 && bombFuse <= 0)
            {
                BattleSoundManager.Play(BattleSfx.ExplosionBomb, 0.90f);
                velocity = Vector3.zero;
                var heroes = VillageHero.Active;
                for (int i = 0; i < heroes.Count; i++)
                {
                    var hero = heroes[i];
                    if (hero && !hero.IsDown && Vector3.Distance(hero.transform.position, transform.position) < EnemyBombVisual.BlastRadius && ClearBlast(hero.transform.position))
                        hero.Damage(owner ? owner.damage : 12, true, transform.position.x, transform.position.y);
                }
            }
            if (!bombVisual) bombVisual = gameObject.AddComponent<EnemyBombVisual>();
            bombVisual.Present(bombFuse, false);
            if (bombFuse < -EnemyBombVisual.BlastDuration) Destroy(gameObject);
            return;
        }

        if (arrow || dagger) StyleProjectile(transform, velocity, dagger);
        float distance = velocity.magnitude * Time.deltaTime;
        var hits = Physics.SphereCastAll(transform.position, .1f, velocity.normalized, distance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<VillageEnemy>()) continue;
            var hero = hit.collider.GetComponentInParent<VillageHero>();
            if (hero)
            {
                var source = hero.transform.position - velocity.normalized * 3;
                hero.TryDamage(dagger && owner ? owner.damage : 12, true, source.x, source.y, out bool blocked);
                if (blocked) { DeflectOffShield(hero); return; }
                if (arrow) BattleSoundManager.Play(BattleSfx.ArrowImpact, 0.82f);
            }
            else if (arrow) BattleSoundManager.Play(BattleSfx.ArrowImpact, 0.45f);
            Destroy(gameObject);
            return;
        }
        transform.position += velocity * Time.deltaTime;
        if ((age += Time.deltaTime) > 4f) Destroy(gameObject);
    }

    bool ClearBlast(Vector3 target)
    {
        foreach (var hit in Physics.RaycastAll(transform.position, (target - transform.position).normalized, Vector3.Distance(transform.position, target), ~0, QueryTriggerInteraction.Ignore))
            if (!hit.collider.GetComponentInParent<VillageEnemy>() && !hit.collider.GetComponentInParent<VillageHero>()) return false;
        return true;
    }

    // Restores Level 1's original compact, sleek arrow & dagger silhouette — using guaranteed Resources/VFX materials so Online NEVER turns magenta!
    public static void StyleProjectile(Transform projectile, Vector3 velocity, bool dagger)
    {
        if (!projectile) return;

        var r = projectile.GetComponent<Renderer>();
        if (r)
        {
            r.enabled = true;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.sharedMaterial = dagger
                ? LoadOrCreateGlowMat(ref matDagger, "DaggerBlade", new Color(0.82f, 0.90f, 0.98f, 1f), 1.25f)
                : LoadOrCreateGlowMat(ref matArrow,  "ArrowShaft",  new Color(0.95f, 0.72f, 0.34f, 1f), 1.15f);
        }

        projectile.localScale = dagger ? new Vector3(0.54f, 0.19f, 0.13f) : new Vector3(0.72f, 0.095f, 0.095f);
        if (velocity.sqrMagnitude > 0.0001f)
            projectile.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
    }
}
