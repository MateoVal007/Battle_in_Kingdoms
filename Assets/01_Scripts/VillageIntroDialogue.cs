using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Classic Mega Man X4 style intro conversation between Guerrero & Mago at the TOP of Level 1!
// Appears ONCE per run, BEFORE hero health/ability bars appear.
// In Online mode, BOTH players must press Skip (2/2) to skip the dialogue together!
public sealed class VillageIntroDialogue : MonoBehaviour
{
    public static VillageIntroDialogue Instance { get; private set; }
    public static bool IsActive => Instance && Instance.playing;
    public static bool LocalSkipVoted { get; private set; }
    public static bool CompletedNormally { get; private set; }

    static bool shownForCurrentRun;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void HookSceneReset()
    {
        SceneManager.sceneLoaded += (scene, _) =>
        {
            if (string.Equals(scene.name, "MenuPrincipal", System.StringComparison.OrdinalIgnoreCase))
            {
                shownForCurrentRun = false;
                LocalSkipVoted = false;
                CompletedNormally = false;
            }
        };
    }

    struct Line
    {
        public bool isMage;
        public string speaker;
        public string text;
    }

    static readonly Line[] Script =
    {
        new Line { isMage = false, speaker = "GUERRERO", text = "El pueblo está bajo asedio... Las tropas oscuras bloquearon el paso hacia la fortaleza." },
        new Line { isMage = true,  speaker = "MAGO",     text = "Siento una magia antigua detrás de ese sello rúnico. Si avanzamos juntos, podremos romperlo." },
        new Line { isMage = false, speaker = "GUERRERO", text = "Yo cubriré el frente con mi espada y escudo. ¡Tú mantén tus encantamientos listos desde atrás!" },
        new Line { isMage = true,  speaker = "MAGO",     text = "Trato hecho. Fuego, hielo y escudo arcano a tu señal. ¡No dejemos a ningún invasor en pie!" },
        new Line { isMage = false, speaker = "GUERRERO", text = "¡En marcha! ¡Por los reinos!" },
    };

    static readonly int[] TalkSequence = { 1, 3, 2, 3, 1, 2, 0, 2, 3, 1 };

    bool playing;
    bool finished;
    bool warriorSkipVote, mageSkipVote;
    int lineIndex;
    float charTimer;
    int visibleChars;
    float talkClock;
    float inputReadyAt;

    Texture2D warriorSheet;
    Texture2D mageSheet;
    Texture2D panelBg, goldBorder, warriorAccent, mageAccent, dimBg, btnBg, btnHoverBg, btnVotedBg;
    Font titleFont, bodyFont;
    GUIStyle speakerStyle, speakerShadowStyle, textStyle, textShadowStyle, hintStyle, skipBtnStyle;
    bool stylesReady;

    AudioSource blipSource;
    AudioClip warriorBlip, mageBlip;

    public static void TryStart(MonoBehaviour host)
    {
        if (Instance || shownForCurrentRun) return;
        if (VillageOnline.Instance && VillageOnline.Instance.Smoke) return;
        shownForCurrentRun = true;
        LocalSkipVoted = false;
        CompletedNormally = false;
        var go = new GameObject("VillageIntroDialogue");
        var dlg = go.AddComponent<VillageIntroDialogue>();
        dlg.Begin();
    }

