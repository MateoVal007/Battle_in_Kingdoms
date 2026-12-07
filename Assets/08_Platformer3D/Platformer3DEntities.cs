using UnityEngine;

namespace Kingdoms.Platformer3D
{
    public enum CollectibleKind { Star, ExtraLife, Health, Armor, GrandStar }

    /// <summary>
    /// Clean, guaranteed-visible 3D model loader for Chests, Potions, Extra Lives, Armor & Real Stars!
    /// Never hides child meshes or divides by zero lossyScale.
    /// </summary>
    public static class Platformer3DModelHelper
    {
        public static GameObject AttachNormalized(Transform parent, string resourcePath, float targetSize, Vector3 eulerOffset, bool alignBottomToZero)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (!prefab) return null;

            var holder = new GameObject("Visual3D_" + resourcePath.Replace("/", "_"));
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;

            var inst = Object.Instantiate(prefab, holder.transform, false);
            inst.transform.localPosition = Vector3.zero;
            // Preserve prefab's baked upright rotation (e.g., Mountain1/2/3 & Star have -90° X baked in!)
            inst.transform.localRotation = Quaternion.Euler(eulerOffset) * inst.transform.localRotation;
            inst.transform.localScale = Vector3.one;

            foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                Object.Destroy(c);
            foreach (var amb in inst.GetComponentsInChildren<VillageAmbient>(true))
                amb.enabled = false;

            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return holder;

            foreach (var r in rends) if (r) r.enabled = true;

            // Compute exact local bounds in world space before normalizing
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                if (rends[i]) b.Encapsulate(rends[i].bounds);

            float maxDim = Mathf.Max(0.001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            float scaleFactor = targetSize / maxDim;
            inst.transform.localScale = Vector3.one * scaleFactor;

            // Recompute bounds after scaling and align cleanly
            b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                if (rends[i]) b.Encapsulate(rends[i].bounds);

            Vector3 desired = parent.position + (alignBottomToZero ? Vector3.up * (b.size.y * 0.5f) : Vector3.zero);
            inst.transform.position += (desired - b.center);
            return holder;
        }
    }

    /// <summary>
    /// Moving or rotating floating sky platform; exposes exact DeltaPos each frame so heroes ride cleanly.
    /// </summary>
    public sealed class Platformer3DMovingPlatform : MonoBehaviour
    {
        public Vector3 moveOffset;
        public float moveSpeed = 1.1f;
        public float phase;
        public float rotateSpeedY;

        public Vector3 DeltaPos { get; private set; }
        Vector3 startPos;
        Vector3 prevPos;

        void Start()
        {
            startPos = transform.position;
            prevPos = startPos;
        }

        void Update()
        {
            Vector3 next = startPos;
            if (moveOffset.sqrMagnitude > 0.001f)
            {
                float s = (Mathf.Sin(Time.time * moveSpeed + phase) + 1f) * 0.5f;
                next = startPos + moveOffset * s;
            }
            DeltaPos = next - prevPos;
            transform.position = next;
            prevPos = next;

            if (Mathf.Abs(rotateSpeedY) > 0.01f)
                transform.Rotate(0f, rotateSpeedY * Time.deltaTime, 0f, Space.World);
        }
    }

    /// <summary>
    /// Mario-Galaxy-style Golden Launch Star ("Estrella Bifrost de Impulso") using the real Star.prefab!
    /// </summary>
    public sealed class Platformer3DLaunchStar : MonoBehaviour
    {
        public Vector3 targetLandingPos;
        public float arcHeight = 9.5f;
        public float flightDuration = 1.15f;
        public Platformer3DManager manager;

        float cooldownUntil;
        Transform starVisual;

