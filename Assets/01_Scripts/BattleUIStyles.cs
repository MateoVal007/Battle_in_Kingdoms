using UnityEngine;

/// <summary>
/// Shared IMGUI text-color lock utility so static labels & text NEVER change color when hovering the mouse!
/// </summary>
public static class BattleUIStyles
{
    public static GUIStyle NoHover(GUIStyle s)
    {
        if (s == null) return null;
        Color c = s.normal.textColor;
        s.hover.textColor = c;
        s.active.textColor = c;
        s.focused.textColor = c;
        s.onNormal.textColor = c;
        s.onHover.textColor = c;
        s.onActive.textColor = c;
        s.onFocused.textColor = c;
        return s;
    }

    public static GUIStyle SetTextColor(GUIStyle s, Color c)
    {
        if (s == null) return null;
        s.normal.textColor = c;
        return NoHover(s);
    }

    public static void LockSkinLabels()
    {
        if (GUI.skin != null && GUI.skin.label != null)
            NoHover(GUI.skin.label);
    }
}
