using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Level 1 Finale — Rock Fortress Siege right before the Exit Portal (x ≈ 225..236):
/// - Cutaway 2D Rock Fortress enclosing the Exit Portal at x = 233.2 (all walls/boulders behind Z >= +0.85 so
///   the camera ALWAYS has a 100% clear view of the heroes & portal inside; also clears foreground mountain blockers!).
/// - 2 Archers on the upper stone parapet firing arrows down + 3 escalating sortie waves of defenders
///   bursting OUT of the fortress to attack the heroes (Physics.IgnoreCollision on enemies so NOBODY gets trapped inside!).
/// - Heavy Destructible Fortress Gate (360 HP) with forged health bar, shake, flash, debris & explosion SFX.
/// </summary>
public sealed class VillageFinalFortress : MonoBehaviour
{
    public const float GateX = 225.0f;
    public const float TriggerX = 204.0f;
    public const int MaxGateHealth = 360;

    public int GateHealth { get; private set; } = MaxGateHealth;
    public bool GateDestroyed => GateHealth <= 0;
    public bool SiegeActivated { get; private set; }
    public int SpawnedWave => spawnedWave;
    public IReadOnlyList<VillageEnemy> SiegeEnemies => siegeEnemies;

    VillageGame game;
    Transform gateDoorVisual;
    BoxCollider gateBlocker;
    readonly List<Renderer> gateRenderers = new List<Renderer>();
    readonly List<Material> gateMaterials = new List<Material>();
    readonly List<Color> gateBaseColors = new List<Color>();
    readonly List<VillageEnemy> siegeEnemies = new List<VillageEnemy>();
    readonly List<DebrisPiece> debris = new List<DebrisPiece>();
    readonly HashSet<Collider> ignoredEnemyColliders = new HashSet<Collider>();

    Vector3 gateRestLocalPos;
    float groundY;
    float shakeUntil;
    float flashUntil;
    float lagHp = MaxGateHealth;
    int spawnedWave;
    float nextWaveEarliestAt;
    bool built;

    struct DebrisPiece
    {
        public Transform tr;
        public Vector3 vel;
        public Vector3 spin;
        public float dieAt;
    }

    public static VillageFinalFortress Ensure(VillageGame owner)
    {
        if (!owner) return null;
        var existing = FindAnyObjectByType<VillageFinalFortress>();
        if (existing) { existing.game = owner; return existing; }
        var go = new GameObject("Fortaleza Final de Rocas");
        var f = go.AddComponent<VillageFinalFortress>();
        f.game = owner;
        f.BuildFortress();
        return f;
    }

