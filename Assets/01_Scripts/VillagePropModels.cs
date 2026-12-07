using UnityEngine;

public static class VillagePropModels
{
    public static Transform Attach(GameObject owner, string kind)
    {
        string key = kind == "Cofre" ? "Cofre" : kind == "CofreAbierto" ? "CofreAbierto" : kind == "Fuego" ? "LibroFuego" : kind == "Hielo" ? "LibroHielo" : kind == "Protección" ? "LibroProteccion" : kind == "Vida extra" ? "VidaExtra" : kind == "Vida extra mago" ? "VidaMago" : null;
        if (kind == "Salud") key = "PocionSalud";
        if (kind == "Armadura" || kind == "Equipo") key = "ItemArmor";
        if (key == null) return null;
        string name = "Modelo · " + key;
        var existing = owner.transform.Find(name);
        if (existing) return existing;
        var prefab = Resources.Load<GameObject>("VillageProps/" + key);
        if (!prefab) return null;
        foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == owner.transform || !renderer.transform.name.StartsWith("Modelo · "))
            {
                // Only hide placeholder primitives on the owner, NEVER hide another attached 3D model child!
                bool insideOtherModel = false;
                for (var t = renderer.transform.parent; t && t != owner.transform; t = t.parent)
                    if (t.name.StartsWith("Modelo · ")) { insideOtherModel = true; break; }
                if (!insideOtherModel) renderer.enabled = false;
            }
        }
        var holder = new GameObject(name);
        holder.transform.SetParent(owner.transform,false);
        var parentScale = owner.transform.lossyScale;
        holder.transform.localScale = new Vector3(1/parentScale.x,1/parentScale.y,1/parentScale.z);
        var model = Object.Instantiate(prefab,holder.transform,false);
        model.transform.localRotation = key == "ItemArmor" || key == "CofreAbierto"
            ? Quaternion.Euler(0f, 180f, 0f)
            : key == "PocionSalud"
                ? Quaternion.identity
                : Quaternion.Euler(key.StartsWith("Libro")?0:-90,180,0);
        var bounds = Bounds(model);
        bool chest = kind == "Cofre" || kind == "CofreAbierto";
        var collider = owner.GetComponent<Collider>();
        Vector3 itemBox = key == "ItemArmor" ? new Vector3(1.05f, 1.05f, 1.05f) : new Vector3(.8f, .7f, .7f);
        var target = chest && collider ? collider.bounds : new Bounds(owner.transform.position, itemBox);
        var size = target.size;
        float factor = Mathf.Min(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z)*.98f;
        model.transform.localScale *= factor;
        bounds = Bounds(model);
        holder.transform.position += chest
            ? new Vector3(target.center.x-bounds.center.x,target.min.y-bounds.min.y,target.center.z-bounds.center.z)
            : target.center-bounds.center;
        if (key == "ItemArmor")
        {
            // Keep the shield emblem facing the camera (-Z) with a gentle vertical bob and ZERO spin.
            var ownerAmbient = owner.GetComponent<VillageAmbient>();
            if (ownerAmbient) ownerAmbient.rotation = Vector3.zero;
            else
            {
                var bobber = holder.AddComponent<VillageAmbient>();
                bobber.rotation = Vector3.zero;
                bobber.bob = 0.085f;
            }
        }
        return holder.transform;
    }

    static Bounds Bounds(GameObject item)
    {
        var renderers = item.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        for(int i=1;i<renderers.Length;i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}

