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
            collected = false;
            transform.position = basePos;
            gameObject.SetActive(true);
        }

        public void ApplyNetworkState(bool available)
        {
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
            float rx = Mathf.Max(pickupRadius, flight ? 2.25f : 1.95f);
            float ry = Mathf.Max(pickupRadius + 0.35f, flight ? 2.25f : 2.15f);
            Vector3 pPos = basePos;

            var heroes = manager.heroes;
            for (int i = 0; i < heroes.Length; i++)
            {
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
                        if (h.IsValkyrie && h.armor < manager.config.maxValkyrieArmor)
                        {
                            h.AddArmor(25);
                            manager.SetNotice($"¡Valkiria obtuvo +25 Armadura ({h.armor}/{manager.config.maxValkyrieArmor})!", 2.5f);
                            ok = true;
                        }
                        else if (h.health < manager.config.maxHealth)
                        {
                            h.Heal(20);
                            h.GrantInvulnerability(2.5f);
                            manager.SetNotice($"¡{h.DisplayName} obtuvo Protección (+20 HP y escudo 2.5 s)!", 2.5f);
                            ok = true;
                        }
                        else
                        {
                            h.GrantInvulnerability(3.0f);
                            manager.AddScore(200);
                            manager.SetNotice($"¡{h.DisplayName} obtuvo Escudo Temporal (3 s) y +200 pts!", 2.5f);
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
                    collected = true;
                    gameObject.SetActive(false);
                    return;
                }
            }
        }
    }
}
