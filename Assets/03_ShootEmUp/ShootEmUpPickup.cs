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

            if (kind == PickupKind.Armor && !transform.Find("EscudoPickup3D"))
            {
                var prefab = Resources.Load<GameObject>("VillageProps/ItemArmor");
                if (prefab)
                {
                    foreach (Transform c in transform) c.gameObject.SetActive(false);
                    var inst = Instantiate(prefab, transform, false);
                    inst.name = "EscudoPickup3D";
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localScale = Vector3.one * 1.15f;
                    foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
                }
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

        void Update()
        {
            if (collected) return;
            EnsureInitialized();
            transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * 3f + basePos.x) * 0.14f);
            transform.Rotate(0f, 65f * Time.deltaTime, 0f);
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
                        ok = manager.CollectExtraLife(uniqueId, h, "¡Vida Extra de Animal Ágil (+1 Vida de Equipo)!");
                        break;
                    case PickupKind.ValkyrieLife:
                        ok = manager.CollectExtraLife(uniqueId, h, "¡Vida Extra de Valkiria (+1 Vida de Equipo)!");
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
