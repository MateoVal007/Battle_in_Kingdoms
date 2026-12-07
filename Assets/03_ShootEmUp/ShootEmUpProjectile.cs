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
        public int styleId; // 0=Animal (dagger), 1=Valkyrie (arrow), 2=Animal Charged, 3=Enemy Plasma Bolt, 4=Machine/Turret Laser Dart, 5=Reactor Plasma Orb, 6=Dragon Infernal Fireball
        public bool visualOnly;

        float lifeLeft = 3.2f;
        float hitRadius;
        ShootEmUpManager manager;
        HashSet<ShootEmUpEnemy> piercedTargets;
        Transform spinPivot;
        Transform spinPivotSecondary;
        Transform pulseRoot;
        Vector3 pulseBaseScale = Vector3.one;
        float spinSpeed = 880f;
        float spinDir = 1f;

        static Material matArrowShaft, matArrowTip, matArrowFeather, matArrowTrail;
        static Material matDaggerBlade, matDaggerGuard, matDaggerGrip, matDaggerTrail, matDaggerShaderAura;
        static Material matEnemyCore, matEnemyShell, matEnemyTrail;
        static Material matMachineCore, matMachineRing, matMachineTrail;
        static Material matReactorCore, matReactorRing, matReactorTrail;
        static Material matDragonCore, matDragonFlame, matDragonShaderAura, matDragonTrail;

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

        static Material GetDragonFireAuraMaterial()
        {
            if (matDragonShaderAura) return matDragonShaderAura;
            matDragonShaderAura = Resources.Load<Material>("VFX/MageFire");
            if (matDragonShaderAura) return matDragonShaderAura;
            var sh = Shader.Find("BattleInKingdoms/Mage Fire");
            if (sh) matDragonShaderAura = new Material(sh);
            return matDragonShaderAura;
        }

        static void BuildEnemyPlasmaBolt(GameObject root, ShootEmUpProjectile proj, float scale)
        {
            var rootR = root.GetComponent<Renderer>();
            if (rootR) rootR.enabled = false;
            root.transform.localScale = Vector3.one;
            float s = Mathf.Clamp(scale / 0.32f, 0.85f, 1.45f);

            var coreMat  = LoadGlowMat(ref matEnemyCore,  "EnemyPlasmaCore",  new Color(1.0f, 0.96f, 0.72f, 1f), 1.85f);
            var shellMat = LoadGlowMat(ref matEnemyShell, "EnemyPlasmaShell", new Color(1.0f, 0.24f, 0.14f, 1f), 1.55f);
            var trailMat = LoadGlowMat(ref matEnemyTrail, "EnemyPlasmaTrail", Color.white, 1.40f);

            var holder = new GameObject("PlasmaEnemigoVFX").transform;
            holder.SetParent(root.transform, false);
            proj.pulseRoot = holder;
            proj.pulseBaseScale = Vector3.one * s;
            holder.localScale = proj.pulseBaseScale;

            // Hot bright plasma spear core + outer glowing energy crystal shell
            MakePart(holder, "Nucleo", PrimitiveType.Sphere, new Vector3(0.06f, 0f, 0f), new Vector3(0.46f, 0.18f, 0.18f), Quaternion.identity, coreMat);
            MakePart(holder, "Capa",   PrimitiveType.Sphere, new Vector3(-0.02f, 0f, 0f), new Vector3(0.62f, 0.28f, 0.28f), Quaternion.identity, shellMat);

            // Spinning diamond energy fins so it reads as crackling energy rather than a plain cylinder!
            var spin = new GameObject("AletasEnergia").transform;
            spin.SetParent(holder, false);
            MakePart(spin, "Aleta1", PrimitiveType.Cube, Vector3.zero, new Vector3(0.14f, 0.44f, 0.06f), Quaternion.Euler(0f, 0f, 45f), shellMat);
            MakePart(spin, "Aleta2", PrimitiveType.Cube, Vector3.zero, new Vector3(0.14f, 0.06f, 0.44f), Quaternion.Euler(45f, 0f, 0f), coreMat);
            proj.spinPivot = spin;
            proj.spinSpeed = 620f;

            AddTrail(root.transform, trailMat, new Color(1.0f, 0.62f, 0.18f, 1f), new Color(0.95f, 0.10f, 0.18f, 0f), 0.22f * s, 0.16f);
        }

        static void BuildMachineLaserDart(GameObject root, ShootEmUpProjectile proj, float scale)
        {
            var rootR = root.GetComponent<Renderer>();
            if (rootR) rootR.enabled = false;
            root.transform.localScale = Vector3.one;
            float s = Mathf.Clamp(scale / 0.34f, 0.90f, 1.50f);

            var coreMat  = LoadGlowMat(ref matMachineCore,  "MachineLaserCore",  new Color(1.0f, 0.92f, 1.0f, 1f), 1.95f);
            var ringMat  = LoadGlowMat(ref matMachineRing,  "MachineLaserRing",  new Color(1.0f, 0.14f, 0.58f, 1f), 1.65f);
            var trailMat = LoadGlowMat(ref matMachineTrail, "MachineLaserTrail", Color.white, 1.45f);

            var holder = new GameObject("LaserMaquinaVFX").transform;
            holder.SetParent(root.transform, false);
            proj.pulseRoot = holder;
            proj.pulseBaseScale = Vector3.one * s;
            holder.localScale = proj.pulseBaseScale;

            // High-tech cyber-plasma lance head + hot needle + counter-spinning stabilizer rings!
            MakePart(holder, "PuntaLaser", PrimitiveType.Cube,   new Vector3(0.26f, 0f, 0f),  new Vector3(0.24f, 0.20f, 0.20f), Quaternion.Euler(0f, 0f, 45f), coreMat);
            MakePart(holder, "NucleoHaz",  PrimitiveType.Sphere, new Vector3(-0.04f, 0f, 0f), new Vector3(0.76f, 0.15f, 0.15f), Quaternion.identity, coreMat);
            MakePart(holder, "AuraHaz",    PrimitiveType.Sphere, new Vector3(-0.08f, 0f, 0f), new Vector3(0.88f, 0.26f, 0.26f), Quaternion.identity, ringMat);

            var spin = new GameObject("AnilloEstabilizador").transform;
            spin.SetParent(holder, false);
            MakePart(spin, "SegmentoA", PrimitiveType.Cube, new Vector3(-0.05f,  0.22f, 0f), new Vector3(0.08f, 0.14f, 0.08f), Quaternion.Euler(0f, 0f, 45f), ringMat);
            MakePart(spin, "SegmentoB", PrimitiveType.Cube, new Vector3(-0.05f, -0.22f, 0f), new Vector3(0.08f, 0.14f, 0.08f), Quaternion.Euler(0f, 0f, 45f), ringMat);
            MakePart(spin, "SegmentoC", PrimitiveType.Cube, new Vector3(-0.05f, 0f,  0.22f), new Vector3(0.08f, 0.08f, 0.14f), Quaternion.Euler(45f, 0f, 0f), coreMat);
            MakePart(spin, "SegmentoD", PrimitiveType.Cube, new Vector3(-0.05f, 0f, -0.22f), new Vector3(0.08f, 0.08f, 0.14f), Quaternion.Euler(45f, 0f, 0f), coreMat);
            proj.spinPivot = spin;
            proj.spinSpeed = 760f;

            AddTrail(root.transform, trailMat, new Color(1.0f, 0.26f, 0.72f, 1f), new Color(0.55f, 0.08f, 0.95f, 0f), 0.24f * s, 0.20f);
        }

        static void BuildReactorPlasmaOrb(GameObject root, ShootEmUpProjectile proj, float scale)
        {
            var rootR = root.GetComponent<Renderer>();
            if (rootR) rootR.enabled = false;
            root.transform.localScale = Vector3.one;
            float s = Mathf.Clamp(scale / 0.40f, 0.95f, 1.55f);

            var coreMat  = LoadGlowMat(ref matReactorCore,  "ReactorOrbCore",  new Color(0.88f, 0.98f, 1.0f, 1f), 2.0f);
            var ringMat  = LoadGlowMat(ref matReactorRing,  "ReactorOrbRing",  new Color(0.72f, 0.22f, 1.0f, 1f), 1.65f);
            var trailMat = LoadGlowMat(ref matReactorTrail, "ReactorOrbTrail", Color.white, 1.45f);

            var holder = new GameObject("OrbeReactorVFX").transform;
            holder.SetParent(root.transform, false);
            proj.pulseRoot = holder;
            proj.pulseBaseScale = Vector3.one * s;
            holder.localScale = proj.pulseBaseScale;

            MakePart(holder, "NucleoReactor", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.34f, Quaternion.identity, coreMat);
            MakePart(holder, "HaloReactor",   PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.48f, Quaternion.identity, ringMat);

            var spinA = new GameObject("AnilloOrbitaA").transform;
            spinA.SetParent(holder, false);
            MakePart(spinA, "Punta1", PrimitiveType.Cube, new Vector3(0.30f, 0f, 0f),  new Vector3(0.16f, 0.10f, 0.10f), Quaternion.Euler(0f, 0f, 45f), coreMat);
            MakePart(spinA, "Punta2", PrimitiveType.Cube, new Vector3(-0.30f, 0f, 0f), new Vector3(0.16f, 0.10f, 0.10f), Quaternion.Euler(0f, 0f, 45f), coreMat);
            MakePart(spinA, "Punta3", PrimitiveType.Cube, new Vector3(0f, 0.30f, 0f),  new Vector3(0.10f, 0.16f, 0.10f), Quaternion.Euler(0f, 0f, 45f), ringMat);
            MakePart(spinA, "Punta4", PrimitiveType.Cube, new Vector3(0f, -0.30f, 0f), new Vector3(0.10f, 0.16f, 0.10f), Quaternion.Euler(0f, 0f, 45f), ringMat);
            proj.spinPivot = spinA;
            proj.spinSpeed = 540f;

            var spinB = new GameObject("AnilloOrbitaB").transform;
            spinB.SetParent(holder, false);
            spinB.localRotation = Quaternion.Euler(35f, 35f, 0f);
            MakePart(spinB, "CristalX", PrimitiveType.Cube, Vector3.zero, new Vector3(0.62f, 0.08f, 0.08f), Quaternion.identity, ringMat);
            MakePart(spinB, "CristalY", PrimitiveType.Cube, Vector3.zero, new Vector3(0.08f, 0.62f, 0.08f), Quaternion.identity, coreMat);
            proj.spinPivotSecondary = spinB;

            AddTrail(root.transform, trailMat, new Color(0.56f, 0.86f, 1.0f, 1f), new Color(0.64f, 0.12f, 0.95f, 0f), 0.34f * s, 0.24f);
        }

        static void BuildDragonInfernalFireball(GameObject root, ShootEmUpProjectile proj, float scale)
        {
            var rootR = root.GetComponent<Renderer>();
            if (rootR) rootR.enabled = false;
            root.transform.localScale = Vector3.one;
            float s = Mathf.Clamp(scale / 0.44f, 0.95f, 1.60f);

            var coreMat  = LoadGlowMat(ref matDragonCore,  "DragonFireCore",  new Color(1.0f, 0.97f, 0.68f, 1f), 2.15f);
            var flameMat = LoadGlowMat(ref matDragonFlame, "DragonFireShell", new Color(1.0f, 0.32f, 0.05f, 1f), 1.80f);
            var trailMat = LoadGlowMat(ref matDragonTrail, "DragonFireTrail", Color.white, 1.55f);

            var holder = new GameObject("BolaFuegoDragonVFX").transform;
            holder.SetParent(root.transform, false);
            proj.pulseRoot = holder;
            proj.pulseBaseScale = Vector3.one * s;
            holder.localScale = proj.pulseBaseScale;

            // Live fire shader aura billboard riding along the fireball!
            var auraMat = GetDragonFireAuraMaterial();
            if (auraMat)
            {
                var aura = GameObject.CreatePrimitive(PrimitiveType.Quad);
                aura.name = "AuraFuegoDragon";
                var col = aura.GetComponent<Collider>();
                if (col) Destroy(col);
                aura.transform.SetParent(holder, false);
                aura.transform.localPosition = new Vector3(-0.18f, 0f, -0.05f);
                aura.transform.localScale = new Vector3(1.65f, 1.05f, 1f);
                var ar = aura.GetComponent<Renderer>();
                ar.sharedMaterial = auraMat;
                ar.shadowCastingMode = ShadowCastingMode.Off;
                ar.receiveShadows = false;
            }

            // Blazing molten core + sculpted teardrop fire mantle + roaring spinning ember shards!
            MakePart(holder, "NucleoMagma", PrimitiveType.Sphere, new Vector3(0.08f, 0f, 0f),  new Vector3(0.46f, 0.38f, 0.38f), Quaternion.identity, coreMat);
            MakePart(holder, "MantoFuego",  PrimitiveType.Sphere, new Vector3(-0.08f, 0f, 0f), new Vector3(0.74f, 0.50f, 0.48f), Quaternion.identity, flameMat);

            var spinA = new GameObject("EspirasLlama").transform;
            spinA.SetParent(holder, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                float rad = a * Mathf.Deg2Rad;
                MakePart(spinA, "Llama" + i, PrimitiveType.Cube,
                    new Vector3(-0.14f, Mathf.Cos(rad) * 0.24f, Mathf.Sin(rad) * 0.24f),
                    new Vector3(0.44f, 0.14f, 0.14f),
                    Quaternion.Euler(a, 0f, 22f),
                    i % 2 == 0 ? flameMat : coreMat);
            }
            proj.spinPivot = spinA;
            proj.spinSpeed = 680f;

            var spinB = new GameObject("ChispasCorona").transform;
            spinB.SetParent(holder, false);
            MakePart(spinB, "Corona1", PrimitiveType.Cube, new Vector3(0.02f,  0.34f, 0f), new Vector3(0.14f, 0.14f, 0.14f), Quaternion.Euler(45f, 45f, 0f), coreMat);
            MakePart(spinB, "Corona2", PrimitiveType.Cube, new Vector3(0.02f, -0.34f, 0f), new Vector3(0.14f, 0.14f, 0.14f), Quaternion.Euler(45f, 45f, 0f), coreMat);
            proj.spinPivotSecondary = spinB;

            AddTrail(root.transform, trailMat, new Color(1.0f, 0.86f, 0.24f, 1f), new Color(0.92f, 0.14f, 0.02f, 0f), 0.44f * s, 0.26f);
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
            bool isPlayer = styleId <= 2;
            float scale = styleId == 6 ? 0.48f : styleId == 5 ? 0.42f : styleId == 4 ? 0.34f : (piercing ? 0.46f : (styleId >= 3 ? 0.32f : 0.28f));
            return CreateInternal(pos, vel, scale, mat, isPlayer, piercing, styleId, visualOnly: true);
        }

        static ShootEmUpProjectile CreateInternal(Vector3 pos, Vector2 vel, float scale, Material mat, bool fromPlayer, bool piercing, int styleId, bool visualOnly)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = fromPlayer
                ? (styleId == 1 ? "Flecha Valkiria" : (piercing ? "Daga cargada Animal" : "Daga Animal"))
                : (styleId == 6 ? "Bola de fuego Dragon" : styleId == 5 ? "Orbe Reactor" : styleId == 4 ? "Laser Maquina" : "Disparo Plasma Enemigo");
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
            else if (!fromPlayer && styleId == 6)
            {
                // Final Boss Dragon: blazing multi-layered infernal fireball with fire shader aura & spinning flame shards!
                BuildDragonInfernalFireball(go, proj, scale);
            }
            else if (!fromPlayer && styleId == 5)
            {
                // Fortress Core Reactor: counter-rotating neon plasma orb!
                BuildReactorPlasmaOrb(go, proj, scale);
            }
            else if (!fromPlayer && styleId == 4)
            {
                // EnemyMachine / Fortress Turrets: cyber-laser dart with spinning orbital stabilizer ring!
                BuildMachineLaserDart(go, proj, scale);
            }
            else if (!fromPlayer)
            {
                // Standard enemies & aerial toads: crackling crimson-orange plasma energy bolt!
                BuildEnemyPlasmaBolt(go, proj, scale);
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
            {
                if (!fromPlayer && (styleId == 4 || styleId == 6))
                    spinPivot.Rotate(spinSpeed * spinDir * Time.deltaTime, 0f, 0f, Space.Self);
                else
                    spinPivot.Rotate(0f, 0f, spinSpeed * spinDir * Time.deltaTime, Space.Self);
            }
            if (spinPivotSecondary)
                spinPivotSecondary.Rotate(420f * Time.deltaTime, -520f * spinDir * Time.deltaTime, 280f * Time.deltaTime, Space.Self);
            if (pulseRoot)
            {
                float pulse = 1f + Mathf.Sin(Time.time * (styleId == 6 ? 26f : 18f)) * (styleId == 6 ? 0.14f : 0.08f);
                pulseRoot.localScale = pulseBaseScale * pulse;
            }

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
                    if (!fromPlayer) ShootEmUpMiniExplosion.Spawn(hit.point, 0.42f, 0.22f);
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
                        BattleSoundManager.Play(BattleSfx.ArrowImpact, 0.65f, 0.08f, 0.05f);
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
                        ShootEmUpMiniExplosion.Spawn(transform.position, 0.48f, 0.24f);
                        Destroy(gameObject);
                        return;
                    }
                }
            }
        }
    }
}
