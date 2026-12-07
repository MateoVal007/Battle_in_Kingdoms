using UnityEngine;
public class VillageZone : MonoBehaviour
{
    public string kind;
    public float checkpointX;
    public bool spawnedByChest;
    bool consumed;
    void Start()
    {
        if (kind == "Checkpoint")
        {
            // Checkpoints removed from Level 1 per design: hide visuals & disable trigger cleanly!
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = false;
            return;
        }
        VillagePropModels.Attach(gameObject,kind); VillageHazardModels.Attach(this);
    }
    public void ResetPickup(){if(kind=="Checkpoint")return;consumed=false;gameObject.SetActive(true);}
    void OnTriggerEnter(Collider collider) { Apply(collider); }
    void OnTriggerStay(Collider collider) { Apply(collider); }
    void Apply(Collider collider)
    {
        if(!VillageOnline.CanSimulate)return;
        if(consumed||!gameObject.activeInHierarchy)return;
        if(kind=="Checkpoint")return;
        var hero=collider.GetComponent<VillageHero>();
        if(!hero || !hero.game || hero.IsDown)return;
        if(kind=="Espinos"||kind=="Veneno"){hero.Damage(kind=="Espinos"?20:10);return;}
        if (kind == "Vida extra" || kind == "Vida extra mago")
        {
            if (hero.isMage != (kind == "Vida extra mago")) return;
            hero.extraLives++;
            BattleSoundManager.Play(BattleSfx.PotionPick, 0.9f);
            hero.game.notice = "Reserva descubierta · +1 vida extra para " + (hero.isMage ? "el mago" : "el guerrero");
        }
        else if(kind=="Salud"){consumed=true;if(!hero.game.CollectHealth(hero)){consumed=false;return;}BattleSoundManager.Play(BattleSfx.PotionPick, 0.88f);}
        else if(kind=="Equipo"){if(hero.isMage)return;hero.hasEquipment=true;hero.armor=60;BattleSoundManager.Play(BattleSfx.ArmorPick, 0.9f);hero.game.notice="Equipo obtenido: espada, escudo y armadura";}
        else if(kind=="Armadura"){if(hero.isMage||hero.armor>=60)return;hero.armor=60;hero.hasEquipment=true;BattleSoundManager.Play(BattleSfx.ArmorPick, 0.9f);}
        else{if(!hero.isMage||!hero.Enchant(kind))return;BattleSoundManager.Play(BattleSfx.ChantreesBookPick, 0.88f);hero.game.notice="Objeto guardado: "+kind+" · Q/E seleccionar · R activar/guardar";}
        consumed=true;gameObject.SetActive(false);
    }
}

