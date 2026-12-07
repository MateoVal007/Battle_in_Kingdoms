using UnityEngine;

public class VillageChest : MonoBehaviour
{
    public string reward = "Salud";
    public Transform lid;
    public bool opened;
    public bool keepOnRetry;

    GameObject loot;
    Transform closedModel;
    Transform openModel;
    Vector3 openBaseScale = Vector3.one;
    float popElapsed = 1f;
    Vector3 lootStartPos, lootEndPos;
    Vector3 lootFinalScale = Vector3.one * 0.65f;
    bool poppingLoot;

    void Awake()
    {
        closedModel = VillagePropModels.Attach(gameObject, "Cofre");
        if (closedModel)
            foreach (var r in closedModel.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        UpdateModel();
    }

    void EnsureOpenModel()
    {
        if (openModel) return;
        openModel = VillagePropModels.Attach(gameObject, "CofreAbierto");
        if (openModel)
        {
            openBaseScale = openModel.localScale;
            foreach (var r in openModel.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        }
    }

    void UpdateModel()
    {
        if (opened) EnsureOpenModel();

        if (openModel)
        {
            if (closedModel) closedModel.gameObject.SetActive(!opened);
            openModel.gameObject.SetActive(opened);
            if (opened) openModel.localScale = openBaseScale;
        }
        else if (closedModel)
        {
            closedModel.gameObject.SetActive(true);
            var tint = new MaterialPropertyBlock();
            if (opened) tint.SetColor("_BaseColor", new Color(.6f, .6f, .6f));
            foreach (var r in closedModel.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.SetPropertyBlock(opened ? tint : null);
            }
        }
    }

    public bool LootActive => loot && loot.activeSelf;

    public void ApplyRemote(bool open, bool rewardActive)
    {
        if (open && !opened) Hit();
        if (!open && opened) ResetChest();
        if (loot) loot.SetActive(rewardActive);
    }

    void Update()
    {
        if (lid)
            lid.localRotation = Quaternion.Slerp(lid.localRotation, Quaternion.Euler(opened ? -105 : 0, 0, 0), 1 - Mathf.Exp(-8 * Time.deltaTime));

        if (poppingLoot)
        {
            popElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(popElapsed / 0.42f);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            // Subtle elastic bounce on the newly opened chest!
            if (openModel)
            {
                float bounce = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f;
                openModel.localScale = new Vector3(openBaseScale.x * bounce, openBaseScale.y * (1f + Mathf.Sin(t * Mathf.PI) * 0.16f), openBaseScale.z * bounce);
            }

            if (loot && loot.activeSelf)
            {
                float arc = Mathf.Sin(t * Mathf.PI) * 0.45f;
                loot.transform.position = Vector3.Lerp(lootStartPos, lootEndPos, easeOut) + Vector3.up * arc;
                loot.transform.localScale = Vector3.Lerp(lootFinalScale * 0.25f, lootFinalScale, easeOut);
            }

            if (t >= 1f)
            {
                poppingLoot = false;
                if (openModel) openModel.localScale = openBaseScale;
                if (loot && loot.activeSelf)
                {
                    loot.transform.position = lootEndPos;
                    loot.transform.localScale = lootFinalScale;
                    var ambient = loot.GetComponent<VillageAmbient>();
                    if (ambient) ambient.enabled = true;
                }
            }
        }
    }

    public void Hit()
    {
        if (opened) return;
        opened = true;
        BattleSoundManager.Play(BattleSfx.ChestOpen, 0.9f);
        UpdateModel();
        var col = GetComponent<Collider>();
        if (col) col.enabled = false;

        lootStartPos = transform.position + Vector3.up * 0.32f;
        lootEndPos = transform.position + Vector3.up * 1.18f;
        lootFinalScale = Vector3.one * 0.65f;

        loot = GameObject.CreatePrimitive(reward == "Salud" ? PrimitiveType.Sphere : PrimitiveType.Cube);
        loot.name = "Recompensa cofre · " + reward;
        loot.transform.position = lootStartPos;
        loot.transform.localScale = lootFinalScale;
        loot.GetComponent<Collider>().isTrigger = true;

        if (!VillagePropModels.Attach(loot, reward))
            loot.GetComponent<Renderer>().material.color = reward == "Vida extra" ? new Color(.35f, 1, .7f)
                : reward == "Salud" ? new Color(1, .25f, .45f)
                : reward == "Hielo" ? Color.cyan
                : reward == "Fuego" ? new Color(1, .45f, 0)
                : Color.yellow;

        var zone = loot.AddComponent<VillageZone>();
        zone.kind = reward;
        zone.spawnedByChest = true;

        var ambient = loot.AddComponent<VillageAmbient>();
        bool isShieldProp = reward == "Armadura" || reward == "Equipo";
        ambient.bob = isShieldProp ? .09f : .12f;
        ambient.rotation = isShieldProp ? Vector3.zero : new Vector3(0, 50, 0);
        ambient.enabled = false; // Enabled right after the pop-out arc finishes!

        loot.transform.localScale = lootFinalScale * 0.25f;
        popElapsed = 0f;
        poppingLoot = true;
    }

    public void ResetChest()
    {
        poppingLoot = false;
        if (loot) { loot.SetActive(false); Destroy(loot); }
        opened = false;
        UpdateModel();
        var col = GetComponent<Collider>();
        if (col) col.enabled = true;
    }
}
