using UnityEngine;

namespace Kingdoms.Menu
{
    // Rastan-inspired dark sword-and-sorcery arcade UI theme:
    // Chiseled bronze/gold serif titling, forged iron panels with corner rivets, molten ember hover glow!
    public sealed class MainMenuTheme
    {
        public Font TitleFont, HeaderFont, BodyFont;

        public GUIStyle Panel, SubPanel, Card, CardSelected;
        public GUIStyle PrimaryBtn, SecondaryBtn, DangerBtn, SmallBtn, TabBtn, TabBtnActive;
        public GUIStyle TitleMain, TitleBevel, TitleShadow, Subtitle, SectionHeader, Label, LabelSingleLine, Muted, BadgeGold, BadgeCyan, InputField;

        public Texture2D TexPanel, TexSubPanel, TexCard, TexCardSel;
        public Texture2D TexBtnNorm, TexBtnHover, TexBtnPrimary, TexBtnPrimaryHover, TexBtnDanger, TexBtnDangerHover;
        public Texture2D TexAccentGold, TexAccentCrimson, TexVignetteLeft, TexInput;

        public MainMenuTheme()
        {
            // Load chiseled serif title font + crisp proportional UI fonts so button text NEVER clips!
            TitleFont = LoadBestFont(new[] { "Copperplate Gothic Bold", "Felix Titling", "Palatino Linotype", "Georgia" }, 40);
            HeaderFont = LoadBestFont(new[] { "Palatino Linotype", "Georgia", "Segoe UI", "Cambria" }, 16);
            BodyFont = LoadBestFont(new[] { "Segoe UI", "Palatino Linotype", "Georgia", "Arial" }, 14);

            // Forged dark obsidian-iron panels with double burnished-bronze borders & corner rivets!
            TexPanel = MakeForgedPanelTex(64, 64,
                new Color(0.065f, 0.050f, 0.065f, 0.92f),
                new Color(0.84f, 0.62f, 0.24f, 0.96f),
                new Color(0.32f, 0.20f, 0.10f, 0.90f), rivets: true);

            TexSubPanel = MakeForgedPanelTex(40, 40,
                new Color(0.095f, 0.075f, 0.095f, 0.88f),
                new Color(0.56f, 0.42f, 0.22f, 0.82f),
                new Color(0.20f, 0.14f, 0.10f, 0.80f), rivets: false);

            TexCard = MakeForgedPanelTex(40, 40,
                new Color(0.10f, 0.085f, 0.11f, 0.90f),
                new Color(0.46f, 0.36f, 0.24f, 0.84f),
                new Color(0.18f, 0.13f, 0.10f, 0.80f), rivets: false);

            TexCardSel = MakeForgedPanelTex(40, 40,
                new Color(0.30f, 0.14f, 0.06f, 0.95f),
                new Color(1.0f, 0.82f, 0.32f, 1.0f),
                new Color(0.68f, 0.32f, 0.10f, 0.95f), rivets: true);

            TexBtnNorm = MakeForgedPanelTex(40, 40,
                new Color(0.12f, 0.10f, 0.13f, 0.94f),
                new Color(0.72f, 0.54f, 0.24f, 0.90f),
                new Color(0.26f, 0.18f, 0.11f, 0.85f), rivets: true);

            TexBtnHover = MakeForgedPanelTex(40, 40,
                new Color(0.34f, 0.15f, 0.07f, 0.98f),
                new Color(1.0f, 0.84f, 0.36f, 1.0f),
                new Color(0.68f, 0.30f, 0.10f, 0.95f), rivets: true);

            TexBtnPrimary = MakeForgedPanelTex(40, 40,
                new Color(0.58f, 0.19f, 0.06f, 0.97f),
                new Color(1.0f, 0.82f, 0.32f, 1.0f),
                new Color(0.82f, 0.42f, 0.12f, 0.98f), rivets: true);

            TexBtnPrimaryHover = MakeForgedPanelTex(40, 40,
                new Color(0.78f, 0.28f, 0.08f, 1.0f),
                new Color(1.0f, 0.95f, 0.62f, 1.0f),
                new Color(0.96f, 0.56f, 0.16f, 1.0f), rivets: true);

            TexBtnDanger = MakeForgedPanelTex(40, 40,
                new Color(0.36f, 0.08f, 0.10f, 0.94f),
                new Color(0.90f, 0.34f, 0.26f, 0.92f),
                new Color(0.45f, 0.14f, 0.12f, 0.85f), rivets: false);

            TexBtnDangerHover = MakeForgedPanelTex(40, 40,
                new Color(0.54f, 0.12f, 0.14f, 0.98f),
                new Color(1.0f, 0.58f, 0.44f, 1.0f),
                new Color(0.72f, 0.22f, 0.16f, 0.95f), rivets: false);

            TexInput = MakeForgedPanelTex(28, 28,
                new Color(0.04f, 0.035f, 0.055f, 0.97f),
                new Color(0.86f, 0.66f, 0.28f, 0.94f),
                new Color(0.32f, 0.22f, 0.10f, 0.85f), rivets: false);

            TexAccentGold = MakeSolidTex(new Color(0.98f, 0.72f, 0.22f, 0.98f));
            TexAccentCrimson = MakeSolidTex(new Color(0.74f, 0.18f, 0.10f, 0.95f));
            TexVignetteLeft = MakeHorizontalGradientTex(128, new Color(0.03f, 0.015f, 0.025f, 0.90f), new Color(0.03f, 0.015f, 0.025f, 0.0f));

            Panel = new GUIStyle { normal = { background = TexPanel }, border = new RectOffset(8, 8, 8, 8), padding = new RectOffset(14, 14, 12, 12) };
            SubPanel = new GUIStyle { normal = { background = TexSubPanel }, border = new RectOffset(6, 6, 6, 6), padding = new RectOffset(10, 10, 8, 8) };
            Card = new GUIStyle { normal = { background = TexCard }, border = new RectOffset(6, 6, 6, 6), padding = new RectOffset(10, 10, 8, 8) };
            CardSelected = new GUIStyle { normal = { background = TexCardSel }, border = new RectOffset(8, 8, 8, 8), padding = new RectOffset(10, 10, 8, 8) };

            PrimaryBtn = MakeButtonStyle(TexBtnPrimary, TexBtnPrimaryHover, HeaderFont, 15, FontStyle.Bold, new Color(1f, 0.96f, 0.84f));
            SecondaryBtn = MakeButtonStyle(TexBtnNorm, TexBtnHover, HeaderFont, 14, FontStyle.Bold, new Color(0.94f, 0.89f, 0.78f));
            DangerBtn = MakeButtonStyle(TexBtnDanger, TexBtnDangerHover, HeaderFont, 13, FontStyle.Bold, new Color(1f, 0.88f, 0.84f));
            SmallBtn = MakeButtonStyle(TexBtnNorm, TexBtnHover, BodyFont, 12, FontStyle.Bold, new Color(0.95f, 0.90f, 0.80f));
            TabBtn = MakeButtonStyle(TexBtnNorm, TexBtnHover, BodyFont, 13, FontStyle.Bold, new Color(0.84f, 0.80f, 0.74f));
            TabBtnActive = MakeButtonStyle(TexCardSel, TexBtnPrimaryHover, BodyFont, 13, FontStyle.Bold, new Color(1f, 0.92f, 0.60f));

            TitleMain = new GUIStyle(GUI.skin.label) { font = TitleFont, fontSize = 38, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(TitleMain, new Color(1.0f, 0.88f, 0.44f));

            TitleBevel = new GUIStyle(TitleMain);
            BattleUIStyles.SetTextColor(TitleBevel, new Color(0.82f, 0.34f, 0.10f, 0.95f));

            TitleShadow = new GUIStyle(TitleMain);
            BattleUIStyles.SetTextColor(TitleShadow, new Color(0.05f, 0.01f, 0.01f, 0.98f));

            Subtitle = new GUIStyle(GUI.skin.label) { font = HeaderFont, fontSize = 13, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(Subtitle, new Color(0.96f, 0.64f, 0.30f));

            SectionHeader = new GUIStyle(GUI.skin.label) { font = HeaderFont, fontSize = 17, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(SectionHeader, new Color(1.0f, 0.84f, 0.42f));

            Label = new GUIStyle(GUI.skin.label) { font = BodyFont, fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = true, clipping = TextClipping.Overflow };
            BattleUIStyles.SetTextColor(Label, new Color(0.96f, 0.93f, 0.86f));

            LabelSingleLine = new GUIStyle(GUI.skin.label) { font = BodyFont, fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(LabelSingleLine, new Color(0.96f, 0.93f, 0.86f));

            Muted = new GUIStyle(GUI.skin.label) { font = BodyFont, fontSize = 12, wordWrap = true };
            BattleUIStyles.SetTextColor(Muted, new Color(0.78f, 0.76f, 0.78f));

            BadgeGold = new GUIStyle(GUI.skin.label) { font = HeaderFont, fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(BadgeGold, new Color(1.0f, 0.82f, 0.32f));

            BadgeCyan = new GUIStyle(GUI.skin.label) { font = BodyFont, fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(BadgeCyan, new Color(0.42f, 0.92f, 1.0f));

            InputField = new GUIStyle(GUI.skin.textField)
            {
                font = HeaderFont,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 4, 4)
            };
            InputField.normal.background = TexInput;
            InputField.focused.background = TexInput;
            InputField.hover.background = TexInput;
            BattleUIStyles.SetTextColor(InputField, new Color(1f, 0.92f, 0.66f));
            InputField.focused.textColor = Color.white;
        }

        static Font LoadBestFont(string[] candidates, int size)
        {
            try
            {
                var installed = Font.GetOSInstalledFontNames();
                foreach (var c in candidates)
                {
                    foreach (var inst in installed)
                    {
                        if (string.Equals(inst, c, System.StringComparison.OrdinalIgnoreCase))
                            return Font.CreateDynamicFontFromOSFont(inst, size);
                    }
                }
            }
            catch { }
            return null;
        }

        static GUIStyle MakeButtonStyle(Texture2D norm, Texture2D hover, Font f, int fontSize, FontStyle style, Color textCol)
        {
            var s = new GUIStyle(GUI.skin.button)
            {
                font = f,
                fontSize = fontSize,
                fontStyle = style,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(6, 6, 4, 4),
                border = new RectOffset(8, 8, 8, 8)
            };
            s.normal.background = norm;
            s.hover.background = hover;
            s.active.background = hover;
            s.focused.background = norm;
            BattleUIStyles.SetTextColor(s, textCol);
            return s;
        }

        static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        // Rastan-style forged iron plate with double beveled bronze trim and corner studs!
        static Texture2D MakeForgedPanelTex(int w, int h, Color fill, Color outerBorder, Color innerBorder, bool rivets)
        {
            var t = new Texture2D(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    int d = Mathf.Min(dx, dy);

                    Color c;
                    if (d <= 1) c = outerBorder;
                    else if (d == 2) c = innerBorder;
                    else if (rivets && dx >= 4 && dx <= 6 && dy >= 4 && dy <= 6) c = outerBorder;
                    else
                    {
                        float grad = 1f - (float)y / h * 0.24f;
                        c = new Color(fill.r * grad, fill.g * grad, fill.b * grad, fill.a);
                    }
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        static Texture2D MakeHorizontalGradientTex(int w, Color left, Color right)
        {
            var t = new Texture2D(w, 2);
            for (int x = 0; x < w; x++)
            {
                float f = (float)x / (w - 1);
                Color c = Color.Lerp(left, right, f * f);
                t.SetPixel(x, 0, c);
                t.SetPixel(x, 1, c);
            }
            t.Apply();
            return t;
        }
    }
}