    Material FindSceneRockMaterial()
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r || !r.sharedMaterial) continue;
            string n = r.gameObject.name;
            string mn = r.sharedMaterial.name;
            if (n.IndexOf("FloorRock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mn.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                mn.IndexOf("Stone", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return r.sharedMaterial;
            }
        }
        return MakeLitMat(new Color(0.32f, 0.31f, 0.30f), 0.10f, 0.22f);
    }

    static Material MakeLitMat(Color baseColor, float metallic = 0.1f, float smoothness = 0.25f, Color? emission = null)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(sh);
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    void ClearForegroundMountainBlockers()
    {
        // Push back or hide any foreground decorative mountain/rock/cliff props overlapping the fortress interior
        // (x = 221..238) that sit in front of the player plane (z < -0.35) and block the 2D camera view!
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r || r.transform.IsChildOf(transform)) continue;
            if (r.GetComponentInParent<VillageHero>() || r.GetComponentInParent<VillageEnemy>() || r.GetComponentInParent<VillageChest>())
                continue;

            Bounds b = r.bounds;
            bool overlapsFortressX = b.max.x >= GateX - 3.5f && b.min.x <= GateX + 13.0f;
            bool overlapsHeroY = b.max.y >= groundY + 0.5f && b.min.y <= groundY + 6.5f;
            bool inFrontOfPlayers = b.min.z < -0.35f;
            if (!overlapsFortressX || !overlapsHeroY || !inFrontOfPlayers) continue;

            // Only touch visual/mountain/decor objects (never ground floor colliders!)
            string n = r.gameObject.name;
            bool isGroundFloor = b.max.y <= groundY + 0.45f;
            if (isGroundFloor) continue;
            bool looksLikeMountainOrProp =
                n.IndexOf("Monta", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Mountain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Roca", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Cliff", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Muralla", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Pared", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Torre", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.GetComponent<Collider>() == null;

            if (looksLikeMountainOrProp)
            {
                // Push decorative foreground mountain behind the fortress backdrop so it never blocks the camera!
                var t = r.transform;
                t.position = new Vector3(t.position.x, t.position.y, Mathf.Max(t.position.z, 3.8f));
            }
        }
    }

    void BuildFortress()
    {
        if (built || !game) return;
        built = true;

        Vector3 sample = game.SafeSpawn(GateX + 1.5f, 16f);
        groundY = sample.y - 1.25f;
        transform.position = new Vector3(GateX, groundY, 0f);

        ClearForegroundMountainBlockers();

        Material rockMat = FindSceneRockMaterial();
        Material darkRockMat = MakeLitMat(new Color(0.22f, 0.21f, 0.24f), 0.10f, 0.20f);
        Material timberMat = MakeLitMat(new Color(0.36f, 0.22f, 0.11f), 0.05f, 0.22f);
        Material ironMat = MakeLitMat(new Color(0.24f, 0.26f, 0.30f), 0.78f, 0.55f);
        Material torchMat = MakeLitMat(new Color(1.0f, 0.58f, 0.14f), 0f, 0.4f, new Color(2.4f, 1.0f, 0.22f));

        // 1. REAL 3D CUTAWAY FORTRESS MODEL (`FortressE` rotated so doorway faces -X toward heroes, camera wall sliced open!)
        var fortressPrefab = Resources.Load<GameObject>("FortressCutawayVisual");
        if (fortressPrefab)
        {
            var visual = Instantiate(fortressPrefab, transform, false);
            visual.name = "Fortaleza3D_Modelo";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            // Invisible solid gameplay colliders aligned to the real Fortress battlements, roof & rear stone wall
            // Upper battlement top = y 5.75 (archer center y=6.75 -> requires jump-attack from assault rock top y=3.49!)
            CreateInvisibleCollider("Col Almena Superior", new Vector3(4.2f, 5.48f, 0f), new Vector3(7.6f, 0.54f, 3.2f));
            CreateInvisibleCollider("Col Muro Trasero",   new Vector3(11.35f, 4.6f, 0f), new Vector3(1.2f, 9.2f, 4.0f));
            // Elevated rock assault ledge in front of the fortress (y=3.15 -> above solo jump so Warrior + Mage use cooperative [G] lift!)
            CreateSolidBlock("Saliente Roca Asalto", new Vector3(-2.75f, 3.15f, 0f), new Vector3(2.4f, 0.68f, 2.2f), rockMat, true);
        }
        else
        {
            // Fallback cutaway rock fortress if prefab has not been generated yet
            CreateSolidBlock("Almena Frontal Plataforma", new Vector3(1.55f, 5.48f, 0.15f), new Vector3(3.2f, 0.54f, 3.2f), rockMat, true);
            CreateSolidBlock("Saliente Roca Asalto", new Vector3(-2.95f, 3.15f, 0f), new Vector3(2.4f, 0.68f, 2.4f), rockMat, true);
            CreateSolidBlock("Techo Fortaleza", new Vector3(6.8f, 5.85f, 1.35f), new Vector3(9.4f, 0.85f, 3.2f), darkRockMat, true);
            CreateSolidBlock("Muro Trasero Fortaleza", new Vector3(11.3f, 2.75f, 0.85f), new Vector3(1.5f, 5.8f, 3.8f), rockMat, true);
            CreateSolidBlock("Fondo Piedra Fortaleza", new Vector3(5.8f, 2.65f, 2.35f), new Vector3(11.4f, 5.5f, 0.8f), darkRockMat, false);
        }

        // Grounded flaming fortress brazier pillar flanking the stone entrance arch (warm lighting, zero floating!)
        CreateSolidBlock("Pedestal Antorcha", new Vector3(-0.95f, 0.85f, 1.45f), new Vector3(0.46f, 1.70f, 0.46f), ironMat, false);
        var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Llama Fortaleza";
        Destroy(flame.GetComponent<Collider>());
        flame.transform.SetParent(transform, false);
        flame.transform.localPosition = new Vector3(-0.95f, 1.98f, 1.45f);
        flame.transform.localScale = new Vector3(0.46f, 0.62f, 0.46f);
        flame.GetComponent<Renderer>().sharedMaterial = torchMat;

        var gateLightGo = new GameObject("Luz Puerta Fortaleza");
        gateLightGo.transform.SetParent(transform, false);
        gateLightGo.transform.localPosition = new Vector3(-1.4f, 3.0f, -1.2f);
        var gl = gateLightGo.AddComponent<Light>();
        gl.type = LightType.Point;
        gl.color = new Color(1.0f, 0.56f, 0.20f);
        gl.intensity = 7.5f;
        gl.range = 12f;

        // 3. HEAVY DESTRUCTIBLE FORTRESS GATE seated right inside the Fortress stone archway!
        var gateRoot = new GameObject("Puerta Destructible Fortaleza");
        gateRoot.transform.SetParent(transform, false);
        gateRoot.transform.localPosition = new Vector3(0.45f, 1.80f, 0f);
        gateRestLocalPos = gateRoot.transform.localPosition;
        gateDoorVisual = gateRoot.transform;

        gateBlocker = gateRoot.AddComponent<BoxCollider>();
        gateBlocker.size = new Vector3(1.25f, 3.70f, 3.20f);
        var proxy = gateRoot.AddComponent<VillageFortressGateTarget>();
        proxy.fortress = this;

        RegisterGatePart(gateRoot.transform, "Puerta Madera", Vector3.zero, new Vector3(0.68f, 3.55f, 2.35f), new Material(timberMat));
        RegisterGatePart(gateRoot.transform, "Banda Hierro Sup", new Vector3(-0.34f,  1.05f, 0f), new Vector3(0.16f, 0.28f, 2.40f), new Material(ironMat));
        RegisterGatePart(gateRoot.transform, "Banda Hierro Med", new Vector3(-0.34f,  0.00f, 0f), new Vector3(0.16f, 0.30f, 2.40f), new Material(ironMat));
        RegisterGatePart(gateRoot.transform, "Banda Hierro Inf", new Vector3(-0.34f, -1.05f, 0f), new Vector3(0.16f, 0.28f, 2.40f), new Material(ironMat));
        RegisterGatePart(gateRoot.transform, "Sello Fortaleza",  new Vector3(-0.42f,  0.00f, 0f), new Vector3(0.14f, 0.80f, 0.80f),
            MakeLitMat(new Color(0.86f, 0.56f, 0.16f), 0.72f, 0.55f, new Color(0.45f, 0.22f, 0.04f)));
    }

    void CreateInvisibleCollider(string colName, Vector3 localPos, Vector3 size)
    {
        var go = new GameObject(colName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var bc = go.AddComponent<BoxCollider>();
        bc.size = size;
    }

    void CreateSolidBlock(string blockName, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = blockName;
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    void RegisterGatePart(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = partName;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var rend = go.GetComponent<Renderer>();
        rend.sharedMaterial = mat;
        gateRenderers.Add(rend);
        gateMaterials.Add(mat);
        gateBaseColors.Add(mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.gray);
    }

    void IgnoreGateForAllEnemies()
    {
        if (!gateBlocker || !gateBlocker.enabled) return;
        foreach (var e in FindObjectsByType<VillageEnemy>(FindObjectsInactive.Exclude))
        {
            if (!e) continue;
            foreach (var c in e.GetComponentsInChildren<Collider>(true))
            {
                if (c && !ignoredEnemyColliders.Contains(c))
                {
                    Physics.IgnoreCollision(gateBlocker, c, true);
                    ignoredEnemyColliders.Add(c);
                }
            }
        }
    }

    void ActivateSiege()
    {
        if (SiegeActivated) return;
        SiegeActivated = true;
        spawnedWave = 1;
        nextWaveEarliestAt = Time.time + 5.5f;

        // 2 Archers perched higher atop the Fortress front battlements (top y=5.75 -> requires jumping to strike!)
        SpawnSiegeEnemy("Arquero Fortaleza 1", new Vector3(GateX + 0.65f, groundY + 6.95f, 0f), ranged: true, goblin: false, hp: 55, dmg: 14);
        SpawnSiegeEnemy("Arquero Fortaleza 2", new Vector3(GateX + 2.85f, groundY + 6.95f, 0f), ranged: true, goblin: false, hp: 55, dmg: 14);

        // Wave 1: 3 defenders charging straight OUT from the fortress gate!
        SpawnSiegeEnemy("Defensor Fortaleza 1", new Vector3(GateX - 1.5f, groundY + 1.15f, 0f), ranged: false, goblin: false, hp: 65, dmg: 14);
        SpawnSiegeEnemy("Defensor Fortaleza 2", new Vector3(GateX - 2.8f, groundY + 1.15f, 0f), ranged: false, goblin: true,  hp: 55, dmg: 12);
        SpawnSiegeEnemy("Defensor Fortaleza 3", new Vector3(GateX - 4.4f, groundY + 1.15f, 0f), ranged: false, goblin: false, hp: 70, dmg: 14);

        IgnoreGateForAllEnemies();

        if (game)
            game.notice = "¡ASEDIO A LA FORTALEZA! Resiste a los enemigos que salen, vence a los arqueros y destruye la puerta.";
    }

    void SpawnReinforcementWave(int waveNum)
    {
        spawnedWave = waveNum;
        nextWaveEarliestAt = Time.time + 6.0f;

        // Burst OUT right in front of the fortress gate so they charge straight into battle!
        SpawnSiegeEnemy($"Refuerzo Fortaleza W{waveNum}A", new Vector3(GateX - 1.3f, groundY + 1.15f, 0f), ranged: false, goblin: true,  hp: 55, dmg: 13);
        SpawnSiegeEnemy($"Refuerzo Fortaleza W{waveNum}B", new Vector3(GateX - 2.4f, groundY + 1.15f, 0f), ranged: false, goblin: false, hp: 70, dmg: 15);
        if (waveNum >= 3)
            SpawnSiegeEnemy($"Refuerzo Fortaleza W{waveNum}C", new Vector3(GateX - 1.8f, groundY + 1.15f, 0f), ranged: false, goblin: true, hp: 60, dmg: 14);

        IgnoreGateForAllEnemies();
        BattleSoundManager.Play(BattleSfx.Enemy1Attack, 0.80f);
        if (game)
            game.notice = $"¡OLEADA {waveNum} DE LA FORTALEZA! ¡Salen más defensores — resiste y derriba la puerta!";
    }

    int CountAliveMeleeSiegeEnemies()
    {
        int alive = 0;
        for (int i = 0; i < siegeEnemies.Count; i++)
        {
            var e = siegeEnemies[i];
            if (e && e.gameObject.activeInHierarchy && e.health > 0 && !e.ranged)
                alive++;
        }
        return alive;
    }

    void SpawnSiegeEnemy(string enemyName, Vector3 pos, bool ranged, bool goblin, int hp, int dmg)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = enemyName;
        go.transform.position = pos;
        var e = go.AddComponent<VillageEnemy>();
        e.isSiegeSpawned = true;
        e.fortressArcher = ranged;
        e.ranged = ranged;
        e.goblin = goblin;
        e.health = hp;
        e.damage = dmg;
        e.detectionRange = ranged ? 24f : 26f;
        e.leashRadius = 26f;
        e.patrolRadius = ranged ? 0.5f : 6.0f;
        e.moveSpeed = goblin ? 3.2f : 2.6f;
        e.cooldown = ranged ? 1.55f : 1.20f;
        if (!VillageOnline.CanSimulate)
        {
            var cc = go.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
        }
        siegeEnemies.Add(e);
    }

    public bool TryHitGate(int damage, Vector3 hitPoint)
    {
        if (!VillageOnline.CanSimulate) return false;
        if (GateDestroyed || damage <= 0) return false;
        GateHealth = Mathf.Max(0, GateHealth - damage);
        shakeUntil = Time.time + 0.18f;
        flashUntil = Time.time + 0.11f;
        SpawnDebris(hitPoint, GateDestroyed ? 16 : 4);

        if (GateDestroyed)
        {
            BattleSoundManager.Play(BattleSfx.DoorDestroyFortress, 1.0f);
            BattleSoundManager.Play(BattleSfx.ExplosionBomb, 0.78f);
            if (gateBlocker) gateBlocker.enabled = false;
            if (gateDoorVisual) gateDoorVisual.gameObject.SetActive(false);
            if (game)
                game.notice = "¡PUERTA DE LA FORTALEZA DESTRUIDA! ¡Entra y cruza el portal al Nivel 2!";
        }
        else
        {
            float dmgFrac = 1f - (float)GateHealth / MaxGateHealth;
            if (gateDoorVisual)
                gateDoorVisual.localRotation = Quaternion.Euler(0f, 0f, -dmgFrac * 6.5f);
        }
        return true;
    }

    public void ApplyNetworkState(int netGateHealth, bool netSiegeActivated, int netSpawnedWave)
    {
        if (VillageOnline.CanSimulate) return;

        // Mirror siege waves deterministically so SiegeEnemies[] indices match Host 1:1!
        if (netSiegeActivated && !SiegeActivated)
            ActivateSiege();
        if (netSpawnedWave >= 2 && spawnedWave < 2)
            SpawnReinforcementWave(2);
        if (netSpawnedWave >= 3 && spawnedWave < 3)
            SpawnReinforcementWave(3);

        // If gate was reset on Host (e.g., team wipe restart), restore gate cleanly
        if (netGateHealth > GateHealth && netGateHealth >= MaxGateHealth)
        {
            GateHealth = MaxGateHealth;
            lagHp = MaxGateHealth;
            if (gateBlocker) gateBlocker.enabled = true;
            if (gateDoorVisual)
            {
                gateDoorVisual.gameObject.SetActive(true);
                gateDoorVisual.localPosition = gateRestLocalPos;
                gateDoorVisual.localRotation = Quaternion.identity;
            }
            return;
        }

        if (netGateHealth < GateHealth)
        {
            bool justDestroyed = GateHealth > 0 && netGateHealth <= 0;
            GateHealth = Mathf.Max(0, netGateHealth);
            shakeUntil = Time.time + 0.18f;
            flashUntil = Time.time + 0.11f;
            Vector3 hitPt = gateDoorVisual ? gateDoorVisual.position : transform.position + new Vector3(0.45f, 1.8f, 0f);
            SpawnDebris(hitPt, justDestroyed ? 16 : 4);

            if (justDestroyed)
            {
                BattleSoundManager.Play(BattleSfx.DoorDestroyFortress, 1.0f);
                BattleSoundManager.Play(BattleSfx.ExplosionBomb, 0.78f);
                if (gateBlocker) gateBlocker.enabled = false;
                if (gateDoorVisual) gateDoorVisual.gameObject.SetActive(false);
            }
            else if (gateDoorVisual)
            {
                float dmgFrac = 1f - (float)GateHealth / MaxGateHealth;
                gateDoorVisual.localRotation = Quaternion.Euler(0f, 0f, -dmgFrac * 6.5f);
            }
        }
        else
        {
            GateHealth = Mathf.Clamp(netGateHealth, 0, MaxGateHealth);
            if (GateDestroyed)
            {
                if (gateBlocker) gateBlocker.enabled = false;
                if (gateDoorVisual) gateDoorVisual.gameObject.SetActive(false);
            }
        }
    }

    public bool IsInMeleeRange(Vector3 heroPos, float facing, float range)
    {
        if (GateDestroyed || !gateDoorVisual) return false;
        Vector3 delta = gateDoorVisual.position - heroPos;
        return Mathf.Abs(delta.y) < 3.2f && delta.x * facing >= -0.4f && Mathf.Abs(delta.x) <= range + 0.9f;
    }

    public void ResetFortress()
    {
        for (int i = 0; i < siegeEnemies.Count; i++)
            if (siegeEnemies[i]) Destroy(siegeEnemies[i].gameObject);
        siegeEnemies.Clear();
        ignoredEnemyColliders.Clear();

        for (int i = 0; i < debris.Count; i++)
            if (debris[i].tr) Destroy(debris[i].tr.gameObject);
        debris.Clear();

        GateHealth = MaxGateHealth;
        lagHp = MaxGateHealth;
        SiegeActivated = false;
        spawnedWave = 0;
        nextWaveEarliestAt = 0f;
        shakeUntil = 0f;
        flashUntil = 0f;

        if (gateDoorVisual)
        {
            gateDoorVisual.gameObject.SetActive(true);
            gateDoorVisual.localPosition = gateRestLocalPos;
            gateDoorVisual.localRotation = Quaternion.identity;
        }
        if (gateBlocker) gateBlocker.enabled = true;
        for (int i = 0; i < gateMaterials.Count && i < gateBaseColors.Count; i++)
            if (gateMaterials[i] && gateMaterials[i].HasProperty("_BaseColor"))
                gateMaterials[i].SetColor("_BaseColor", gateBaseColors[i]);
    }

    void SpawnDebris(Vector3 origin, int count)
    {
        var rockMat = gateMaterials.Count > 0 ? gateMaterials[0] : null;
        for (int i = 0; i < count; i++)
        {
            var chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "Escombro Fortaleza";
            Destroy(chunk.GetComponent<Collider>());
            chunk.transform.position = origin + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.8f, 1.0f), Random.Range(-0.7f, 0.7f));
            chunk.transform.localScale = Vector3.one * Random.Range(0.18f, 0.44f);
            if (rockMat) chunk.GetComponent<Renderer>().sharedMaterial = rockMat;
            debris.Add(new DebrisPiece
            {
                tr = chunk.transform,
                vel = new Vector3(Random.Range(-5.5f, 3.2f), Random.Range(2.5f, 7.5f), Random.Range(-2.2f, 2.2f)),
                spin = new Vector3(Random.Range(-260f, 260f), Random.Range(-260f, 260f), Random.Range(-260f, 260f)),
                dieAt = Time.time + Random.Range(0.75f, 1.45f)
            });
        }
    }

    void Update()
    {
        if (!game) return;

        // Keep gate collider ignored for all enemies (including newly spawned ones whose CharacterController initializes in Start!)
        if (!GateDestroyed)
            IgnoreGateForAllEnemies();

        // Only authoritative Host (or local singleplayer) spawns fortress waves! Online Clients mirror via VillageNetworkWorld!
        if (VillageOnline.CanSimulate)
        {
            if (!SiegeActivated)
            {
                float maxX = -999f;
                if (game.warrior && !game.warrior.IsDown) maxX = Mathf.Max(maxX, game.warrior.transform.position.x);
                if (game.mage && !game.mage.IsDown) maxX = Mathf.Max(maxX, game.mage.transform.position.x);
                if (maxX >= TriggerX)
                    ActivateSiege();
            }
            else if (!GateDestroyed && Time.time >= nextWaveEarliestAt)
            {
                int aliveMelee = CountAliveMeleeSiegeEnemies();
                float hpFrac = (float)GateHealth / MaxGateHealth;
                if (spawnedWave == 1 && (aliveMelee <= 1 || hpFrac <= 0.70f))
                    SpawnReinforcementWave(2);
                else if (spawnedWave == 2 && (aliveMelee <= 1 || hpFrac <= 0.35f))
                    SpawnReinforcementWave(3);
            }
        }

        if (gateDoorVisual && !GateDestroyed)
        {
            if (Time.time < shakeUntil)
                gateDoorVisual.localPosition = gateRestLocalPos + new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(-0.04f, 0.04f), 0f);
            else
                gateDoorVisual.localPosition = gateRestLocalPos;

            bool flashing = Time.time < flashUntil;
            for (int i = 0; i < gateMaterials.Count; i++)
            {
                if (!gateMaterials[i] || !gateMaterials[i].HasProperty("_BaseColor")) continue;
                gateMaterials[i].SetColor("_BaseColor", flashing ? new Color(1.0f, 0.85f, 0.55f) : gateBaseColors[i]);
            }
        }

        lagHp = Mathf.MoveTowards(lagHp, GateHealth, 95f * Time.deltaTime);

        for (int i = debris.Count - 1; i >= 0; i--)
        {
            var d = debris[i];
            if (!d.tr || Time.time >= d.dieAt)
            {
                if (d.tr) Destroy(d.tr.gameObject);
                debris.RemoveAt(i);
                continue;
            }
            d.vel.y -= 18f * Time.deltaTime;
            d.tr.position += d.vel * Time.deltaTime;
            d.tr.Rotate(d.spin * Time.deltaTime);
            debris[i] = d;
        }
    }

    void OnGUI()
    {
        if (!game || GateDestroyed || VillageIntroDialogue.IsActive || Kingdoms.Menu.BattlePauseMenu.IsPaused) return;
        float heroX = game.ActiveHero ? game.ActiveHero.transform.position.x : 0f;
        if (heroX < 208f) return;

        var prev = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));
        try
        {
            VillageFantasyHUD.DrawForgedBossBar(
                new Rect(390f, 92f, 500f, 54f),
                $"PUERTA DE LA FORTALEZA · OLEADA {Mathf.Max(1, spawnedWave)}/3",
                GateHealth,
                MaxGateHealth,
                lagHp);
        }
        finally
        {
            GUI.matrix = prev;
        }
    }
}

/// <summary>
/// Simple collider proxy on the destructible fortress gate so projectiles (VillageBolt) hit it cleanly.
/// </summary>
public sealed class VillageFortressGateTarget : MonoBehaviour
{
    public VillageFinalFortress fortress;
    public void Hit(int damage, Vector3 hitPoint)
    {
        if (fortress) fortress.TryHitGate(damage, hitPoint);
    }
}
