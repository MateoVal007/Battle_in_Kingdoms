using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kingdoms.ShootEmUp
{
    /// <summary>
    /// Level 3 (Sci-Fi Sky Fortress) dialogues between Animal Ágil & Valkiria with animated pixel-art portraits.
    /// - Intro dialogue at the start of Level 3 (pauses local combat & hides HUD bars until finished/skipped).
    /// - Victory epilogue dialogue when the Final Dragon Boss is defeated!
    /// </summary>
    public sealed class ShootEmUpIntroDialogue : MonoBehaviour
    {
        struct Line
        {
            public string speaker;
            public bool isValkyrie;
            public string text;
        }

        static readonly Line[] IntroScript =
        {
            new Line { speaker = "ANIMAL ÁGIL", isValkyrie = false, text = "¡Llegamos a la Fortaleza Aérea! El Guerrero y el Mago aseguraron la plaza; ahora nos toca destruir el núcleo desde el cielo." },
            new Line { speaker = "VALKIRIA",    isValkyrie = true,  text = "Detecto torretas de plasma, drones y una firma térmica gigantesca al final de la fortaleza. Mantén tu arco cargado." },
            new Line { speaker = "ANIMAL ÁGIL", isValkyrie = false, text = "Recoge los Escudos de Energía azules para absorber impactos sin perder salud, y guarda la Combinada [C] para las oleadas duras." },
            new Line { speaker = "VALKIRIA",    isValkyrie = true,  text = "Mis alas están listas para el vuelo 360°. ¡Avancemos juntos y derribemos esta fortaleza!" }
        };

        static readonly Line[] VictoryScript =
        {
            new Line { speaker = "VALKIRIA",    isValkyrie = true,  text = "¡El Dragón Infernal ha caído y el reactor colapsó! Los cielos sobre los reinos vuelven a ser libres." },
            new Line { speaker = "ANIMAL ÁGIL", isValkyrie = false, text = "¡Lo logramos! Gran equipo, Valkiria. ¡Los reinos están a salvo gracias a los cuatro!" }
        };

        static ShootEmUpIntroDialogue instance;
        static bool introShownForRun;

        public static bool IsActive => instance && instance.active;
        public static bool IsBlockingSimulation => instance && instance.active && instance.blocksSimulation;

        bool active;
        bool blocksSimulation;
        bool isVictorySequence;
        Line[] currentScript;
        int lineIndex;
        float lineElapsed;
        System.Action onCompleted;

        Texture2D texAnimal, texValkyrie;
        Texture2D texBg, texBorder, texFrame;
        GUIStyle speakerStyle, textStyle, hintStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            introShownForRun = false;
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
                introShownForRun = false;
        }

        public static void TryStartIntro()
        {
            if (introShownForRun) return;
            introShownForRun = true;
            StartSequence(IntroScript, blockSim: true, victory: false, onDone: null);
        }

        public static void StartVictory(System.Action onDone)
        {
            StartSequence(VictoryScript, blockSim: true, victory: true, onDone: onDone);
        }

        static void StartSequence(Line[] script, bool blockSim, bool victory, System.Action onDone)
        {
            if (instance) Destroy(instance.gameObject);
            var go = new GameObject("ShootEmUpIntroDialogue");
            instance = go.AddComponent<ShootEmUpIntroDialogue>();
            instance.Begin(script, blockSim, victory, onDone);
        }

        void Begin(Line[] script, bool blockSim, bool victory, System.Action onDone)
        {
            currentScript = script;
            blocksSimulation = blockSim;
            isVictorySequence = victory;
            onCompleted = onDone;
            active = true;
            lineIndex = 0;
            lineElapsed = 0f;
            texAnimal = Resources.Load<Texture2D>("Portraits/Portrait_Animal_TalkSheet");
            texValkyrie = Resources.Load<Texture2D>("Portraits/Portrait_Valkiria_TalkSheet");
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Finish()
        {
            active = false;
            var cb = onCompleted;
            onCompleted = null;
            cb?.Invoke();
        }

        void Update()
        {
            if (!active || BattlePauseMenu.IsPaused || currentScript == null || currentScript.Length == 0) return;
            lineElapsed += Time.unscaledDeltaTime;

            // Prevent held/spammed combat keys right when a boss dies from skipping the conversation instantly!
            float minLock = isVictorySequence ? 0.75f : 0.28f;
            if (lineElapsed < minLock) return;

            var kb = Keyboard.current;
            var ms = Mouse.current;
            bool skipPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool advancePressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || (!isVictorySequence && kb.fKey.wasPressedThisFrame)))
                               || (ms != null && ms.leftButton.wasPressedThisFrame);

            if (skipPressed)
            {
                Finish();
                return;
            }

            if (advancePressed)
            {
                var line = currentScript[lineIndex];
                int visible = Mathf.FloorToInt(lineElapsed * 44f);
                if (visible < line.text.Length)
                {
                    lineElapsed = line.text.Length / 44f + 0.1f;
                }
                else
                {
                    lineIndex++;
                    lineElapsed = 0f;
                    if (lineIndex >= currentScript.Length)
                        Finish();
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
            texBg     = MakeTex(new Color(0.05f, 0.06f, 0.11f, 0.95f));
            texBorder = MakeTex(new Color(0.32f, 0.86f, 0.98f, 0.98f));
            texFrame  = MakeTex(new Color(0.10f, 0.14f, 0.22f, 0.96f));

            speakerStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(speakerStyle, new Color(0.56f, 0.94f, 1.0f));

            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true };
            BattleUIStyles.SetTextColor(textStyle, new Color(0.96f, 0.97f, 0.99f));

            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            BattleUIStyles.SetTextColor(hintStyle, new Color(0.74f, 0.80f, 0.88f));
        }

        void OnGUI()
        {
            if (!active || BattlePauseMenu.IsPaused || currentScript == null || currentScript.Length == 0) return;
            EnsureStyles();

            var prev = GUI.matrix;
            int prevDepth = GUI.depth;
            GUI.depth = -120;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));
            try
            {
                var line = currentScript[Mathf.Clamp(lineIndex, 0, currentScript.Length - 1)];
                Rect box = new Rect(110f, 24f, 1060f, 166f);
                GUI.DrawTexture(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), texBorder);
                GUI.DrawTexture(box, texBg);

                Rect portRect = new Rect(box.x + 14f, box.y + 14f, 138f, 138f);
                GUI.DrawTexture(new Rect(portRect.x - 2f, portRect.y - 2f, portRect.width + 4f, portRect.height + 4f), texBorder);
                GUI.DrawTexture(portRect, texFrame);

                int visible = Mathf.Min(line.text.Length, Mathf.FloorToInt(lineElapsed * 44f));
                bool talking = visible < line.text.Length;
                Texture2D sheet = line.isValkyrie ? texValkyrie : texAnimal;
                if (sheet)
                {
                    sheet.filterMode = FilterMode.Point;
                    int frames = Mathf.Max(1, Mathf.RoundToInt((float)sheet.width / Mathf.Max(1, sheet.height)));
                    int frame = talking ? (Mathf.FloorToInt(lineElapsed * 10f) % frames) : 0;
                    float fw = 1f / frames;
                    Rect uv = new Rect(frame * fw, 0f, fw, 1f);
                    GUI.DrawTextureWithTexCoords(portRect, sheet, uv, true);
                }

                speakerStyle.normal.textColor = line.isValkyrie
                    ? new Color(1.0f, 0.86f, 0.40f)
                    : new Color(0.38f, 0.96f, 0.88f);
                GUI.Label(new Rect(box.x + 170f, box.y + 16f, 460f, 26f), $"{line.speaker}  ·  FORTALEZA AÉREA", speakerStyle);

                string shown = line.text.Substring(0, visible);
                GUI.Label(new Rect(box.x + 170f, box.y + 48f, box.width - 190f, 84f), shown, textStyle);

                string hint = $"({lineIndex + 1}/{currentScript.Length})  [Espacio / Clic] Continuar   ·   [Esc] Omitir";
                GUI.Label(new Rect(box.x + 170f, box.yMax - 30f, box.width - 190f, 22f), hint, hintStyle);
            }
            finally
            {
                GUI.depth = prevDepth;
                GUI.matrix = prev;
            }
        }
    }
}
