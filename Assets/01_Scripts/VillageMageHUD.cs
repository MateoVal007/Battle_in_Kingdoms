using UnityEngine;

// Forged Warcraft / God-of-War Arcane Enchantment Orbs for the Mage (Level 1).
// Minimal & purely visual: live GPU elemental shaders inside circular bronze bezels with bold radial depletion rings —
// ZERO unnecessary text clutter ("9 cargas", "Vacío", big letters, etc.)!
public static class VillageMageHUD
{
    static readonly Material[] orbMats = new Material[3];
    static readonly Texture2D[] fallbackOrbs = new Texture2D[3];
    static GUIStyle hintStyle;
    static bool initialized;

    static void EnsureInit()
    {
        if (initialized) return;
        initialized = true;

        string[] resNames = { "VFX/HudOrb_Fire", "VFX/HudOrb_Ice", "VFX/HudOrb_Protection" };
        var fallbackShader = Shader.Find("BattleInKingdoms/HUD Enchant Orb");

        for (int i = 0; i < 3; i++)
        {
            var src = Resources.Load<Material>(resNames[i]);
            if (src)
            {
                orbMats[i] = new Material(src) { hideFlags = HideFlags.HideAndDontSave };
            }
            else if (fallbackShader)
            {
                orbMats[i] = new Material(fallbackShader) { hideFlags = HideFlags.HideAndDontSave };
                orbMats[i].SetFloat("_Element", i);
            }
            fallbackOrbs[i] = MakeFallbackOrbTex(i);
        }

        hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false, richText = true };
        BattleUIStyles.SetTextColor(hintStyle, new Color(0.84f, 0.76f, 0.58f));
    }

    public static void Draw(VillageHero mage)
    {
        if (!mage) return;
        DrawOrbs(mage.selectedItem, mage.fireCharge, mage.iceCharge, mage.protectionCharge, mage.itemActive);
    }

    public static void DrawOrbs(int selectedItem, float fireCharge, float iceCharge, float protectionCharge, bool protectionActive)
    {
        EnsureInit();

        // Compact sleek forged bronze tray housing ONLY the 3 big live-shader elemental orbs + minimal key hint!
        Rect panel = new Rect(922f, 134f, 344f, 108f);
        GUI.Box(panel, "", VillageFantasyHUD.PlateStyle);

        for (int i = 0; i < 3; i++)
        {
            float colX = panel.x + 14f + i * 108f;
            bool selected = selectedItem == i;
            float charge = i == 0 ? fireCharge : i == 1 ? iceCharge : protectionCharge;
            float maxCharge = VillageHero.ItemMaximum(i);
            float frac = Mathf.Clamp01(charge / Mathf.Max(1f, maxCharge));
            bool activePulse = i == 2 && protectionActive && charge > 0f;

            float orbSize = selected ? 78f : 70f;
            float orbX = colX + (100f - orbSize) * 0.5f;
            float orbY = panel.y + 6f + (78f - orbSize) * 0.5f;
            Rect orbRect = new Rect(orbX, orbY, orbSize, orbSize);

            if (Event.current.type == EventType.Repaint)
            {
                var mat = orbMats[i];
                if (mat)
                {
                    mat.SetFloat("_Element", i);
                    mat.SetFloat("_Charge", frac);
                    mat.SetFloat("_Selected", selected ? 1f : 0f);
                    mat.SetFloat("_Active", activePulse ? 1f : 0f);
                    Graphics.DrawTexture(orbRect, Texture2D.whiteTexture, mat);
                }
                else
                {
                    GUI.color = frac > 0f ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.8f);
                    GUI.DrawTexture(orbRect, fallbackOrbs[i]);
                    GUI.color = Color.white;
                }
            }
        }

        GUI.Label(new Rect(panel.x + 10f, panel.y + 86f, panel.width - 20f, 17f), "<color=#FFE066><b>[Q/E]</b></color> elegir  ·  <color=#FFE066><b>[R]</b></color> usar", hintStyle);
    }

    static Texture2D MakeFallbackOrbTex(int elem)
    {
        const int sz = 64;
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        Color inner = elem == 0 ? new Color(1f, 0.45f, 0.10f) : elem == 1 ? new Color(0.25f, 0.84f, 1f) : new Color(0.55f, 0.62f, 1f);
        Color rim = new Color(0.84f, 0.64f, 0.24f);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float r = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)) / 31.5f;
                if (r > 1f) t.SetPixel(x, y, Color.clear);
                else if (r > 0.80f) t.SetPixel(x, y, rim);
                else t.SetPixel(x, y, Color.Lerp(Color.white, inner, r / 0.80f));
            }
        t.Apply();
        return t;
    }
}