        public static Platformer3DLaunchStar Create(Platformer3DManager mgr, Vector3 pos, Vector3 targetPos, float arc, float dur, Material goldMat)
        {
            var go = new GameObject("Estrella Bifrost de Impulso");
            go.transform.position = pos;
            var ls = go.AddComponent<Platformer3DLaunchStar>();
            ls.manager = mgr;
            ls.targetLandingPos = targetPos;
            ls.arcHeight = arc;
            ls.flightDuration = dur;

            var holder = new GameObject("EstrellaVisual").transform;
            holder.SetParent(go.transform, false);

            var realStar = Platformer3DModelHelper.AttachNormalized(holder, "LevelModels/Star", 2.0f, Vector3.zero, false);
            if (!realStar)
            {
                for (int i = 0; i < 5; i++)
                {
                    float ang = i * 72f;
                    var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(spoke.GetComponent<Collider>());
                    spoke.transform.SetParent(holder, false);
                    spoke.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                    spoke.transform.localPosition = Quaternion.Euler(0f, 0f, ang) * Vector3.up * 0.55f;
                    spoke.transform.localScale = new Vector3(0.32f, 1.1f, 0.24f);
                    spoke.GetComponent<Renderer>().sharedMaterial = goldMat;
                }
            }

            // Golden Bifrost halo ring around the Launch Star
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(holder, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.35f, Mathf.Sin(a) * 1.35f, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                seg.transform.localScale = new Vector3(0.14f, 0.42f, 0.14f);
                seg.GetComponent<Renderer>().sharedMaterial = goldMat;
            }

            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.84f, 0.22f);
            lt.intensity = 7f;
            lt.range = 9f;

            ls.starVisual = holder;
            return ls;
        }

