using System;
using UnityEngine;

namespace Kingdoms.Menu
{
    /// <summary>
    /// Shared dark-fantasy Controls-by-Level panel rendered inside both MainMenuUI and BattlePauseMenu.
    /// </summary>
    public static class BattleControlsPanel
    {
        public static void Draw(Rect p, MainMenuTheme theme, ref int levelTab, Action onBack)
        {
            float x = p.x + 22f;
            float w = p.width - 44f;
            float y = p.y + 18f;

            GUI.Label(new Rect(x, y, w, 28f), "CONTROLES POR NIVEL", theme.SectionHeader);
            y += 34f;
            GUI.DrawTexture(new Rect(x, y, w, 2f), theme.TexAccentGold);
            y += 12f;

            // 3 Level Tabs
            float tabW = (w - 16f) / 3f;
            string[] tabNames = { "NIVEL 1 · PUEBLO", "NIVEL 2 · ARENA", "NIVEL 3 · FORTALEZA" };
            for (int i = 0; i < 3; i++)
            {
                var st = levelTab == i ? theme.PrimaryBtn : theme.SecondaryBtn;
                if (GUI.Button(new Rect(x + i * (tabW + 8f), y, tabW, 34f), tabNames[i], st))
                    levelTab = i;
            }
            y += 44f;

            float cardH = (p.yMax - 64f - y - 10f) * 0.5f;

            static string K(string key) => $"<color=#FFE066><b>[{key}]</b></color>";

            if (levelTab == 0)
            {
                DrawCard(new Rect(x, y, w, cardH), theme, "GUERRERO (Nivel 1)", theme.BadgeGold,
                    $"• {K("A / D")}: Moverse   ·   {K("Espacio")} / {K("W")}: Saltar   ·   {K("S")}: Agacharse\n" +
                    $"• {K("F")} / {K("Clic Izq")}: Atacar (puños o espada) y abrir cofres\n" +
                    $"• {K("L")}: Cubrirse con escudo   ·   {K("L + W")}: Escudo arriba   ·   {K("L + F")}: Golpe cubierto\n" +
                    $"• {K("G")}: Elevación cooperativa con el Mago   ·   {K("T")}: Revivir con vida extra");
                y += cardH + 10f;
                DrawCard(new Rect(x, y, w, cardH), theme, "MAGO (Nivel 1)", theme.BadgeCyan,
                    $"• {K("A / D")} (o {K("Flechas")}): Moverse   ·   {K("Espacio")} / {K("↑")}: Saltar   ·   {K("S")} / {K("↓")}: Agacharse\n" +
                    $"• {K("F")} / {K("K")} / {K("Clic Izq")}: Disparo arcano básico\n" +
                    $"• {K("Q / E")}: Cambiar grimorio (Fuego, Hielo, Protección)   ·   {K("R")}: Usar magia\n" +
                    $"• {K("G")}: Burbuja cooperativa   ·   {K("T")} / {K("Y")}: Revivir   ·   {K("Tab")}: Cambiar (local)");
            }
            else if (levelTab == 1)
            {
                DrawCard(new Rect(x, y, w, cardH), theme, "GUERRERO (Nivel 2 · Supervivencia 3D)", theme.BadgeGold,
                    $"• {K("W / A / S / D")}: Moverse en 3D   ·   {K("Espacio")}: Saltar\n" +
                    $"• {K("F")} / {K("Clic Izq")}: Atacar hacia donde apuntas con el ratón\n" +
                    $"• {K("G")} / {K("L")}: Bloquear con escudo (reduce daño de frente)\n" +
                    $"• {K("T")}: Revivir en el sitio (cuesta 1 vida)   ·   {K("Tab")}: Cambiar héroe (local)");
                y += cardH + 10f;
                DrawCard(new Rect(x, y, w, cardH), theme, "MAGO (Nivel 2 · Supervivencia 3D)", theme.BadgeCyan,
                    $"• {K("W / A / S / D")}: Moverse en 3D   ·   {K("Espacio")}: Saltar\n" +
                    $"• {K("F")} / {K("Clic Izq")}: Disparo arcano hacia el puntero\n" +
                    $"• {K("Q / E")}: Cambiar libro (Fuego, Hielo, Protección)   ·   {K("R")}: Lanzar hechizo\n" +
                    $"• {K("T")}: Revivir (1 vida)   ·   Recoge libros y pociones entre hordas");
            }
            else
            {
                DrawCard(new Rect(x, y, w, cardH), theme, "ANIMAL ÁGIL (Nivel 3 · Fortaleza Sci-Fi)", theme.BadgeGold,
                    $"• A pie: {K("A / D")} mover · {K("S")} agachar · {K("W / S")} escaleras · {K("Espacio x2")}: Doble Salto\n" +
                    $"• Vuelo 360°: {K("W / A / S / D")} mover · Ratón o {K("J / L")} apuntar en 360°\n" +
                    $"• {K("Clic Izq")} / {K("F")}: Disparo rápido   ·   {K("R")} / mantener {K("G")}: Flecha Perforante\n" +
                    $"• {K("C")}: Habilidad combinada cooperativa   ·   {K("T")}: Revivir (1 vida del equipo)");
                y += cardH + 10f;
                DrawCard(new Rect(x, y, w, cardH), theme, "VALKIRIA (Nivel 3 · Fortaleza Sci-Fi)", theme.BadgeCyan,
                    $"• A pie: {K("A / D")} mover · {K("S")} agachar · Mantener {K("Espacio")} en aire: Planeo alado\n" +
                    $"• Vuelo 360°: {K("W / A / S / D")} mover · Ratón o {K("J / L")} apuntar en 360°\n" +
                    $"• {K("Clic Izq")} / {K("F")}: Ráfaga de 3 flechas   ·   Armadura absorbe impactos\n" +
                    $"• {K("C")}: Habilidad combinada cooperativa   ·   {K("T")}: Revivir · {K("Esc")}: Pausa");
            }

            if (GUI.Button(new Rect(x, p.yMax - 48f, 180f, 36f), "VOLVER", theme.SecondaryBtn))
                onBack?.Invoke();
        }

        static void DrawCard(Rect r, MainMenuTheme theme, string title, GUIStyle titleStyle, string body)
        {
            GUI.Box(r, "", theme.SubPanel);
            GUI.Label(new Rect(r.x + 14f, r.y + 8f, r.width - 28f, 22f), title, titleStyle);
            var bodyStyle = BattleUIStyles.NoHover(new GUIStyle(theme.Label) { fontSize = 13, wordWrap = true, richText = true });
            GUI.Label(new Rect(r.x + 14f, r.y + 34f, r.width - 28f, r.height - 40f), body, bodyStyle);
        }
    }
}