    public static void SyncOnlineState(bool dismissed, bool wSkip, bool mSkip)
    {
        if (!Instance) return;
        Instance.warriorSkipVote = wSkip;
        Instance.mageSkipVote = mSkip;
        if (dismissed && Instance.playing)
            Instance.CloseDialogue();
    }

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Begin()
    {
        warriorSheet = Resources.Load<Texture2D>("Portraits/Portrait_Guerrero_TalkSheet");
        mageSheet    = Resources.Load<Texture2D>("Portraits/Portrait_Mago_TalkSheet");
        if (warriorSheet) warriorSheet.filterMode = FilterMode.Point;
        if (mageSheet) mageSheet.filterMode = FilterMode.Point;

        blipSource = gameObject.AddComponent<AudioSource>();
        blipSource.playOnAwake = false;
        blipSource.spatialBlend = 0f;
        blipSource.volume = 0.14f;
        warriorBlip = CreateBlipClip(210f, 0.032f);
        mageBlip    = CreateBlipClip(320f, 0.032f);

        lineIndex = 0;
        visibleChars = 0;
        charTimer = 0f;
        playing = true;
        finished = false;
        inputReadyAt = Time.unscaledTime + 0.30f;
    }

    bool IsOnlineMatch => VillageOnline.Instance != null;

    void RequestSkip()
    {
        if (IsOnlineMatch)
        {
            LocalSkipVoted = true;
            // In online mode, BOTH players must press Skip (2/2) — Host closes via VillageNetworkWorld!
        }
        else
        {
            CloseDialogue();
        }
    }

    void Update()
    {
        if (!playing || finished) return;

        // In online mode, wait until both players are connected before playing the intro!
        if (VillageOnline.Instance && (!VillageOnline.Instance.Connected || VillageOnline.Instance.PlayerCount < 2))
            return;

        var line = Script[lineIndex];
        bool stillTyping = visibleChars < line.text.Length;

        if (stillTyping)
        {
            charTimer += Time.unscaledDeltaTime * 46f;
            int nextChars = Mathf.Min(line.text.Length, Mathf.FloorToInt(charTimer));
            if (nextChars > visibleChars)
            {
                if (nextChars % 3 == 0 && blipSource)
                {
                    blipSource.pitch = Random.Range(0.95f, 1.07f);
                    blipSource.PlayOneShot(line.isMage ? mageBlip : warriorBlip);
                }
                visibleChars = nextChars;
            }
            talkClock += Time.unscaledDeltaTime * 11.5f;
        }

        if (Time.unscaledTime < inputReadyAt) return;

        var k = Keyboard.current;
        var m = Mouse.current;

        if (k != null && (k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame))
        {
            RequestSkip();
            return;
        }

        bool advancePressed = (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.fKey.wasPressedThisFrame))
                           || (m != null && m.leftButton.wasPressedThisFrame);