        void Update()
        {
            if (starVisual)
            {
                starVisual.Rotate(0f, 115f * Time.deltaTime, 0f, Space.Self);
                starVisual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3.4f) * 0.18f, 0f);
            }

            if (!manager || Time.time < cooldownUntil) return;
            var h = manager.ActiveHero;
            if (!h || h.IsDown || h.IsLaunching) return;

            if (Vector3.Distance(h.transform.position + Vector3.up * 0.8f, transform.position) < 2.2f)
            {
                cooldownUntil = Time.time + 1.8f;
                h.LaunchTo(targetLandingPos, arcHeight, flightDuration);
                manager.SetNotice("¡ESTRELLA BIFROST! Volando hacia el siguiente fragmento del reino...", 2.2f);
            }
        }
    }

    /// <summary>
    /// Collectible using the REAL 3D Star (`LevelModels/Star`), Health Potion, Extra Life & Armor prefabs!
    /// </summary>
    public sealed class Platformer3DCollectible : MonoBehaviour
    {
        public CollectibleKind kind;
        public Platformer3DManager manager;

        Vector3 basePos;
        float spinSpeed = 110f;
        bool collected;
        Vector3 popVel;
        bool popping;
        float floorY;

        public static Platformer3DCollectible Create(Platformer3DManager mgr, Vector3 pos, CollectibleKind kind, Material fallbackMat, bool popUp = false)
        {
            var go = new GameObject($"Item3D_{kind}");
            go.transform.position = pos;
            var c = go.AddComponent<Platformer3DCollectible>();
            c.manager = mgr;
            c.kind = kind;
            c.basePos = pos;
            c.floorY = pos.y;
            if (popUp)
            {
                c.popping = true;
                c.popVel = new Vector3(Random.Range(-2.4f, 2.4f), Random.Range(4.8f, 6.8f), Random.Range(-2.4f, 2.4f));
            }

            GameObject loaded = null;
            switch (kind)
            {
                case CollectibleKind.Star:
                    loaded = Platformer3DModelHelper.AttachNormalized(go.transform, "LevelModels/Star", 0.95f, Vector3.zero, false);
                    break;
                case CollectibleKind.GrandStar:
                    loaded = Platformer3DModelHelper.AttachNormalized(go.transform, "LevelModels/Star", 2.85f, Vector3.zero, false);
                    c.spinSpeed = 80f;
                    var gl = go.AddComponent<Light>();
                    gl.type = LightType.Point;
                    gl.color = new Color(1.0f, 0.86f, 0.25f);
                    gl.intensity = 12f;
                    gl.range = 16f;
                    break;
                case CollectibleKind.ExtraLife:
                    loaded = Platformer3DModelHelper.AttachNormalized(go.transform, "VillageProps/VidaExtra", 1.15f, new Vector3(-90f, 180f, 0f), false);
                    break;
                case CollectibleKind.Health:
                    loaded = Platformer3DModelHelper.AttachNormalized(go.transform, "VillageProps/PocionSalud", 1.05f, Vector3.zero, false);
                    break;
                case CollectibleKind.Armor:
                    loaded = Platformer3DModelHelper.AttachNormalized(go.transform, "VillageProps/ItemArmor", 1.25f, new Vector3(0f, 180f, 0f), false);
                    break;
            }

            if (!loaded)
            {
                var prim = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(prim.GetComponent<Collider>());
                prim.transform.SetParent(go.transform, false);
                prim.transform.localScale = Vector3.one * (kind == CollectibleKind.GrandStar ? 1.8f : 0.7f);
                prim.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }

            return c;
        }

        void Update()
        {
            if (collected || !manager) return;

            if (popping)
            {
                popVel.y -= 16f * Time.deltaTime;
                transform.position += popVel * Time.deltaTime;
                if (transform.position.y <= floorY + 0.65f && popVel.y < 0f)
                {
                    transform.position = new Vector3(transform.position.x, floorY + 0.65f, transform.position.z);
                    basePos = transform.position;
                    popping = false;
                }
            }
            else
            {
                transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * 3.0f + basePos.x) * 0.16f);
            }
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

            var h = manager.ActiveHero;
            if (!h || h.IsDown) return;
            float pickRadius = kind == CollectibleKind.GrandStar ? 2.4f : 1.55f;
            if (Vector3.Distance(h.transform.position + Vector3.up * 0.9f, transform.position) <= pickRadius)
            {
                collected = true;
                manager.OnCollectItem(kind, h);
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// 100%-Visible 3D Treasure Chest using the real `VillageProps/Cofre` & `CofreAbierto` prefabs!
    /// </summary>
    public sealed class Platformer3DChest : MonoBehaviour
    {
        public CollectibleKind reward = CollectibleKind.Health;
        public int bonusStars = 3;
        public Platformer3DManager manager;
        public bool Opened { get; private set; }

        Material starMat, rewardMat;
        GameObject closedVisual;
        GameObject fallbackBox;

        public static Platformer3DChest Create(Platformer3DManager mgr, Vector3 pos, float yaw, CollectibleKind reward, int stars, Material fallbackMat, Material starMat, Material rewardMat)
        {
            // Root has uniform scale (1,1,1) with a clean BoxCollider so models NEVER get distorted or invisible!
            var go = new GameObject("Cofre3D");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(1.5f, 1.3f, 1.2f);

            var c = go.AddComponent<Platformer3DChest>();
            c.manager = mgr;
            c.reward = reward;
            c.bonusStars = stars;
            c.starMat = starMat;
            c.rewardMat = rewardMat;

            c.closedVisual = Platformer3DModelHelper.AttachNormalized(go.transform, "VillageProps/Cofre", 1.55f, new Vector3(-90f, 180f, 0f), alignBottomToZero: true);
            if (!c.closedVisual)
            {
                c.fallbackBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(c.fallbackBox.GetComponent<Collider>());
                c.fallbackBox.transform.SetParent(go.transform, false);
                c.fallbackBox.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                c.fallbackBox.transform.localScale = new Vector3(1.3f, 1.0f, 0.95f);
                c.fallbackBox.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }
            return c;
        }

        public bool TryOpen()
        {
            if (Opened) return false;
            Opened = true;
            BattleSoundManager.Play(BattleSfx.ChestOpen, 0.92f);

            if (closedVisual) closedVisual.SetActive(false);
            if (fallbackBox) fallbackBox.SetActive(false);
            Platformer3DModelHelper.AttachNormalized(transform, "VillageProps/CofreAbierto", 1.55f, new Vector3(0f, 180f, 0f), alignBottomToZero: true);

            Vector3 spawnBase = transform.position + Vector3.up * 0.95f;
            Platformer3DCollectible.Create(manager, spawnBase, reward, rewardMat, popUp: true);
            for (int i = 0; i < bonusStars; i++)
                Platformer3DCollectible.Create(manager, spawnBase, CollectibleKind.Star, starMat, popUp: true);

            if (manager) manager.OnChestOpened(reward);
            return true;
        }
    }

    /// <summary>
    /// 3D Patrolling Enemy constrained cleanly to its floating Asgard-Chaos island.
    /// </summary>
    public sealed class Platformer3DEnemy : MonoBehaviour
    {
        public Platformer3DManager manager;
        public int health = 60;
        public bool Alive => health > 0;

        Vector3 homePos;
        float islandRadius;
        float moveSpeed;
        float nextAttackAt;
        float hitFlashUntil;
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        Material starMat;

        public static Platformer3DEnemy Create(Platformer3DManager mgr, Vector3 pos, float radius, bool goblin, Material starMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = goblin ? "GoblinCaos3D" : "GuardiaCaos3D";
            go.transform.position = pos + Vector3.up * 1.0f;
            var e = go.AddComponent<Platformer3DEnemy>();
            e.manager = mgr;
            e.homePos = go.transform.position;
            e.islandRadius = radius;
            e.health = goblin ? 55 : 80;
            e.moveSpeed = goblin ? 3.5f : 2.6f;
            e.starMat = starMat;
            e.mpb = new MaterialPropertyBlock();

            var prefab = Resources.Load<GameObject>(goblin ? "VillageGoblinVisual" : "VillageEnemy1Visual");
            if (prefab)
            {
                var vis = Instantiate(prefab, go.transform, false);
                vis.transform.localPosition = Vector3.down * 1.0f;
                var oldComp = vis.GetComponent<VillageEnemyVisual>();
                if (oldComp) oldComp.enabled = false;
                go.GetComponent<Renderer>().enabled = false;
                e.renderers = vis.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
                e.renderers = new[] { go.GetComponent<Renderer>() };
            }
            return e;
        }

        public void TakeDamage(int dmg, Vector3 fromPos)
        {
            if (!Alive) return;
            health -= dmg;
            hitFlashUntil = Time.time + 0.16f;
            Vector3 push = transform.position - fromPos;
            push.y = 0f;
            if (push.sqrMagnitude > 0.001f)
            {
                Vector3 candidate = transform.position + push.normalized * 0.8f;
                if (Vector3.Distance(new Vector3(candidate.x, homePos.y, candidate.z), homePos) < islandRadius)
                    transform.position = candidate;
            }

            if (health <= 0)
            {
                BattleSoundManager.Play(BattleSfx.DeadEnemy, 0.88f);
                var col = GetComponent<Collider>();
                if (col) col.enabled = false;
                for (int i = 0; i < 3; i++)
                    Platformer3DCollectible.Create(manager, transform.position, CollectibleKind.Star, starMat, popUp: true);
                var burn = gameObject.AddComponent<ArcadeFireBurnDeath>();
                burn.Begin(gameObject, 0.85f);
                Destroy(gameObject, 0.95f);
            }
        }

        void Update()
        {
            if (!Alive || !manager) return;
            var h = manager.ActiveHero;
            if (h && !h.IsDown && !h.IsLaunching)
            {
                Vector3 toHero = h.transform.position - transform.position;
                float dy = Mathf.Abs(toHero.y);
                toHero.y = 0f;
                float dist = toHero.magnitude;

                if (dy < 3.0f && dist < islandRadius + 2.0f)
                {
                    if (dist > 1.35f)
                    {
                        Vector3 step = toHero.normalized * (moveSpeed * Time.deltaTime);
                        Vector3 next = transform.position + step;
                        if (Vector3.Distance(new Vector3(next.x, homePos.y, next.z), homePos) <= islandRadius)
                            transform.position = next;
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHero.normalized), 10f * Time.deltaTime);
                    }
                    else if (Time.time >= nextAttackAt)
                    {
                        nextAttackAt = Time.time + 1.2f;
                        BattleSoundManager.Play(BattleSfx.Enemy1Attack, 0.78f);
                        h.TakeDamage(15, transform.position);
                    }
                }
            }

            if (renderers != null)
            {
                bool flash = Time.time < hitFlashUntil;
                foreach (var r in renderers)
                {
                    if (!r) continue;
                    if (flash) { mpb.SetColor("_BaseColor", new Color(1f, 0.45f, 0.35f)); r.SetPropertyBlock(mpb); }
                    else r.SetPropertyBlock(null);
                }
            }
        }
    }

    /// <summary>
    /// 3D Magic Bolt fired by the Mage in the 3D Platformer prototype.
    /// </summary>
    public sealed class Platformer3DMagicBolt : MonoBehaviour
    {
        Vector3 dir;
        int damage;
        float dieAt;

        public static void Spawn(Vector3 pos, Vector3 direction, int dmg)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Hechizo3D";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.42f;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.SetColor("_BaseColor", new Color(0.55f, 0.25f, 1.0f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.6f, 0.55f, 2.8f));
            go.GetComponent<Renderer>().sharedMaterial = m;

            var b = go.AddComponent<Platformer3DMagicBolt>();
            b.dir = direction.normalized;
            b.damage = dmg;
            b.dieAt = Time.time + 1.4f;
        }

        void Update()
        {
            transform.position += dir * (18f * Time.deltaTime);
            foreach (var c in Physics.OverlapSphere(transform.position, 0.55f, ~0, QueryTriggerInteraction.Collide))
            {
                if (c.GetComponentInParent<Platformer3DHero>()) continue;
                var chest = c.GetComponentInParent<Platformer3DChest>();
                if (chest) { chest.TryOpen(); BattleSoundManager.Play(BattleSfx.HitMagic, 0.85f); Destroy(gameObject); return; }
                var enemy = c.GetComponentInParent<Platformer3DEnemy>();
                if (enemy && enemy.Alive) { enemy.TakeDamage(damage, transform.position); BattleSoundManager.Play(BattleSfx.HitMagic, 0.85f); Destroy(gameObject); return; }
                if (!c.isTrigger) { Destroy(gameObject); return; }
            }
            if (Time.time >= dieAt) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Gilded Asgardian Checkpoint Obelisk on Island 3 (turns radiant gold, saves respawn, heals both heroes!).
    /// </summary>
    public sealed class Platformer3DCheckpoint : MonoBehaviour
    {
        public Platformer3DManager manager;
        public bool Activated { get; private set; }
        Renderer crystalRend;
        Light crystalLight;

        public static Platformer3DCheckpoint Create(Platformer3DManager mgr, Vector3 pos, Material idleMat, Material goldMat)
        {
            var go = new GameObject("ObeliscoCheckpoint3D");
            go.transform.position = pos;
            var cp = go.AddComponent<Platformer3DCheckpoint>();
            cp.manager = mgr;

            var basePed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(basePed.GetComponent<Collider>());
            basePed.transform.SetParent(go.transform, false);
            basePed.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            basePed.transform.localScale = new Vector3(1.5f, 0.25f, 1.5f);
            basePed.GetComponent<Renderer>().sharedMaterial = goldMat;

            var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(gem.GetComponent<Collider>());
            gem.transform.SetParent(go.transform, false);
            gem.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            gem.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            gem.transform.localScale = new Vector3(0.75f, 1.25f, 0.75f);
            cp.crystalRend = gem.GetComponent<Renderer>();
            cp.crystalRend.sharedMaterial = idleMat;

            cp.crystalLight = go.AddComponent<Light>();
            cp.crystalLight.type = LightType.Point;
            cp.crystalLight.color = new Color(0.28f, 0.85f, 1.0f);
            cp.crystalLight.intensity = 6.5f;
            cp.crystalLight.range = 9f;
            return cp;
        }

        void Update()
        {
            if (crystalRend) crystalRend.transform.Rotate(0f, 65f * Time.deltaTime, 0f, Space.World);
            if (Activated || !manager) return;
            var h = manager.ActiveHero;
            if (!h || h.IsDown) return;
            if (Vector3.Distance(h.transform.position + Vector3.up, transform.position + Vector3.up) < 2.4f)
            {
                Activated = true;
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var gold = new Material(sh);
                gold.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f));
                gold.EnableKeyword("_EMISSION");
                gold.SetColor("_EmissionColor", new Color(2.2f, 1.5f, 0.25f));
                if (crystalRend) crystalRend.sharedMaterial = gold;
                if (crystalLight) crystalLight.color = new Color(1f, 0.85f, 0.2f);
                manager.ActivateCheckpoint(transform.position + Vector3.up * 0.4f);
            }
        }
    }
}
