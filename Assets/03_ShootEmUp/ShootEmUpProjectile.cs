using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kingdoms.ShootEmUp
{
    public sealed class ShootEmUpProjectile : MonoBehaviour
    {
        public Vector2 velocity;
        public int damage;
        public bool fromPlayer;
        public bool freezeOnHit;
        public bool piercing;
        public int styleId; // 0=Animal (compact shader dagger), 1=Valkyrie (compact 3D arrow), 2=Animal Charged (glowing piercing dagger), 3=EnemyRed
        public bool visualOnly;

        float lifeLeft = 3.2f;
        float hitRadius;
        ShootEmUpManager manager;
        HashSet<ShootEmUpEnemy> piercedTargets;
        Transform spinPivot;
        float spinDir = 1f;

        static Material matArrowShaft, matArrowTip, matArrowFeather, matArrowTrail;
        static Material matDaggerBlade, matDaggerGuard, matDaggerGrip, matDaggerTrail, matDaggerShaderAura;

        static Material LoadGlowMat(ref Material cache, string resName, Color fallback, float glow = 1.35f)
        {
            if (cache) return cache;
            cache = Resources.Load<Material>("VFX/" + resName);
            if (cache) return cache;
            var sh = Shader.Find("BattleInKingdoms/Projectile Glow")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            cache = new Material(sh);
            if (cache.HasProperty("_BaseColor")) cache.SetColor("_BaseColor", fallback);
            if (cache.HasProperty("_Glow")) cache.SetFloat("_Glow", glow);
            cache.color = fallback;
            return cache;
        }

        static Material GetDaggerAuraMaterial()
        {
            if (matDaggerShaderAura) return matDaggerShaderAura;
            matDaggerShaderAura = Resources.Load<Material>("VFX/MageArcane");
            if (matDaggerShaderAura) return matDaggerShaderAura;
            var sh = Shader.Find("BattleInKingdoms/Mage Arcane");
            if (sh) matDaggerShaderAura = new Material(sh);
            return matDaggerShaderAura;
        }

        static void MakePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            var col = part.GetComponent<Collider>();
            if (col) Destroy(col);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = rot;
            part.transform.localScale = scale;
            var r = part.GetComponent<Renderer>();
            if (r)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        static void AddTrail(Transform parent, Material mat, Color startCol, Color endCol, float width, float duration)
        {
            var tr = parent.gameObject.AddComponent<TrailRenderer>();
            tr.time = duration;
            tr.minVertexDistance = 0.05f;
            tr.startWidth = width;
            tr.endWidth = 0.01f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = mat;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 1f) },
                new[] { new GradientAlphaKey(0.90f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = grad;
        }

        static void BuildValkyrieCompactArrow(GameObject root)
        {
            var rootR = root.GetComponent<Renderer>();
            if (rootR) rootR.enabled = false;
            root.transform.localScale = Vector3.one;

            var holder = new GameObject("FlechaValkiria3D").transform;
            holder.SetParent(root.transform, false);
            holder.localPosition = Vector3.zero;
            holder.localRotation = Quaternion.identity;

            var shaftMat   = LoadGlowMat(ref matArrowShaft,   "ArrowShaft",   new Color(1.0f, 0.84f, 0.44f, 1f), 1.25f);
            var tipMat     = LoadGlowMat(ref matArrowTip,     "ArrowTip",     new Color(1.0f, 0.98f, 0.84f, 1f), 1.55f);
            var featherMat = LoadGlowMat(ref matArrowFeather, "ArrowFeather", new Color(1.0f, 0.30f, 0.22f, 1f), 1.35f);
            var trailMat   = LoadGlowMat(ref matArrowTrail,   "ArrowTrail",   Color.white, 1.30f);

            // Sleek, compact Valkiria arrow (~0.66m total length — crisp in 3-arrow fan without looking oversized!)
            MakePart(holder, "Asta",     PrimitiveType.Cube, Vector3.zero,                new Vector3(0.56f, 0.052f, 0.052f), Quaternion.identity, shaftMat);
            MakePart(holder, "Punta",    PrimitiveType.Cube, new Vector3(0.30f, 0f, 0f),  new Vector3(0.14f, 0.14f, 0.055f),  Quaternion.Euler(0f, 0f, 45f), tipMat);
            MakePart(holder, "PlumaSup", PrimitiveType.Cube, new Vector3(-0.24f, 0.055f, 0f), new Vector3(0.16f, 0.06f, 0.032f), Quaternion.Euler(0f, 0f, 18f), featherMat);
            MakePart(holder, "PlumaInf", PrimitiveType.Cube, new Vector3(-0.24f, -0.055f, 0f), new Vector3(0.16f, 0.06f, 0.032f), Quaternion.Euler(0f, 0f, -18f), featherMat);
            AddTrail(holder, trailMat, new Color(1.0f, 0.92f, 0.50f, 1f), new Color(1.0f, 0.50f, 0.14f, 0f), 0.085f, 0.12f);
        }

        static Transform BuildAnimalCompactShaderDagger(GameObject root, bool charged)
        {
            var rootR = root.GetComponent<Renderer>();
            if (rootR) rootR.enabled = false;
            root.transform.localScale = Vector3.one;

            float s = charged ? 1.24f : 0.92f;

            // Compact shader energy aura riding cleanly along the dagger's flight axis!
            var auraMat = GetDaggerAuraMaterial();
            if (auraMat)
            {
                var aura = GameObject.CreatePrimitive(PrimitiveType.Quad);
                aura.name = "AuraShaderDaga";
                var col = aura.GetComponent<Collider>();
                if (col) Destroy(col);
                aura.transform.SetParent(root.transform, false);
                aura.transform.localPosition = new Vector3(-0.08f * s, 0f, 0f);
                aura.transform.localRotation = Quaternion.identity;
                aura.transform.localScale = new Vector3(1.15f * s, 0.52f * s, 1f);
                var ar = aura.GetComponent<Renderer>();
                ar.sharedMaterial = auraMat;
                ar.shadowCastingMode = ShadowCastingMode.Off;
                ar.receiveShadows = false;
            }

            var spin = new GameObject("DagaAnimal3D").transform;
            spin.SetParent(root.transform, false);
            spin.localPosition = Vector3.zero;
            spin.localRotation = Quaternion.identity;
            spin.localScale = Vector3.one * s;

            var bladeMat = charged
                ? LoadGlowMat(ref matArrowTip,    "ArrowTip",    new Color(1.0f, 0.96f, 0.65f, 1f), 1.60f)
                : LoadGlowMat(ref matDaggerBlade, "DaggerBlade", new Color(0.84f, 0.97f, 1.0f, 1f), 1.45f);
            var guardMat = LoadGlowMat(ref matDaggerGuard, "DaggerGuard", new Color(1.0f, 0.80f, 0.24f, 1f), 1.30f);
            var gripMat  = LoadGlowMat(ref matDaggerGrip,  "DaggerGrip",  new Color(0.32f, 0.16f, 0.10f, 1f), 1.05f);
            var trailMat = LoadGlowMat(ref matDaggerTrail, "DaggerTrail", Color.white, 1.35f);

            // Sleek compact spinning dagger (~0.52m normal, ~0.68m charged!)
            MakePart(spin, "Hoja",       PrimitiveType.Cube, new Vector3(0.12f, 0f, 0f),  new Vector3(0.34f, 0.095f, 0.050f), Quaternion.identity, bladeMat);
            MakePart(spin, "Punta",      PrimitiveType.Cube, new Vector3(0.30f, 0f, 0f),  new Vector3(0.12f, 0.085f, 0.046f), Quaternion.Euler(0f, 0f, 45f), bladeMat);
            MakePart(spin, "Guarda",     PrimitiveType.Cube, new Vector3(-0.06f, 0f, 0f), new Vector3(0.06f, 0.25f, 0.068f),  Quaternion.identity, guardMat);
            MakePart(spin, "Empunadura", PrimitiveType.Cube, new Vector3(-0.16f, 0f, 0f), new Vector3(0.15f, 0.062f, 0.056f), Quaternion.identity, gripMat);

            Color tStart = charged ? new Color(1.0f, 0.92f, 0.42f, 1f) : new Color(0.35f, 1.0f, 0.88f, 1f);
            Color tEnd   = charged ? new Color(1.0f, 0.45f, 0.10f, 0f) : new Color(0.55f, 0.28f, 1.0f, 0f);
            AddTrail(root.transform, trailMat, tStart, tEnd, charged ? 0.15f : 0.10f, charged ? 0.16f : 0.11f);
            return spin;
        }

        public static ShootEmUpProjectile Spawn(Vector3 pos, Vector2 vel, int dmg, bool fromPlayer, bool freezeOnHit, float scale, Material mat, bool piercing = false, int styleId = 0)
        {
            var proj = CreateInternal(pos, vel, scale, mat, fromPlayer, piercing, styleId, visualOnly: false);
            proj.damage = dmg;
            proj.freezeOnHit = freezeOnHit;
            proj.hitRadius = Mathf.Max(0.35f, scale * 1.15f);
            if (piercing) proj.piercedTargets = new HashSet<ShootEmUpEnemy>();
            if (proj.manager) proj.manager.ActiveProjectiles.Add(proj);
            return proj;
        }

        public static ShootEmUpProjectile SpawnVisualOnly(Vector3 pos, Vector2 vel, int styleId, bool piercing, ShootEmUpManager mgr)
        {
            Material mat = styleId switch
            {
                0 => mgr.animalShotMat,
                1 => mgr.valkyrieShotMat,
                2 => mgr.accentGoldMat,
                _ => mgr.enemyShotMat
            };
            float scale = piercing ? 0.46f : (styleId == 3 ? 0.34f : 0.28f);
            return CreateInternal(pos, vel, scale, mat, styleId != 3, piercing, styleId, visualOnly: true);
        }

        static ShootEmUpProjectile CreateInternal(Vector3 pos, Vector2 vel, float scale, Material mat, bool fromPlayer, bool piercing, int styleId, bool visualOnly)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = fromPlayer
                ? (styleId == 1 ? "Flecha Valkiria" : (piercing ? "Daga cargada Animal" : "Daga Animal"))
                : "Disparo enemigo";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            float ang = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0f, 0f, ang);

            var proj = go.AddComponent<ShootEmUpProjectile>();
            proj.velocity = vel;
            proj.fromPlayer = fromPlayer;
            proj.piercing = piercing;
            proj.styleId = styleId;
            proj.visualOnly = visualOnly;
            proj.manager = ShootEmUpManager.Instance;
            proj.spinDir = vel.x >= 0f ? -1f : 1f;

            if (fromPlayer && styleId == 1)
            {
                // Valkiria: compact sleek 3D glowing arrows!
                BuildValkyrieCompactArrow(go);
            }
            else if (fromPlayer && (styleId == 0 || styleId == 2))
            {
                // Animal Ágil: compact spinning 3D steel dagger with shader energy aura!
                proj.spinPivot = BuildAnimalCompactShaderDagger(go, styleId == 2 || piercing);
            }
            else
            {
                float stretch = piercing ? 2.6f : 1.55f;
                go.transform.localScale = new Vector3(scale * stretch, scale * 0.72f, scale * 0.72f);
                if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
            }

            return proj;
        }

        void OnDestroy()
        {
            if (manager) manager.ActiveProjectiles.Remove(this);
        }

        void Update()
        {
            if (spinPivot)
                spinPivot.Rotate(0f, 0f, 880f * spinDir * Time.deltaTime, Space.Self);

            if (visualOnly) return;

            float dt = Time.deltaTime;
            lifeLeft -= dt;
            if (lifeLeft <= 0f || !manager)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 step = new Vector3(velocity.x, velocity.y, 0f) * dt;
            float dist = step.magnitude;

            if (dist > 0.001f && Physics.Raycast(transform.position, step / dist, out var hit, dist + 0.15f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.GetComponentInParent<ShootEmUpHero>() && !hit.collider.GetComponentInParent<ShootEmUpEnemy>())
                {
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position += step;

            if (fromPlayer)
            {
                foreach (var e in manager.Enemies)
                {
                    if (!e || !e.CanBeHit) continue;
                    if (piercing && piercedTargets.Contains(e)) continue;
                    float r = (e.kind == EnemyKind.DragonBoss ? 3.45f : e.kind == EnemyKind.FortressCore ? 2.35f : 1.05f) + hitRadius;
                    if (Vector3.Distance(transform.position, e.Center) <= r)
                    {
                        e.TakeDamage(damage, freezeOnHit);
                        if (piercing)
                        {
                            piercedTargets.Add(e);
                        }
                        else
                        {
                            Destroy(gameObject);
                            return;
                        }
                    }
                }
            }
            else
            {
                foreach (var h in manager.heroes)
                {
                    if (!h || h.IsDown) continue;
                    Vector3 bodyCenter = h.BodyCenter;
                    float bodyRadius = h.IsCrouching ? 0.52f : 0.80f;
                    if (Vector3.Distance(transform.position, bodyCenter) <= bodyRadius + hitRadius)
                    {
                        h.TakeDamage(damage, transform.position);
                        Destroy(gameObject);
                        return;
                    }
                }
            }
        }
    }
}
