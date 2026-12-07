using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kingdoms.Survival
{
    /// <summary>
    /// Level 2 (Survival Arena) intro dialogue between Guerrero & Mago in MegaMan X4 / Dark-Fantasy style.
    /// Appears at the TOP once per run before hero HP bars appear; pauses arena countdown until closed.
    /// </summary>
    public sealed class SurvivalIntroDialogue : MonoBehaviour
    {
        struct Line
        {
            public string speaker;
            public bool isMage;
            public string text;
        }

        static readonly Line[] Script =
        {
            new Line { speaker = "GUERRERO", isMage = false, text = "¡La plaza interior de la fortaleza está rodeada! Las hordas del enemigo vienen por todas las entradas." },
            new Line { speaker = "MAGO",     isMage = true,  text = "Hay grimorios y pociones repartidos en las galerías superiores. Aprovechemos cada descanso para equiparnos." },
            new Line { speaker = "GUERRERO", isMage = false, text = "Son 5 oleadas... y siento pisadas colosales tras las murallas. ¡Mantente cubierto y no dejemos caer la plaza!" },
            new Line { speaker = "MAGO",     isMage = true,  text = "¡Mi magia está lista! Juntos resistiremos hasta derrotar a sus gigantes." }
        };

        static SurvivalIntroDialogue instance;
        static bool shownForCurrentRun;

        public static bool IsActive => instance && instance.active;

        bool active;
        int lineIndex;
        float lineElapsed;
        Texture2D texWarrior, texMage;
        Texture2D texBg, texBorder, texGold;
        GUIStyle speakerStyle, textStyle, hintStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            shownForCurrentRun = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RegisterSceneReset()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name.Contains("MenuPrincipal"))
                shownForCurrentRun = false;
        }

        public static void TryStart()
        {
            if (shownForCurrentRun) return;
            shownForCurrentRun = true;
            if (instance) Destroy(instance.gameObject);
            var go = new GameObject("SurvivalIntroDialogue");
            instance = go.AddComponent<SurvivalIntroDialogue>();
            instance.Begin();
        }

        void Begin()
        {
            active = true;
            lineIndex = 0;
            lineElapsed = 0f;
            texWarrior = Resources.Load<Texture2D>("Portraits/Portrait_Guerrero_TalkSheet");
            texMage = Resources.Load<Texture2D>("Portraits/Portrait_Mago_TalkSheet");
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            if (!active || BattlePauseMenu.IsPaused) return;
            lineElapsed += Time.unscaledDeltaTime;

            var kb = Keyboard.current;
            var ms = Mouse.current;
            bool skipPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool advancePressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame))
                               || (ms != null && ms.leftButton.wasPressedThisFrame);

            if (skipPressed)
            {
                active = false;
                return;
            }

            if (advancePressed)
            {
                var line = Script[lineIndex];
                int visible = Mathf.FloorToInt(lineElapsed * 44f);
                if (visible < line.text.Length)
                {
                    lineElapsed = line.text.Length / 44f + 0.1f;
                }
                else
                {
                    lineIndex++;
                    lineElapsed = 0f;
                    if (lineIndex >= Script.Length)
                        active = false;
                }
            }
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        void EnsureStyles()
        {
            if (texBg) return;
            texBg = MakeTex(new Color(0.05f, 0.04f, 0.08f, 0.94f));
            texBorder = MakeTex(new Color(0.86f, 0.66f, 0.24f, 0.98f));
            texGold = MakeTex(new Color(0.22f, 0.14f, 0.08f, 0.96f));

            speakerStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(speakerStyle, new Color(1.0f, 0.86f, 0.42f));

            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true };
            BattleUIStyles.SetTextColor(textStyle, new Color(0.96f, 0.95f, 0.91f));

            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            BattleUIStyles.SetTextColor(hintStyle, new Color(0.76f, 0.74f, 0.66f));
        }

        void OnGUI()
        {
            if (!active || BattlePauseMenu.IsPaused) return;
            EnsureStyles();

            var prev = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));
            try
            {
                var line = Script[Mathf.Clamp(lineIndex, 0, Script.Length - 1)];
                Rect box = new Rect(110f, 24f, 1060f, 166f);
                GUI.DrawTexture(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), texBorder);
                GUI.DrawTexture(box, texBg);

                Rect portRect = new Rect(box.x + 14f, box.y + 14f, 138f, 138f);
                GUI.DrawTexture(new Rect(portRect.x - 2f, portRect.y - 2f, portRect.width + 4f, portRect.height + 4f), texBorder);
                GUI.DrawTexture(portRect, texGold);

                int visibleChars = Mathf.Min(line.text.Length, Mathf.FloorToInt(lineElapsed * 44f));
                bool speaking = visibleChars < line.text.Length;
                Texture2D sheet = line.isMage ? texMage : texWarrior;
                if (sheet)
                {
                    int frame = speaking ? (Mathf.FloorToInt(lineElapsed * 11f) % 4) : 0;
                    GUI.DrawTextureWithTexCoords(portRect, sheet, new Rect(frame * 0.25f, 0f, 0.25f, 1f), true);
                }

                GUI.Label(new Rect(box.x + 168f, box.y + 14f, 400f, 24f), line.speaker, speakerStyle);
                GUI.Label(new Rect(box.x + 640f, box.y + 16f, 400f, 20f), "Espacio / Clic: continuar   ·   Esc: saltar", hintStyle);
                GUI.Label(new Rect(box.x + 168f, box.y + 46f, box.width - 188f, 106f), line.text.Substring(0, visibleChars), textStyle);
            }
            finally
            {
                GUI.matrix = prev;
            }
        }
    }
}
