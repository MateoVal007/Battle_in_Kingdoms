using System;
using UnityEngine;

namespace Kingdoms.Menu
{
    /// <summary>
    /// Forged Dark-Fantasy Audio Settings Panel shared by BOTH MainMenuUI and BattlePauseMenu.
    /// Features custom obsidian-and-gold interactive sliders for Master, Music (BGM), and SFX,
    /// live percentages, mute toggles, quick presets, and a live SFX test button.
    /// </summary>
    public static class BattleAudioSettingsPanel
    {
        static Texture2D texTrack, texBorder, texFillGold, texFillCyan, texFillAmber, texThumb, texThumbRim, texMutedFill;
        static GUIStyle rowTitleStyle, pctStyle, hintStyle, chipStyle;
        static int draggingId = -1;

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        static void EnsureAssets()
        {
            if (texTrack) return;
            texTrack     = MakeTex(new Color(0.04f, 0.04f, 0.07f, 0.96f));
            texBorder    = MakeTex(new Color(0.76f, 0.58f, 0.24f, 0.92f));
            texFillGold  = MakeTex(new Color(0.95f, 0.74f, 0.24f, 1.00f));
            texFillCyan  = MakeTex(new Color(0.24f, 0.84f, 0.96f, 1.00f));
            texFillAmber = MakeTex(new Color(0.96f, 0.46f, 0.18f, 1.00f));
            texMutedFill = MakeTex(new Color(0.32f, 0.30f, 0.36f, 0.85f));
            texThumb     = MakeTex(new Color(0.99f, 0.93f, 0.74f, 1.00f));
            texThumbRim  = MakeTex(new Color(0.28f, 0.18f, 0.06f, 1.00f));

            rowTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(rowTitleStyle, new Color(0.98f, 0.90f, 0.68f));

            pctStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            BattleUIStyles.SetTextColor(pctStyle, new Color(1.0f, 0.96f, 0.86f));

            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Normal };
            BattleUIStyles.SetTextColor(hintStyle, new Color(0.72f, 0.75f, 0.82f));

            chipStyle = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(chipStyle, new Color(0.98f, 0.91f, 0.70f));
        }