        if (advancePressed)
        {
            if (stillTyping)
            {
                visibleChars = line.text.Length;
            }
            else
            {
                lineIndex++;
                if (lineIndex >= Script.Length)
                {
                    CompletedNormally = true;
                    if (IsOnlineMatch)
                        LocalSkipVoted = true; // Signals completion to partner if online
                    else
                        CloseDialogue();
                }
                else
                {
                    visibleChars = 0;
                    charTimer = 0f;
                    talkClock = 0f;
                }
            }
        }
    }

    void CloseDialogue()
    {
        playing = false;
        finished = true;
        Destroy(gameObject);
    }

    void EnsureStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        titleFont = LoadFont(new[] { "Cinzel", "Palatino Linotype", "Georgia", "Cambria", "Segoe UI" }, 19);
        bodyFont  = LoadFont(new[] { "Georgia", "Cambria", "Palatino Linotype", "Segoe UI" }, 20);

        dimBg         = MakeSolid(new Color(0.02f, 0.02f, 0.05f, 0.36f));
        panelBg       = MakeGradientBox(64, 64, new Color(0.05f, 0.06f, 0.13f, 0.94f), new Color(0.02f, 0.025f, 0.06f, 0.96f));
        goldBorder    = MakeSolid(new Color(0.92f, 0.72f, 0.28f, 0.98f));
        warriorAccent = MakeSolid(new Color(0.22f, 0.56f, 0.96f, 0.98f));
        mageAccent    = MakeSolid(new Color(0.64f, 0.32f, 0.96f, 0.98f));
        btnBg         = MakeSolid(new Color(0.14f, 0.12f, 0.22f, 0.95f));
        btnHoverBg    = MakeSolid(new Color(0.32f, 0.22f, 0.12f, 0.98f));
        btnVotedBg    = MakeSolid(new Color(0.14f, 0.34f, 0.20f, 0.96f));

        speakerStyle = new GUIStyle(GUI.skin.label)
        {
            font = titleFont,
            fontSize = 19,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false
        };
        BattleUIStyles.SetTextColor(speakerStyle, new Color(1.0f, 0.90f, 0.52f));
        speakerShadowStyle = new GUIStyle(speakerStyle);
        BattleUIStyles.SetTextColor(speakerShadowStyle, new Color(0f, 0f, 0f, 0.95f));

        textStyle = new GUIStyle(GUI.skin.label)
        {
            font = bodyFont,
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true
        };
        BattleUIStyles.SetTextColor(textStyle, new Color(0.98f, 0.95f, 0.88f));
        textShadowStyle = new GUIStyle(textStyle);
        BattleUIStyles.SetTextColor(textShadowStyle, new Color(0.02f, 0.02f, 0.04f, 0.95f));

        hintStyle = new GUIStyle(GUI.skin.label)
        {
            font = bodyFont,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            wordWrap = false
        };
        BattleUIStyles.SetTextColor(hintStyle, new Color(0.98f, 0.84f, 0.42f));

        skipBtnStyle = new GUIStyle(GUI.skin.button)
        {
            font = bodyFont,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        skipBtnStyle.normal.background = btnBg;
        skipBtnStyle.hover.background = btnHoverBg;
        skipBtnStyle.active.background = btnHoverBg;
        BattleUIStyles.SetTextColor(skipBtnStyle, new Color(0.95f, 0.88f, 0.72f));
    }

    void OnGUI()
    {
        if (!playing || finished) return;
        if (VillageOnline.Instance && (!VillageOnline.Instance.Connected || VillageOnline.Instance.PlayerCount < 2))
            return;

        EnsureStyles();
        var oldMat = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));

        // Top cinematic strip (dialogue appears at the TOP BEFORE hero HP/ability bars!)
        GUI.DrawTexture(new Rect(0f, 0f, 1280f, 224f), dimBg);

        int safeIdx = Mathf.Clamp(lineIndex, 0, Script.Length - 1);
        var line = Script[safeIdx];
        bool typing = visibleChars < line.text.Length;
        int mouthFrame = typing ? TalkSequence[Mathf.FloorToInt(talkClock) % TalkSequence.Length] : 0;

        Rect box = new Rect(110f, 22f, 1060f, 180f);
        DrawFrame(box, goldBorder, 3f);
        GUI.DrawTexture(new Rect(box.x + 3f, box.y + 3f, box.width - 6f, box.height - 6f), panelBg);

        Texture2D accent = line.isMage ? mageAccent : warriorAccent;
        GUI.DrawTexture(new Rect(box.x + 3f, box.y + 3f, box.width - 6f, 4f), accent);

        // Animated Talking Portrait (Left = Guerrero, Right = Mago)
        const float portSize = 148f;
        float portX = line.isMage ? (box.xMax - portSize - 16f) : (box.x + 16f);
        float portY = box.y + 16f;
        Rect portRect = new Rect(portX, portY, portSize, portSize);
        DrawFrame(new Rect(portRect.x - 3f, portRect.y - 3f, portRect.width + 6f, portRect.height + 6f), accent, 3f);

        Texture2D sheet = line.isMage ? mageSheet : warriorSheet;
        if (sheet)
        {
            Rect uv = new Rect(mouthFrame * 0.25f, 0f, 0.25f, 1f);
            GUI.DrawTextureWithTexCoords(portRect, sheet, uv);
        }

        float textX = line.isMage ? (box.x + 28f) : (portRect.xMax + 24f);
        float textW = box.width - portSize - 68f;

        Rect nameRect = new Rect(textX, box.y + 16f, 340f, 28f);
        speakerStyle.normal.textColor = line.isMage ? new Color(0.84f, 0.66f, 1.0f) : new Color(0.62f, 0.86f, 1.0f);
        GUI.Label(new Rect(nameRect.x + 2f, nameRect.y + 2f, nameRect.width, nameRect.height), line.speaker, speakerShadowStyle);
        GUI.Label(nameRect, line.speaker, speakerStyle);

        GUI.DrawTexture(new Rect(textX, box.y + 46f, textW, 2f), accent);

        string shown = line.text.Substring(0, Mathf.Clamp(visibleChars, 0, line.text.Length));
        Rect bodyRect = new Rect(textX, box.y + 56f, textW, 84f);
        GUI.Label(new Rect(bodyRect.x + 2f, bodyRect.y + 2f, bodyRect.width, bodyRect.height), shown, textShadowStyle);
        GUI.Label(bodyRect, shown, textStyle);

        int votes = (warriorSkipVote ? 1 : 0) + (mageSkipVote ? 1 : 0);
        if (IsOnlineMatch && LocalSkipVoted && votes == 0) votes = 1;

        string arrow = (!typing && Mathf.FloorToInt(Time.unscaledTime * 3.5f) % 2 == 0) ? "  ▼" : "   ";
        string prompt = IsOnlineMatch && LocalSkipVoted
            ? $"Listo para saltar ({votes}/2) · Esperando a que tu compañero pulse Saltar..."
            : typing ? "Espacio / Clic: completar"
            : $"Espacio / Clic: continuar ({safeIdx + 1}/{Script.Length}){arrow}";
        GUI.Label(new Rect(textX, box.yMax - 30f, textW, 22f), prompt, hintStyle);

        // Skip Button (shows 0/2 or 1/2 in Online mode!)
        float skipW = IsOnlineMatch ? 154f : 118f;
        Rect skipRect = new Rect(box.xMax - (line.isMage ? portSize + skipW + 30f : skipW + 14f), box.y + 14f, skipW, 26f);
        DrawFrame(new Rect(skipRect.x - 1f, skipRect.y - 1f, skipRect.width + 2f, skipRect.height + 2f), goldBorder, 1f);
        skipBtnStyle.normal.background = (IsOnlineMatch && LocalSkipVoted) ? btnVotedBg : btnBg;
        string skipLabel = IsOnlineMatch ? $"Saltar [Esc] ({votes}/2)" : "Saltar [Esc]";
        if (GUI.Button(skipRect, skipLabel, skipBtnStyle))
            RequestSkip();

        GUI.matrix = oldMat;
    }

    static void DrawFrame(Rect r, Texture2D col, float t)
    {
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), col);
        GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), col);
        GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), col);
        GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), col);
    }

    static Texture2D MakeSolid(Color c)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 2; y++)
            for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
        t.Apply();
        return t;
    }

    static Texture2D MakeGradientBox(int w, int h, Color top, Color bot)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < h; y++)
        {
            Color c = Color.Lerp(bot, top, y / (float)(h - 1));
            for (int x = 0; x < w; x++) t.SetPixel(x, y, c);
        }
        t.Apply();
        return t;
    }

    static Font LoadFont(string[] candidates, int size)
    {
        try
        {
            var installed = Font.GetOSInstalledFontNames();
            foreach (var c in candidates)
                foreach (var inst in installed)
                    if (string.Equals(inst, c, System.StringComparison.OrdinalIgnoreCase))
                        return Font.CreateDynamicFontFromOSFont(inst, size);
        }
        catch { }
        return null;
    }

    static AudioClip CreateBlipClip(float freq, float dur)
    {
        int sr = 22050;
        int len = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
        var data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = 1f - (i / (float)len);
            data[i] = Mathf.Sin(t * freq * Mathf.PI * 2f) * env * 0.45f;
        }
        var clip = AudioClip.Create("DlgBlip", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
