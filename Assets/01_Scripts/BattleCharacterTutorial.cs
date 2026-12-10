using System.Collections.Generic;
using Kingdoms.Menu;
using Kingdoms.ShootEmUp;
using Kingdoms.Survival;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Progressive, non-blocking, per-character dialogue-style tutorial (Levels 1, 2 & 3).
/// Automatically shows ONLY the tips for the character the local player is currently controlling
/// (Guerrero, Mago, Animal Ágil or Valkiria) using their animated pixel-art talking portrait!
/// </summary>
public sealed class BattleCharacterTutorial : MonoBehaviour
{
    struct Tip
    {
        public string id;
        public string speaker;
        public string portraitKey;
        public string text;
        public float duration;
    }

    static BattleCharacterTutorial instance;
    static readonly HashSet<string> shownTips = new HashSet<string>();

    readonly Queue<Tip> queue = new Queue<Tip>();
    Tip activeTip;
    bool hasActive;
    float tipElapsed;
    float nextCheckAt;

    Texture2D activePortrait;
    string activePortraitKey;
    Texture2D texBg, texBorder, texAccent;
    GUIStyle speakerStyle, bodyStyle, hintStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        shownTips.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAttach()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name.Contains("MenuPrincipal"))
        {
            shownTips.Clear();
            return;
        }
        bool isGameplay = scene.name.Contains("Pueblo") || scene.name.Contains("Supervivencia") || scene.name.Contains("ShootEmUp");
        if (!isGameplay) return;

        if (!instance)
        {
            var go = new GameObject("BattleCharacterTutorial");
            instance = go.AddComponent<BattleCharacterTutorial>();
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void EnqueueOnce(string id, string speaker, string portraitKey, string text, float duration = 7.0f)
    {
        if (shownTips.Contains(id)) return;
        shownTips.Add(id);
        queue.Enqueue(new Tip { id = id, speaker = speaker, portraitKey = portraitKey, text = text, duration = duration });
    }

    void Update()
    {
        if (BattlePauseMenu.IsPaused || VillageIntroDialogue.IsActive || SurvivalIntroDialogue.IsActive || ShootEmUpIntroDialogue.IsBlockingSimulation) return;

        // Allow dismissing current tip early with Enter
        var kb = Keyboard.current;
        if (hasActive)
        {
            tipElapsed += Time.deltaTime;
            if (tipElapsed >= activeTip.duration || (kb != null && kb.enterKey.wasPressedThisFrame && tipElapsed > 0.6f))
            {
                hasActive = false;
            }
        }

        if (!hasActive && queue.Count > 0)
        {
            activeTip = queue.Dequeue();
            hasActive = true;
            tipElapsed = 0f;
            if (activePortraitKey != activeTip.portraitKey)
            {
                activePortraitKey = activeTip.portraitKey;
                activePortrait = Resources.Load<Texture2D>("Portraits/" + activePortraitKey);
            }
        }

        if (Time.time < nextCheckAt) return;
        nextCheckAt = Time.time + 0.35f;

        PollLevel1Tips();
        PollLevel2Tips();
        PollLevel3Tips();
    }

    static string K(string key) => $"<color=#FFE066><b>[{key}]</b></color>";

    static string RichSubstring(string rich, int visibleCount)
    {
        if (string.IsNullOrEmpty(rich) || visibleCount <= 0) return string.Empty;
        var sb = new System.Text.StringBuilder(rich.Length);
        int shown = 0;
        bool inTag = false;
        var openTags = new Stack<string>();

        for (int i = 0; i < rich.Length; i++)
        {
            char c = rich[i];
            if (c == '<')
            {
                inTag = true;
                int close = rich.IndexOf('>', i);
                if (close > i)
                {
                    string tag = rich.Substring(i, close - i + 1);
                    sb.Append(tag);
                    if (tag.StartsWith("</"))
                    {
                        if (openTags.Count > 0) openTags.Pop();
                    }
                    else if (tag.StartsWith("<color"))
                        openTags.Push("</color>");
                    else if (tag.Equals("<b>"))
                        openTags.Push("</b>");
                    i = close;
                    inTag = false;
                    continue;
                }
            }
            if (!inTag)
            {
                if (shown >= visibleCount) break;
                sb.Append(c);
                shown++;
            }
        }
        while (openTags.Count > 0) sb.Append(openTags.Pop());
        return sb.ToString();
    }

    static int VisibleCharCount(string rich)
    {
        if (string.IsNullOrEmpty(rich)) return 0;
        int count = 0;
        bool inTag = false;
        for (int i = 0; i < rich.Length; i++)
        {
            if (rich[i] == '<') { inTag = true; continue; }
            if (rich[i] == '>') { inTag = false; continue; }
            if (!inTag) count++;
        }
        return count;
    }

    void PollLevel1Tips()
    {
        var game = FindAnyObjectByType<VillageGame>();
        if (!game || !game.warrior || !game.mage) return;

        VillageHero localHero = game.ActiveHero;
        if (VillageOnline.Instance && VillageOnline.Instance.Connected)
        {
            int hostSlot = BattleMatchConfig.LaunchedFromMenu ? Mathf.Clamp(BattleMatchConfig.HostHeroSlot, 0, 1) : 0;
            int localSlot = VillageOnline.Instance.IsHost ? hostSlot : (1 - hostSlot);
            localHero = localSlot == 1 ? game.mage : game.warrior;
        }
        if (!localHero) return;

        float doorX = game.liftSeal ? game.liftSeal.position.x : (game.gate ? game.gate.position.x : 140f);
        bool nearDoor = !game.gateOpen && localHero.transform.position.x >= doorX - 12f;

        if (!localHero.isMage)
        {
            EnqueueOnce("L1_W_MOVE", "GUERRERO", "Portrait_Guerrero_TalkSheet",
                $"¡Muévete con {K("A / D")} y salta con {K("Espacio")}! Golpea los cofres con {K("F")} o {K("Clic Izq")} para conseguir equipo.", 7.5f);
            if (localHero.hasEquipment)
                EnqueueOnce("L1_W_SHIELD", "GUERRERO", "Portrait_Guerrero_TalkSheet",
                    $"¡Espada y escudo listos! Mantén {K("L")} o {K("Clic Der")} para cubrirte ({K("L / Clic Der + W")} cubre arriba) y ataca con {K("F")} o {K("Clic Izq")}.", 7.5f);
            if (nearDoor)
                EnqueueOnce("L1_W_LIFT", "GUERRERO", "Portrait_Guerrero_TalkSheet",
                    $"¡Puerta bloqueada! Acércate al Mago y pulsen {K("G")} ambos para subir en burbuja al sello elevado y abrir la puerta ({K("G")} suelta).", 8.0f);
        }
        else
        {
            EnqueueOnce("L1_M_MOVE", "MAGO", "Portrait_Mago_TalkSheet",
                $"¡Muévete con {K("A / D")} y salta con {K("Espacio")} / {K("W")}! Lanza disparos arcanos con {K("F")} o {K("Clic Izq")}.", 7.5f);
            if (localHero.fireCharge > 0f || localHero.iceCharge > 0f || localHero.protectionCharge > 0f)
                EnqueueOnce("L1_M_BOOK", "MAGO", "Portrait_Mago_TalkSheet",
                    $"¡Grimorio obtenido! Cambia entre Fuego, Hielo y Protección con {K("Q / E")} y actívalo con {K("R")}.", 7.5f);
            if (nearDoor)
                EnqueueOnce("L1_M_LIFT", "MAGO", "Portrait_Mago_TalkSheet",
                    $"¡Puerta bloqueada! Acércate al Guerrero y pulsen {K("G")} ambos para elevarlo en burbuja (dirige y pulsa {K("G")} para soltar) hasta el interruptor.", 8.0f);
        }
    }

    void PollLevel2Tips()
    {
        var arena = SurvivalArena.Instance;
        if (!arena || arena.heroes == null || arena.heroes.Length < 2) return;

        var localHero = arena.Selected;
        if (!localHero) return;

        if (!localHero.IsMage)
        {
            EnqueueOnce("L2_W_PREP", "GUERRERO", "Portrait_Guerrero_TalkSheet",
                $"¡Arena de supervivencia! Recoge armadura y pociones. {K("W A S D")} mueve, {K("Espacio")} salta, {K("F")} / {K("Clic Izq")} ataca y {K("L")} / {K("Clic Der")} bloquea.", 7.5f);
        }
        else
        {
            EnqueueOnce("L2_M_PREP", "MAGO", "Portrait_Mago_TalkSheet",
                $"¡Arena de supervivencia! Recoge libros elementales. {K("W A S D")} mueve, {K("F")} / {K("Clic Izq")} dispara, {K("Q / E")} cambia libro y {K("R")} lanza magia.", 7.5f);
        }
    }

    void PollLevel3Tips()
    {
        var mgr = ShootEmUpManager.Instance;
        if (!mgr || mgr.heroes == null || mgr.heroes.Length < 2) return;

        var localHero = mgr.heroes[Mathf.Clamp(mgr.ActiveLocalHero, 0, mgr.heroes.Length - 1)];
        if (!localHero) return;

        if (localHero.IsAnimal)
        {
            EnqueueOnce("L3_A_FOOT", "KETHRA", "Portrait_Animal_TalkSheet",
                $"¡Fortaleza Sci-Fi! Muévete con {K("A / D")}, pulsa {K("Espacio x2")} para Doble Salto y {K("Clic Izq")} / {K("F")} para disparar.", 7.5f);
            if (mgr.Mode == LevelMode.OnFoot && localHero.transform.position.x > 24f)
                EnqueueOnce("L3_A_SPEC", "KETHRA", "Portrait_Animal_TalkSheet",
                    $"Pulsa {K("R")} (o mantén {K("G")}) para lanzar tu Flecha Perforante, y pulsa {K("C")} para la habilidad combinada.", 7.0f);
            if (mgr.Mode == LevelMode.Flight)
                EnqueueOnce("L3_A_FLY", "KETHRA", "Portrait_Animal_TalkSheet",
                    $"¡Modo Vuelo 360°! Muévete con {K("W A S D")}, apunta con el ratón y mantén {K("Clic Izq")} / {K("F")} para barrer las defensas.", 7.0f);
        }
        else
        {
            EnqueueOnce("L3_V_FOOT", "VALKIRIA", "Portrait_Valkiria_TalkSheet",
                $"¡Fortaleza Sci-Fi! Muévete con {K("A / D")}, mantén {K("Espacio")} en el aire para planear y {K("Clic Izq")} / {K("F")} para lanzar 3 flechas.", 7.5f);
            if (mgr.Mode == LevelMode.OnFoot && localHero.transform.position.x > 24f)
                EnqueueOnce("L3_V_SPEC", "VALKIRIA", "Portrait_Valkiria_TalkSheet",
                    $"Recoge armadura para aguantar más impactos y pulsa {K("C")} junto a tu compañero para el ataque combinado.", 7.0f);
            if (mgr.Mode == LevelMode.Flight)
                EnqueueOnce("L3_V_FLY", "VALKIRIA", "Portrait_Valkiria_TalkSheet",
                    $"¡Modo Vuelo 360°! Muévete con {K("W A S D")}, apunta con el ratón y mantén {K("Clic Izq")} / {K("F")} para ráfagas triples.", 7.0f);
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
        texBg = MakeTex(new Color(0.06f, 0.05f, 0.09f, 0.90f));
        texBorder = MakeTex(new Color(0.84f, 0.64f, 0.24f, 0.95f));
        texAccent = MakeTex(new Color(0.20f, 0.14f, 0.09f, 0.95f));

        speakerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
        BattleUIStyles.SetTextColor(speakerStyle, new Color(1.0f, 0.86f, 0.44f));

        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true, richText = true };
        BattleUIStyles.SetTextColor(bodyStyle, new Color(0.96f, 0.95f, 0.91f));

        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, richText = true };
        BattleUIStyles.SetTextColor(hintStyle, new Color(0.74f, 0.72f, 0.65f));
    }

    void OnGUI()
    {
        if (!hasActive || BattlePauseMenu.IsPaused || VillageIntroDialogue.IsActive || SurvivalIntroDialogue.IsActive || ShootEmUpIntroDialogue.IsBlockingSimulation) return;
        EnsureStyles();

        var prev = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));
        try
        {
            // Smooth fade-in and fade-out
            float alpha = Mathf.Clamp01(tipElapsed / 0.25f) * Mathf.Clamp01((activeTip.duration - tipElapsed) / 0.45f);
            Color oldCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            // Level 3 tutorial sits at the bottom so it never obstructs action/aiming; Levels 1 & 2 stay centered!
            bool isLevel3 = ShootEmUpManager.Instance != null;
            float boxY = isLevel3 ? 594f : 306f;
            Rect box = new Rect(220f, boxY, 840f, 108f);
            GUI.DrawTexture(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), texBorder);
            GUI.DrawTexture(box, texBg);

            // Animated talking portrait (4-frame horizontal talksheet!)
            Rect portRect = new Rect(box.x + 12f, box.y + 10f, 88f, 88f);
            GUI.DrawTexture(new Rect(portRect.x - 2f, portRect.y - 2f, portRect.width + 4f, portRect.height + 4f), texBorder);
            GUI.DrawTexture(portRect, texAccent);

            int totalChars = VisibleCharCount(activeTip.text);
            int visibleChars = Mathf.Min(totalChars, Mathf.FloorToInt(tipElapsed * 44f));
            bool speaking = visibleChars < totalChars;

            if (activePortrait)
            {
                int frame = speaking ? (Mathf.FloorToInt(tipElapsed * 10f) % 4) : 0;
                Rect uv = new Rect(frame * 0.25f, 0f, 0.25f, 1f);
                GUI.DrawTextureWithTexCoords(portRect, activePortrait, uv, true);
            }

            GUI.Label(new Rect(box.x + 114f, box.y + 8f, 340f, 22f), $"GUÍA · {activeTip.speaker}", speakerStyle);
            GUI.Label(new Rect(box.x + 560f, box.y + 10f, 266f, 18f), $"{K("Enter")}: cerrar", hintStyle);

            string shownText = RichSubstring(activeTip.text, visibleChars);
            GUI.Label(new Rect(box.x + 114f, box.y + 32f, box.width - 130f, 68f), shownText, bodyStyle);

            GUI.color = oldCol;
        }
        finally
        {
            GUI.matrix = prev;
        }
    }
}