        static float DrawForgedSlider(int sliderId, Rect trackRect, float value, Texture2D fillTex)
        {
            value = Mathf.Clamp01(value);

            // Handle mouse drag / click directly in virtual GUI coordinates
            Event e = Event.current;
            Rect hitRect = new Rect(trackRect.x - 10f, trackRect.y - 8f, trackRect.width + 20f, trackRect.height + 16f);
            if (e != null)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && hitRect.Contains(e.mousePosition))
                {
                    draggingId = sliderId;
                    value = Mathf.Clamp01((e.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && draggingId == sliderId)
                {
                    value = Mathf.Clamp01((e.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                    e.Use();
                }
                else if (e.type == EventType.MouseUp && draggingId == sliderId)
                {
                    draggingId = -1;
                    e.Use();
                }
            }

            // Recessed obsidian track with gold bevel border
            GUI.DrawTexture(new Rect(trackRect.x - 2f, trackRect.y - 2f, trackRect.width + 4f, trackRect.height + 4f), texBorder);
            GUI.DrawTexture(trackRect, texTrack);

            // Segmented notch ticks for tactile dark-fantasy gauge look
            float fillW = trackRect.width * value;
            if (fillW > 0.5f)
                GUI.DrawTexture(new Rect(trackRect.x, trackRect.y, fillW, trackRect.height), value <= 0.001f ? texMutedFill : fillTex);

            for (int t = 1; t < 10; t++)
            {
                float tx = trackRect.x + trackRect.width * (t / 10f);
                GUI.DrawTexture(new Rect(tx, trackRect.y, 1f, trackRect.height), texTrack);
            }

            // Forged metallic slider thumb
            float thumbW = 14f;
            float thumbH = trackRect.height + 10f;
            float thumbX = trackRect.x + fillW - thumbW * 0.5f;
            float thumbY = trackRect.y - 5f;
            GUI.DrawTexture(new Rect(thumbX - 2f, thumbY - 2f, thumbW + 4f, thumbH + 4f), texThumbRim);
            GUI.DrawTexture(new Rect(thumbX, thumbY, thumbW, thumbH), texThumb);

            return value;
        }

        static void DrawVolumeRow(int id, float x, ref float y, float w, string label, string sub, Texture2D fillTex, float current, Action<float> setter, ref float lastNonZero)
        {
            Rect card = new Rect(x, y, w, 86f);
            GUI.Box(card, "", VillageFantasyHUD.SubPlateStyle);

            GUI.Label(new Rect(card.x + 14f, card.y + 8f, w - 165f, 22f), label, rowTitleStyle);
            GUI.Label(new Rect(card.x + 14f, card.y + 27f, w - 165f, 16f), sub, hintStyle);

            int pct = Mathf.RoundToInt(current * 100f);
            GUI.Label(new Rect(card.xMax - 148f, card.y + 8f, 64f, 24f), $"{pct}%", pctStyle);

            bool muted = current <= 0.001f;
            if (GUI.Button(new Rect(card.xMax - 76f, card.y + 8f, 64f, 24f), muted ? "ACT." : "MUTE", chipStyle))
            {
                if (muted) setter(lastNonZero > 0.05f ? lastNonZero : 0.80f);
                else { lastNonZero = current; setter(0f); }
            }

            float next = DrawForgedSlider(id, new Rect(card.x + 16f, card.y + 54f, w - 32f, 16f), current, fillTex);
            if (!Mathf.Approximately(next, current))
            {
                if (next > 0.05f) lastNonZero = next;
                setter(next);
            }

            y += 96f;
        }

        static float lastMaster = 1.0f;
        static float lastMusic  = 0.78f;
        static float lastSfx    = 0.90f;

        public static void Draw(Rect p, MainMenuTheme theme, Action onBack)
        {
            EnsureAssets();

            float x = p.x + 22f;
            float w = p.width - 44f;
            float y = p.y + 20f;

            var header = new GUIStyle(theme.SectionHeader) { fontSize = 20 };
            GUI.Label(new Rect(x, y, w, 28f), "CONFIGURACIÓN DE AUDIO", header);
            y += 30f;
            GUI.DrawTexture(new Rect(x, y, w, 2f), theme.TexAccentGold);
            y += 10f;
            GUI.Label(new Rect(x, y, w, 20f), "Ajusta el volumen en tiempo real. Se guarda automáticamente entre sesiones.", theme.Muted);
            y += 28f;

            DrawVolumeRow(101, x, ref y, w,
                "VOLUMEN GENERAL", "Control maestro de música y efectos",
                texFillGold, BattleSoundManager.MasterVolume, v => BattleSoundManager.MasterVolume = v, ref lastMaster);

            DrawVolumeRow(102, x, ref y, w,
                "MÚSICA DE NIVELES (BGM)", "Banda sonora del menú y los 3 reinos",
                texFillCyan, BattleSoundManager.MusicVolume, v => BattleSoundManager.MusicVolume = v, ref lastMusic);

            DrawVolumeRow(103, x, ref y, w,
                "EFECTOS DE SONIDO (SFX)", "Espadas, magia, escudos, explosiones y dragón",
                texFillAmber, BattleSoundManager.SfxVolume, v => BattleSoundManager.SfxVolume = v, ref lastSfx);

            // Quick presets & live SFX test row
            float btnW = (w - 24f) / 4f;
            if (GUI.Button(new Rect(x, y, btnW, 32f), "Probar SFX", theme.SmallBtn))
                BattleSoundManager.Play(BattleSfx.SwordHit, 0.95f, 0.02f, 0f);
            if (GUI.Button(new Rect(x + (btnW + 8f) * 1f, y, btnW, 32f), "Silencio", theme.SmallBtn))
                BattleSoundManager.MasterVolume = 0f;
            if (GUI.Button(new Rect(x + (btnW + 8f) * 2f, y, btnW, 32f), "Balanceado", theme.SmallBtn))
            {
                BattleSoundManager.MasterVolume = 1.0f;
                BattleSoundManager.MusicVolume  = 0.70f;
                BattleSoundManager.SfxVolume    = 0.90f;
            }
            if (GUI.Button(new Rect(x + (btnW + 8f) * 3f, y, btnW, 32f), "Máximo", theme.SmallBtn))
            {
                BattleSoundManager.MasterVolume = 1.0f;
                BattleSoundManager.MusicVolume  = 1.0f;
                BattleSoundManager.SfxVolume    = 1.0f;
            }

            if (GUI.Button(new Rect(x, p.yMax - 48f, 150f, 36f), "Volver", theme.SecondaryBtn))
                onBack?.Invoke();
        }
    }
}
