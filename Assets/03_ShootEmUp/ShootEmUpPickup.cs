using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public sealed class ShootEmUpPickup : MonoBehaviour
    {
        public PickupKind kind = PickupKind.Health;
        public string uniqueId;
        public float pickupRadius = 1.35f;

        public bool Available => !collected;

        Vector3 basePos;
        bool collected;
        bool initialized;

        void Awake()
        {
            basePos = transform.position;
        }

        void Start()
        {
            EnsureInitialized();
        }

        void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            if (basePos == Vector3.zero && transform.position != Vector3.zero)
                basePos = transform.position;
            if (string.IsNullOrEmpty(uniqueId))
                uniqueId = $"{kind}_{Mathf.RoundToInt(basePos.x)}_{Mathf.RoundToInt(basePos.y)}";

            if (kind == PickupKind.Star)
            {
                // Remove ALL stars in Level 3 (OnFoot & Flight) so ZERO hidden/invisible stars remain!
                collected = true;
                gameObject.SetActive(false);
                return;
            }

            if (kind == PickupKind.Armor && !transform.Find("EscudoSciFi3D"))
            {
                BuildSciFiShieldVisual();
            }

            if (kind == PickupKind.PowerBoost && !transform.Find("PlasmaCore3D"))
            {
                BuildSciFiPlasmaVisual();
            }

            if (kind == PickupKind.AnimalLife || kind == PickupKind.ValkyrieLife || kind == PickupKind.ExtraLife)
            {
                string key = kind == PickupKind.ValkyrieLife ? "VillageProps/ValkiriaLife" : "VillageProps/AnimalLife";
                if (!transform.Find("EstatuaVida3D"))
                {
                    var prefab = Resources.Load<GameObject>(key);
                    if (prefab)
                    {
                        foreach (Transform c in transform) c.gameObject.SetActive(false);
                        var inst = Instantiate(prefab, transform, false);
                        inst.name = "EstatuaVida3D";
                        inst.transform.localPosition = Vector3.zero;
                        inst.transform.localScale = Vector3.one * 1.15f;
                        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
                    }
                }
            }
        }

        public void ResetPickup()
        {
            EnsureInitialized();
            if (kind == PickupKind.Star)
            {
                collected = true;
                gameObject.SetActive(false);
                return;
            }
            collected = false;
            transform.position = basePos;
            gameObject.SetActive(true);
        }

        public void ApplyNetworkState(bool available)
        {
            if (kind == PickupKind.Star) available = false;
            collected = !available;
            if (gameObject.activeSelf != available)
                gameObject.SetActive(available);
        }

        Transform spinRingA, spinRingB;

        static Material MakeGlowMat(Color color, Color emission)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", 0.55f);
            m.SetFloat("_Smoothness", 0.85f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            return m;
        }

        static GameObject MakeNoCol(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        void HideBaseVisuals()
        {
            var selfMr = GetComponent<MeshRenderer>();
            if (selfMr) selfMr.enabled = false;
            foreach (Transform c in transform) c.gameObject.SetActive(false);
        }

        void BuildSciFiShieldVisual()
        {
            HideBaseVisuals();
            var root = new GameObject("EscudoSciFi3D").transform;
            root.SetParent(transform, false);

            var rimMat  = MakeGlowMat(new Color(0.22f, 0.88f, 1.0f), new Color(0.18f, 0.95f, 1.45f));
            var faceMat = MakeGlowMat(new Color(0.10f, 0.36f, 0.62f), new Color(0.10f, 0.45f, 0.85f));
            var coreMat = MakeGlowMat(new Color(0.95f, 0.98f, 1.0f), new Color(0.75f, 1.35f, 1.75f));

            // Sculpted layered Sci-Fi Energy Shield crest (main hex-plate + lower V-tip + glowing tech rim + core emblem)
            MakeNoCol(PrimitiveType.Cube, "EscudoPlaca", root, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.72f, 0.78f, 0.14f), faceMat);
            MakeNoCol(PrimitiveType.Cube, "EscudoPunta", root, new Vector3(0f, -0.32f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.46f, 0.46f, 0.14f), faceMat);
            MakeNoCol(PrimitiveType.Cube, "BordeSup", root, new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(0.84f, 0.10f, 0.20f), rimMat);
            MakeNoCol(PrimitiveType.Cube, "BordeIzq", root, new Vector3(-0.38f, 0.08f, 0f), Vector3.zero, new Vector3(0.10f, 0.82f, 0.20f), rimMat);
            MakeNoCol(PrimitiveType.Cube, "BordeDer", root, new Vector3(0.38f, 0.08f, 0f), Vector3.zero, new Vector3(0.10f, 0.82f, 0.20f), rimMat);
            // Glowing energy diamond core on both front and back faces
            MakeNoCol(PrimitiveType.Cube, "NucleoEscudo", root, Vector3.zero, new Vector3(0f, 0f, 45f), new Vector3(0.30f, 0.30f, 0.24f), coreMat);

            // Orbiting energy ring around the shield
            var ring = new GameObject("AroEscudo").transform;
            ring.SetParent(root, false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                MakeNoCol(PrimitiveType.Cube, $"Seg_{i}", ring,
                    new Vector3(Mathf.Cos(a) * 0.62f, Mathf.Sin(a) * 0.62f, 0f),
                    new Vector3(0f, 0f, a * Mathf.Rad2Deg),
                    new Vector3(0.08f, 0.22f, 0.08f), rimMat);
            }
            spinRingA = ring;
        }

        void BuildSciFiPlasmaVisual()
        {
            HideBaseVisuals();
            var root = new GameObject("PlasmaCore3D").transform;
            root.SetParent(transform, false);

            var plasmaMat = MakeGlowMat(new Color(1.0f, 0.56f, 0.12f), new Color(1.85f, 0.72f, 0.12f));
            var energyMat = MakeGlowMat(new Color(0.28f, 0.94f, 1.0f), new Color(0.35f, 1.40f, 1.85f));
            var sparkMat  = MakeGlowMat(new Color(1.0f, 0.96f, 0.72f), new Color(2.0f, 1.65f, 0.70f));

            // Glowing double-diamond plasma crystal core
            MakeNoCol(PrimitiveType.Cube, "CristalPlasmaA", root, Vector3.zero, new Vector3(45f, 45f, 0f), new Vector3(0.44f, 0.44f, 0.44f), plasmaMat);
            MakeNoCol(PrimitiveType.Cube, "CristalPlasmaB", root, Vector3.zero, new Vector3(0f, 45f, 45f), new Vector3(0.36f, 0.56f, 0.36f), sparkMat);

            // Dual tilted gyroscope energy rings orbiting the plasma core
            var ringA = new GameObject("AroPlasmaA").transform;
            ringA.SetParent(root, false);
            ringA.localRotation = Quaternion.Euler(32f, 0f, 22f);
            var ringB = new GameObject("AroPlasmaB").transform;
            ringB.SetParent(root, false);
            ringB.localRotation = Quaternion.Euler(-32f, 0f, -22f);

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * 0.58f, 0f, Mathf.Sin(a) * 0.58f);
                MakeNoCol(PrimitiveType.Cube, $"P_A{i}", ringA, pos, new Vector3(0f, -a * Mathf.Rad2Deg, 0f), new Vector3(0.08f, 0.08f, 0.24f), energyMat);
                MakeNoCol(PrimitiveType.Cube, $"P_B{i}", ringB, pos, new Vector3(0f, -a * Mathf.Rad2Deg, 0f), new Vector3(0.08f, 0.08f, 0.22f), plasmaMat);
            }
            spinRingA = ringA;
            spinRingB = ringB;
        }

        void Update()
        {
            if (collected) return;
            EnsureInitialized();
            transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * 3f + basePos.x) * 0.14f);
            transform.Rotate(0f, 65f * Time.deltaTime, 0f);
            if (spinRingA) spinRingA.Rotate(0f, 110f * Time.deltaTime, 75f * Time.deltaTime, Space.Self);
            if (spinRingB) spinRingB.Rotate(80f * Time.deltaTime, -125f * Time.deltaTime, 0f, Space.Self);
        }

        // Called deterministically every simulation tick by ShootEmUpManager (Local & Online Host) so pickups NEVER fail or get skipped!
        public void TryCollectStep(ShootEmUpManager manager)
        {
            if (collected || !gameObject.activeSelf || !manager || manager.externalClientMode) return;
            EnsureInitialized();

            bool flight = manager.Mode == LevelMode.Flight || manager.Mode == LevelMode.TransitionToFlight;
            // Never trigger phantom off-screen pickup sounds while flying!
            if (flight && Mathf.Abs(basePos.x - manager.ScrollX) > manager.config.viewportHalfWidth + 1.0f)
                return;
            float rx = Mathf.Max(pickupRadius, flight ? 1.75f : 1.85f);
            float ry = Mathf.Max(pickupRadius + 0.25f, flight ? 1.75f : 2.0f);
            Vector3 pPos = basePos;

            var heroes = manager.heroes;
            for (int i = 0; i < heroes.Length; i++)
            {
                // In local single-player Flight, ignore passive parked partner so only YOUR hero triggers pickups!
                if (flight && !manager.IsOnlineSession && i != manager.ActiveLocalHero) continue;
                var h = heroes[i];
                if (!h || h.IsDown) continue;

                float dx = Mathf.Abs(pPos.x - h.transform.position.x);
                if (dx > rx) continue;

                float heroFootY = h.transform.position.y;
                float heroMidY = h.BodyCenter.y;
                float heroHeadY = heroFootY + (h.IsCrouching ? 1.0f : 1.75f);
                float dy = Mathf.Min(
                    Mathf.Abs(pPos.y - heroMidY),
                    Mathf.Min(Mathf.Abs(pPos.y - (heroFootY + 0.45f)), Mathf.Abs(pPos.y - heroHeadY)));
                if (dy > ry) continue;

                bool ok = false;
                switch (kind)
                {
                    case PickupKind.Health:
                        ok = manager.CollectHealth(h);
                        break;
                    case PickupKind.ExtraLife:
                        ok = manager.CollectExtraLife(uniqueId, h, null);
                        break;
                    case PickupKind.AnimalLife:
                        ok = manager.CollectExtraLife(uniqueId, h, "¡Vida Extra de Kethra (+1 Vida)!");
                        break;
                    case PickupKind.ValkyrieLife:
                        ok = manager.CollectExtraLife(uniqueId, h, "¡Vida Extra de Valkiria (+1 Vida)!");
                        break;
                    case PickupKind.Armor:
                        if (h.armor < manager.config.maxValkyrieArmor)
                        {
                            h.AddArmor(30);
                            manager.SetNotice($"¡{h.DisplayName} obtuvo Escudo de Energía ({h.armor}/{manager.config.maxValkyrieArmor}) — bloquea daño!", 2.6f);
                            ok = true;
                        }
                        else
                        {
                            h.GrantInvulnerability(3.0f);
                            manager.AddScore(200);
                            manager.SetNotice($"¡Escudo al máximo! {h.DisplayName} +3 s invulnerable y +200 pts", 2.4f);
                            ok = true;
                        }
                        break;
                    case PickupKind.PowerBoost:
                        h.GrantPowerBoost(10f);
                        manager.SetNotice($"¡{h.DisplayName} obtuvo Sobrecarga de Plasma (10 s)!", 2.6f);
                        ok = true;
                        break;
                    case PickupKind.Star:
                        manager.AddStar();
                        ok = true;
                        break;
                }

                if (ok)
                {
                    switch (kind)
                    {
                        case PickupKind.Star: BattleSoundManager.Play(BattleSfx.StarPickUp, 0.65f, 0.08f, 0.05f); break;
                        case PickupKind.Armor: BattleSoundManager.Play(BattleSfx.ShieldEnergyActive, 0.92f); break;
                        case PickupKind.PowerBoost: BattleSoundManager.Play(BattleSfx.PlasmaItemPick, 0.92f); break;
                        default: BattleSoundManager.Play(BattleSfx.PotionPick, 0.88f); break;
                    }
                    collected = true;
                    gameObject.SetActive(false);
                    return;
                }
            }
        }
    }
}
