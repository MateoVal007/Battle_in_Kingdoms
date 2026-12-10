using UnityEngine;

// Forged dark-fantasy Warcraft / God of War style HUD for Level 1 (Guerrero & Mago)
// Features sculpted beveled bronze/iron plates, pixel-art hero medallions, animated God-of-War HP damage trails,
// forged steel armor & arcane bars, and pixel star/heart emblems — zero per-frame texture allocations.
public static class VillageFantasyHUD
{
    static bool initialized;
    static Font headerFont, bodyFont;

    static Texture2D texPlate, texSubPlate, texBarTrack, texHpFill, texHpLow, texHpLag, texArmorFill, texArmorEmpty;
    static Texture2D texArcaneFire, texArcaneIce, texArcaneWard, texGoldTrim;
    static Texture2D texCrestWarrior, texCrestMage, texIconStar, texIconHeart, texIconShield;

    static GUIStyle plateStyle, subPlateStyle, nameStyle, nameShadowStyle, barTextStyle, barTextShadowStyle;
    static GUIStyle statGoldStyle, statRedStyle, statMutedStyle, zoneTitleStyle, zoneTitleShadowStyle, zoneSubStyle, noticeStyle, smallBtnStyle;

    // Smooth God-of-War trailing damage lag (tracks previous HP cleanly for warrior [0] & mage [1])
    static readonly float[] lagHp = { 100f, 100f };
    static float lastLagTime;

    static void EnsureInit()
    {
        if (initialized) return;
        initialized = true;

        headerFont = LoadFont(new[] { "Palatino Linotype", "Georgia", "Cambria", "Segoe UI" }, 15);
        bodyFont   = LoadFont(new[] { "Segoe UI", "Georgia", "Arial" }, 13);

        texPlate      = MakeForgedPlate(64, 64, new Color(0.065f, 0.052f, 0.068f, 0.93f), new Color(0.84f, 0.64f, 0.24f, 0.98f), new Color(0.32f, 0.20f, 0.09f, 0.94f), true);
        texSubPlate   = MakeForgedPlate(40, 40, new Color(0.055f, 0.048f, 0.065f, 0.88f), new Color(0.56f, 0.42f, 0.20f, 0.88f), new Color(0.20f, 0.14f, 0.08f, 0.88f), false);
        texBarTrack   = MakeBarTroughTex(32, 24, new Color(0.04f, 0.025f, 0.035f, 0.96f), new Color(0.66f, 0.48f, 0.18f, 0.95f));
        texHpFill     = MakeBeveledBarTex(4, 24, new Color(0.95f, 0.22f, 0.18f), new Color(0.74f, 0.07f, 0.09f), new Color(0.42f, 0.03f, 0.05f));
        texHpLow      = MakeBeveledBarTex(4, 24, new Color(1.0f, 0.42f, 0.16f), new Color(0.86f, 0.10f, 0.06f), new Color(0.48f, 0.02f, 0.02f));
        texHpLag      = MakeBeveledBarTex(4, 24, new Color(1.0f, 0.95f, 0.68f), new Color(0.95f, 0.72f, 0.22f), new Color(0.72f, 0.44f, 0.08f));
        texArmorFill  = MakeBeveledBarTex(4, 16, new Color(0.76f, 0.88f, 1.0f), new Color(0.32f, 0.54f, 0.78f), new Color(0.16f, 0.28f, 0.45f));
        texArmorEmpty = MakeBeveledBarTex(4, 16, new Color(0.22f, 0.20f, 0.22f), new Color(0.14f, 0.13f, 0.15f), new Color(0.09f, 0.08f, 0.10f));
        texArcaneFire = MakeBeveledBarTex(4, 16, new Color(1.0f, 0.76f, 0.30f), new Color(0.94f, 0.34f, 0.08f), new Color(0.55f, 0.12f, 0.03f));
        texArcaneIce  = MakeBeveledBarTex(4, 16, new Color(0.72f, 0.96f, 1.0f), new Color(0.18f, 0.68f, 0.95f), new Color(0.08f, 0.34f, 0.58f));
        texArcaneWard = MakeBeveledBarTex(4, 16, new Color(0.74f, 0.94f, 1.0f), new Color(0.44f, 0.46f, 0.95f), new Color(0.22f, 0.18f, 0.56f));
        texGoldTrim   = MakeSolidTex(new Color(0.92f, 0.72f, 0.26f, 0.95f));

        texCrestWarrior = MakeHeroCrest(isMage: false);
        texCrestMage    = MakeHeroCrest(isMage: true);
        texIconStar     = MakePixelStar();
        texIconHeart    = MakePixelHeart();
        texIconShield   = MakePixelShield();

        plateStyle = new GUIStyle { normal = { background = texPlate }, border = new RectOffset(8, 8, 8, 8) };
        subPlateStyle = new GUIStyle { normal = { background = texSubPlate }, border = new RectOffset(6, 6, 6, 6) };

        nameStyle = new GUIStyle(GUI.skin.label) { font = headerFont, fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
        BattleUIStyles.SetTextColor(nameStyle, new Color(1.0f, 0.88f, 0.48f));
        nameShadowStyle = new GUIStyle(nameStyle);
        BattleUIStyles.SetTextColor(nameShadowStyle, new Color(0.04f, 0.02f, 0.02f, 0.95f));

        barTextStyle = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleCenter };
        BattleUIStyles.SetTextColor(barTextStyle, new Color(1.0f, 0.97f, 0.90f));
        barTextShadowStyle = new GUIStyle(barTextStyle);
        BattleUIStyles.SetTextColor(barTextShadowStyle, new Color(0f, 0f, 0f, 0.92f));

        statGoldStyle = new GUIStyle(GUI.skin.label) { font = headerFont, fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
        BattleUIStyles.SetTextColor(statGoldStyle, new Color(1.0f, 0.84f, 0.30f));

        statRedStyle = new GUIStyle(GUI.skin.label) { font = headerFont, fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
        BattleUIStyles.SetTextColor(statRedStyle, new Color(1.0f, 0.46f, 0.44f));

        statMutedStyle = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
        BattleUIStyles.SetTextColor(statMutedStyle, new Color(0.84f, 0.80f, 0.74f));

        zoneTitleStyle = new GUIStyle(GUI.skin.label) { font = headerFont, fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleCenter };
        BattleUIStyles.SetTextColor(zoneTitleStyle, new Color(1.0f, 0.88f, 0.50f));
        zoneTitleShadowStyle = new GUIStyle(zoneTitleStyle);
        BattleUIStyles.SetTextColor(zoneTitleShadowStyle, new Color(0.04f, 0.02f, 0.02f, 0.95f));

        zoneSubStyle = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleCenter };
        BattleUIStyles.SetTextColor(zoneSubStyle, new Color(0.76f, 0.86f, 0.96f));

        noticeStyle = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleCenter };
        BattleUIStyles.SetTextColor(noticeStyle, new Color(1.0f, 0.94f, 0.72f));

        var btnNorm = MakeForgedPlate(32, 32, new Color(0.18f, 0.11f, 0.08f, 0.95f), new Color(0.86f, 0.64f, 0.24f, 0.95f), new Color(0.35f, 0.22f, 0.10f, 0.9f), false);
        var btnHov  = MakeForgedPlate(32, 32, new Color(0.42f, 0.18f, 0.08f, 0.98f), new Color(1.0f, 0.86f, 0.40f, 1f), new Color(0.65f, 0.34f, 0.12f, 0.95f), false);
        smallBtnStyle = new GUIStyle(GUI.skin.button)
        {
            font = bodyFont,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            border = new RectOffset(6, 6, 6, 6)
        };
        smallBtnStyle.normal.background = btnNorm;
        smallBtnStyle.hover.background = btnHov;
        smallBtnStyle.active.background = btnHov;
        BattleUIStyles.SetTextColor(smallBtnStyle, new Color(1.0f, 0.94f, 0.76f));
    }

    public static GUIStyle PlateStyle { get { EnsureInit(); return plateStyle; } }
    public static GUIStyle SubPlateStyle { get { EnsureInit(); return subPlateStyle; } }
    public static GUIStyle SmallMutedStyle { get { EnsureInit(); return statMutedStyle; } }
    public static GUIStyle GoldLabelStyle { get { EnsureInit(); return statGoldStyle; } }
    public static GUIStyle NoticeStyle { get { EnsureInit(); return noticeStyle; } }

    public static void TickExternalLag(int warriorHp, int mageHp)
    {
        EnsureInit();
        if (Time.time > lastLagTime + 0.0001f)
        {
            float dt = Mathf.Min(0.05f, Time.time - lastLagTime);
            lastLagTime = Time.time;
            UpdateLag(0, warriorHp, dt);
            UpdateLag(1, mageHp, dt);
        }
    }

    public static void DrawCustomHeroPlate(Rect r, string title, bool isMage, int health, int armor, bool hasEquipment,
        int selectedSpell, float spellCharge, bool spellActive, int stars, int lives, bool isDown, float recoverySec,
        bool isControlled, int lagSlot, bool crestOnRight)
    {
        EnsureInit();
        GUI.Box(r, "", plateStyle);

        if (isControlled)
        {
            GUI.DrawTexture(new Rect(r.x + 4f, r.y + 2f, r.width - 8f, 2f), texGoldTrim);
        }

        const float crestSize = 68f;
        float crestX = crestOnRight ? (r.xMax - crestSize - 10f) : (r.x + 10f);
        float crestY = r.y + 12f;
        GUI.DrawTexture(new Rect(crestX, crestY, crestSize, crestSize), isMage ? texCrestMage : texCrestWarrior);

        float contentX = crestOnRight ? (r.x + 14f) : (r.x + 86f);
        float contentW = r.width - 100f;

        string statusTag = isDown ? "  ·  CAÍDO"
            : recoverySec > 0.25f ? $"  ·  ESC {Mathf.CeilToInt(recoverySec)}s"
            : isControlled ? "  ◄" : "";
        DrawShadowLabel(new Rect(contentX, r.y + 9f, contentW, 22f), title + statusTag, nameStyle, nameShadowStyle);

        // Sculpted crimson Health Bar with God-of-War golden damage trail
        Rect hpOuter = new Rect(contentX, r.y + 33f, contentW, 23f);
        GUI.DrawTexture(hpOuter, texBarTrack);
        Rect hpInner = new Rect(hpOuter.x + 3f, hpOuter.y + 3f, hpOuter.width - 6f, hpOuter.height - 6f);

        float hpFrac = Mathf.Clamp01(health / 100f);
        float lagFrac = Mathf.Clamp01(lagHp[Mathf.Clamp(lagSlot, 0, 1)] / 100f);
        if (lagFrac > hpFrac + 0.005f)
            GUI.DrawTexture(new Rect(hpInner.x, hpInner.y, hpInner.width * lagFrac, hpInner.height), texHpLag);
        if (hpFrac > 0.001f)
        {
            bool lowHp = health <= 25;
            Texture2D fill = lowHp && (Mathf.FloorToInt(Time.time * 6f) % 2 == 0) ? texHpLow : texHpFill;
            GUI.DrawTexture(new Rect(hpInner.x, hpInner.y, hpInner.width * hpFrac, hpInner.height), fill);
        }
        GUI.color = new Color(0.12f, 0.06f, 0.04f, 0.55f);
        for (int s = 1; s <= 3; s++)
            GUI.DrawTexture(new Rect(hpInner.x + hpInner.width * (s * 0.25f), hpInner.y, 1.5f, hpInner.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        string hpTxt = isDown ? (lives > 0 ? "CAÍDO · PULSA T" : "DERRIBADO") : $"{health} / 100";
        DrawShadowLabel(hpOuter, hpTxt, barTextStyle, barTextShadowStyle);

        // Secondary bar: Forged Steel Armor (Guerrero) or Active Element (Mago)
        Rect subOuter = new Rect(contentX, r.y + 60f, contentW, 17f);
        GUI.DrawTexture(subOuter, texBarTrack);
        Rect subInner = new Rect(subOuter.x + 2f, subOuter.y + 2f, subOuter.width - 4f, subOuter.height - 4f);

        if (!isMage)
        {
            float armFrac = hasEquipment ? Mathf.Clamp01(armor / 60f) : 0f;
            GUI.DrawTexture(subInner, texArmorEmpty);
            if (armFrac > 0.001f)
                GUI.DrawTexture(new Rect(subInner.x, subInner.y, subInner.width * armFrac, subInner.height), texArmorFill);
            GUI.color = new Color(0.08f, 0.12f, 0.18f, 0.55f);
            for (int s = 1; s <= 2; s++)
                GUI.DrawTexture(new Rect(subInner.x + subInner.width * (s / 3f), subInner.y, 1.5f, subInner.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.DrawTexture(new Rect(subOuter.x + 4f, subOuter.y + 1f, 14f, 14f), texIconShield);
            string armTxt = hasEquipment ? $"ARMADURA {armor}/60" : "SIN ARMADURA";
            DrawShadowLabel(new Rect(subOuter.x + 14f, subOuter.y - 1f, subOuter.width - 14f, subOuter.height + 2f), armTxt, barTextStyle, barTextShadowStyle);
        }
        else
        {
            int sel = Mathf.Clamp(selectedSpell, 0, 2);
            float maxC = VillageHero.ItemMaximum(sel);
            float frac = Mathf.Clamp01(spellCharge / Mathf.Max(1f, maxC));
            Texture2D elemTex = sel == 0 ? texArcaneFire : sel == 1 ? texArcaneIce : texArcaneWard;
            GUI.DrawTexture(subInner, texArmorEmpty);
            if (frac > 0.001f)
                GUI.DrawTexture(new Rect(subInner.x, subInner.y, subInner.width * frac, subInner.height), elemTex);

            string elemName = VillageHero.ItemNames[sel].ToUpperInvariant();
            string subTxt = spellActive ? $"{elemName} · ACTIVA" : elemName;
            DrawShadowLabel(new Rect(subOuter.x, subOuter.y - 1f, subOuter.width, subOuter.height + 2f), subTxt, barTextStyle, barTextShadowStyle);
        }

        // Bottom strip: Pixel Star & Ruby Life Heart
        float rowY = r.y + 84f;
        GUI.DrawTexture(new Rect(r.x + 14f, rowY + 1f, 19f, 19f), texIconStar);
        GUI.Label(new Rect(r.x + 37f, rowY, 130f, 22f), $"{stars} / 100", statGoldStyle);

        GUI.DrawTexture(new Rect(r.x + 184f, rowY + 2f, 18f, 17f), texIconHeart);
        GUI.Label(new Rect(r.x + 206f, rowY, 124f, 22f), $"VIDAS ×{lives}", statRedStyle);
    }

    public static void DrawForgedTimerCrest(Rect r, string phaseTitle, string subLine, float progressFrac, bool urgent)
    {
        EnsureInit();
        GUI.Box(r, "", plateStyle);
        DrawShadowLabel(new Rect(r.x + 10f, r.y + 6f, r.width - 20f, 22f), phaseTitle, zoneTitleStyle, nameShadowStyle);
        GUI.DrawTexture(new Rect(r.x + 32f, r.y + 29f, r.width - 64f, 1f), texGoldTrim);
        GUI.Label(new Rect(r.x + 10f, r.y + 32f, r.width - 20f, 20f), subLine, zoneSubStyle);

        // Sculpted golden/crimson countdown or wave progress gauge
        Rect barOuter = new Rect(r.x + 22f, r.y + 54f, r.width - 44f, 13f);
        GUI.DrawTexture(barOuter, texBarTrack);
        Rect barInner = new Rect(barOuter.x + 2f, barOuter.y + 2f, barOuter.width - 4f, barOuter.height - 4f);
        GUI.DrawTexture(barInner, texArmorEmpty);
        float f = Mathf.Clamp01(progressFrac);
        if (f > 0.001f)
            GUI.DrawTexture(new Rect(barInner.x, barInner.y, barInner.width * f, barInner.height), urgent ? texHpLow : texArcaneFire);
    }

    public static void DrawLiftBanner(Rect r, string title, string sub, float frac, bool isActiveCarry)
    {
        EnsureInit();
        // Subtle dark-fantasy obsidian plate (not overly bright) with forged bronze rim + arcane countdown bar
        GUI.Box(r, "", isActiveCarry ? plateStyle : subPlateStyle);
        DrawShadowLabel(new Rect(r.x + 8f, r.y + 4f, r.width - 16f, 18f), title, zoneSubStyle, barTextShadowStyle);
        GUI.Label(new Rect(r.x + 8f, r.y + 21f, r.width - 16f, 15f), sub, statMutedStyle);

        Rect barOuter = new Rect(r.x + 12f, r.yMax - 13f, r.width - 24f, 8f);
        GUI.DrawTexture(barOuter, texBarTrack);
        Rect barInner = new Rect(barOuter.x + 1f, barOuter.y + 1f, barOuter.width - 2f, barOuter.height - 2f);
        GUI.DrawTexture(barInner, texArmorEmpty);
        float f = Mathf.Clamp01(frac);
        if (f > 0.001f)
            GUI.DrawTexture(new Rect(barInner.x, barInner.y, barInner.width * f, barInner.height), isActiveCarry ? texArcaneWard : texArmorFill);
    }

    static void DrawOffscreenPartnerIndicator(VillageGame game)
    {
        if (!game || !game.view || !game.warrior || !game.mage) return;
        VillageHero myHero = game.ActiveHero;
        VillageHero partner = myHero == game.warrior ? game.mage : game.warrior;
        if (!partner) return;

        Vector3 vp = game.view.WorldToViewportPoint(partner.transform.position + Vector3.up * 0.9f);
        bool behind = vp.z < 0f;
        if (behind) { vp.x = 1f - vp.x; vp.y = 1f - vp.y; }

        bool offscreen = behind || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f;
        if (!offscreen) return;

        // Mario Bros. Wii edge-pinned partner medallion with directional arrow & distance!
        const float boxW = 76f;
        const float boxH = 84f;
        float sx = Mathf.Clamp(vp.x * 1280f - boxW * 0.5f, 16f, 1280f - boxW - 16f);
        float sy = Mathf.Clamp((1f - vp.y) * 720f - boxH * 0.5f, 200f, 575f);

        Rect card = new Rect(sx, sy, boxW, boxH);
        GUI.Box(card, "", plateStyle);

        // Hero crest medallion inside bubble
        GUI.DrawTexture(new Rect(card.x + 12f, card.y + 8f, 52f, 52f), partner.isMage ? texCrestMage : texCrestWarrior);

        // Crisp golden directional arrow pointing toward partner
        string arrow = vp.x < 0.05f ? "◄" : vp.x > 0.95f ? "►" : vp.y > 0.95f ? "▲" : "▼";
        float distM = Mathf.Round(Vector3.Distance(myHero.transform.position, partner.transform.position));
        string distLabel = partner.IsDown ? $"{arrow} CAÍDO" : $"{arrow} {distM:F0}m";
        DrawShadowLabel(new Rect(card.x + 2f, card.y + 60f, card.width - 4f, 20f), distLabel, barTextStyle, barTextShadowStyle);
    }

    public static void DrawForgedBossBar(Rect r, string bossTitle, int hp, int maxHp, float lagHpValue)
    {
        EnsureInit();
        GUI.Box(r, "", plateStyle);
        bool compact = r.height <= 46f;
        int prevSz = zoneTitleStyle.fontSize;
        zoneTitleStyle.fontSize = compact ? 12 : 15;
        zoneTitleShadowStyle.fontSize = zoneTitleStyle.fontSize;
        DrawShadowLabel(new Rect(r.x + 10f, r.y + (compact ? 3f : 5f), r.width - 20f, compact ? 17f : 22f), bossTitle, zoneTitleStyle, zoneTitleShadowStyle);
        zoneTitleStyle.fontSize = prevSz;
        zoneTitleShadowStyle.fontSize = prevSz;

        float barY = r.y + (compact ? 21f : 29f);
        float barH = Mathf.Max(14f, r.yMax - barY - (compact ? 5f : 7f));
        Rect barOuter = new Rect(r.x + 12f, barY, r.width - 24f, barH);
        GUI.DrawTexture(barOuter, texBarTrack);
        Rect barInner = new Rect(barOuter.x + 2f, barOuter.y + 2f, barOuter.width - 4f, barOuter.height - 4f);

        float denom = Mathf.Max(1f, maxHp);
        float hpFrac = Mathf.Clamp01(hp / denom);
        float lagFrac = Mathf.Clamp01(lagHpValue / denom);

        if (lagFrac > hpFrac + 0.005f)
            GUI.DrawTexture(new Rect(barInner.x, barInner.y, barInner.width * lagFrac, barInner.height), texHpLag);
        if (hpFrac > 0.001f)
            GUI.DrawTexture(new Rect(barInner.x, barInner.y, barInner.width * hpFrac, barInner.height), hpFrac < 0.35f ? texHpLow : texHpFill);

        GUI.color = new Color(0.12f, 0.05f, 0.04f, 0.55f);
        for (int s = 1; s <= 3; s++)
            GUI.DrawTexture(new Rect(barInner.x + barInner.width * (s * 0.25f), barInner.y, 1.5f, barInner.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        DrawShadowLabel(barOuter, $"{hp} / {maxHp}", barTextStyle, barTextShadowStyle);
    }

    public static void Draw(VillageGame game, string sectionLabel, bool isOnline, System.Action onSwitchHero, System.Action onRestartPair, System.Action onAdvanceNow)
    {
        EnsureInit();
        BattleUIStyles.LockSkinLabels();

        // Advance smooth God-of-War HP trail once per frame (not multiple times per IMGUI event!)
        if (Time.time > lastLagTime + 0.0001f)
        {
            float dt = Mathf.Min(0.05f, Time.time - lastLagTime);
            lastLagTime = Time.time;
            UpdateLag(0, game.warrior ? game.warrior.health : 0, dt);
            UpdateLag(1, game.mage ? game.mage.health : 0, dt);
        }

        // 1. Forged Hero Unit Plates — in Online Co-op each player sees ONLY their own hero UI (respecting HostHeroSlot swap!)
        bool localIsMageOnline = isOnline && ((VillageOnline.Instance && VillageOnline.Instance.Connected)
            ? VillageOnline.Instance.LocalHeroIndex == 1
            : (Kingdoms.Menu.BattleMatchConfig.LaunchedFromMenu && Kingdoms.Menu.BattleMatchConfig.LocalHeroSlot == 1));
        bool showWarrior = !isOnline || !localIsMageOnline;
        bool showMage = !isOnline || localIsMageOnline;

        if (game.warrior && showWarrior) DrawHeroPlate(new Rect(14f, 14f, 344f, 114f), game.warrior, "GUERRERO", 0, crestOnRight: false);
        if (game.mage && showMage)       DrawHeroPlate(new Rect(922f, 14f, 344f, 114f), game.mage, "MAGO", 1, crestOnRight: true);

        // 2. Mage Live-Shader Elemental Enchantment Orbs Rack (Right below Mago plate!)
        if (game.mage && showMage) VillageMageHUD.Draw(game.mage);

        // 3. Cooperative Lift indicator + Mario Bros. Wii off-screen partner bubble!
        game.Lift.Draw();
        DrawOffscreenPartnerIndicator(game);

        // 5. Top-center Forged Zone Crest (cleanly below Esc Pause pill at y=4..28!)
        bool showLocalSwitch = !isOnline;
        float zH = showLocalSwitch ? 80f : (game.runeCharge > 0 && !game.gateOpen ? 76f : 56f);
        Rect zoneBox = new Rect(468f, 32f, 344f, zH);
        GUI.Box(zoneBox, "", subPlateStyle);
        GUI.Label(new Rect(zoneBox.x + 10f, zoneBox.y + 5f, zoneBox.width - 20f, 22f), sectionLabel.ToUpperInvariant(), zoneTitleStyle);
        GUI.DrawTexture(new Rect(zoneBox.x + 36f, zoneBox.y + 28f, zoneBox.width - 72f, 1f), texGoldTrim);

        if (isOnline)
        {
            string heroRole = localIsMageOnline ? "Mago" : "Guerrero";
            string netRole = VillageOnline.Instance && VillageOnline.Instance.IsHost ? "Anfitrión" : "Invitado";
            GUI.Label(new Rect(zoneBox.x + 10f, zoneBox.y + 32f, zoneBox.width - 20f, 19f), $"ONLINE · {heroRole} ({netRole})", zoneSubStyle);
            if (game.runeCharge > 0 && !game.gateOpen)
                GUI.Label(new Rect(zoneBox.x + 10f, zoneBox.y + 52f, zoneBox.width - 20f, 18f), $"Sello rúnico: {Mathf.RoundToInt(game.runeCharge / 3f * 100f)}%", statGoldStyle);
        }
        else
        {
            GUI.Label(new Rect(zoneBox.x + 10f, zoneBox.y + 30f, zoneBox.width - 20f, 18f),
                game.active == 0 ? "Controlando: GUERRERO (Tab cambia)" : "Controlando: MAGO (Tab cambia)", zoneSubStyle);
            bool prevEn = GUI.enabled;
            var other = game.active == 0 ? game.mage : game.warrior;
            GUI.enabled = prevEn && other && !other.IsDown;
            if (GUI.Button(new Rect(zoneBox.x + 62f, zoneBox.y + 50f, zoneBox.width - 124f, 24f),
                game.active == 0 ? "Cambiar al Mago" : "Cambiar al Guerrero", smallBtnStyle))
                onSwitchHero?.Invoke();
            GUI.enabled = prevEn;
        }

        // 6. Pulsing [T] Revive Callout when a hero is down with extra lives remaining (or Team Defeat retry button)
        if (game.BothDown)
        {
            if (VillageOnline.CanSimulate)
            {
                if (GUI.Button(new Rect(420f, 326f, 440f, 52f), "REINICIAR NIVEL COMPLETO (R)", smallBtnStyle))
                    onRestartPair?.Invoke();
            }
            else
            {
                GUI.Box(new Rect(370f, 326f, 540f, 48f), "", plateStyle);
                GUI.Label(new Rect(382f, 338f, 516f, 24f), "AMBOS CAÍDOS · Esperando al anfitrión para reiniciar (R)", noticeStyle);
            }
        }
        else if (!game.completed)
        {
            if (isOnline)
            {
                VillageHero mine = localIsMageOnline ? game.mage : game.warrior;
                if (mine && mine.IsDown && mine.extraLives > 0)
                    Kingdoms.Menu.BattleRevivePromptUI.Draw("T", mine.extraLives, onRightSide: mine.isMage);
            }
            else
            {
                if (game.warrior && game.warrior.IsDown && game.warrior.extraLives > 0)
                    Kingdoms.Menu.BattleRevivePromptUI.Draw("T", game.warrior.extraLives, onRightSide: false);
                else if (game.mage && game.mage.IsDown && game.mage.extraLives > 0)
                    Kingdoms.Menu.BattleRevivePromptUI.Draw("Y", game.mage.extraLives, onRightSide: true);
            }
        }
    }

    static void UpdateLag(int slot, int currentHp, float dt)
    {
        if (currentHp > lagHp[slot]) lagHp[slot] = currentHp;
        else if (lagHp[slot] > currentHp) lagHp[slot] = Mathf.MoveTowards(lagHp[slot], currentHp, 52f * dt);
    }

    static void DrawHeroPlate(Rect r, VillageHero hero, string title, int lagSlot, bool crestOnRight)
    {
        GUI.Box(r, "", plateStyle);

        const float crestSize = 68f;
        float crestX = crestOnRight ? (r.xMax - crestSize - 10f) : (r.x + 10f);
        float crestY = r.y + 12f;
        GUI.DrawTexture(new Rect(crestX, crestY, crestSize, crestSize), hero.isMage ? texCrestMage : texCrestWarrior);

        float contentX = crestOnRight ? (r.x + 14f) : (r.x + 86f);
        float contentW = r.width - 100f;

        // Hero title + status badge
        string statusTag = hero.IsDown ? "  ·  CAÍDO"
            : hero.RecoveryRemaining > 0.25f ? $"  ·  ESC {Mathf.CeilToInt(hero.RecoveryRemaining)}s"
            : "";
        DrawShadowLabel(new Rect(contentX, r.y + 9f, contentW, 22f), title + statusTag, nameStyle, nameShadowStyle);

        // --- GOD OF WAR / WARCRAFT SCULPTED HEALTH BAR ---
        Rect hpOuter = new Rect(contentX, r.y + 33f, contentW, 23f);
        GUI.DrawTexture(hpOuter, texBarTrack);
        Rect hpInner = new Rect(hpOuter.x + 3f, hpOuter.y + 3f, hpOuter.width - 6f, hpOuter.height - 6f);

        float hpFrac = Mathf.Clamp01(hero.health / 100f);
        float lagFrac = Mathf.Clamp01(lagHp[lagSlot] / 100f);

        // Trailing golden-white damage flash chunk!
        if (lagFrac > hpFrac + 0.005f)
            GUI.DrawTexture(new Rect(hpInner.x, hpInner.y, hpInner.width * lagFrac, hpInner.height), texHpLag);

        // Main glossy crimson blood fill
        if (hpFrac > 0.001f)
        {
            bool lowHp = hero.health <= 25;
            Texture2D fill = lowHp && (Mathf.FloorToInt(Time.time * 6f) % 2 == 0) ? texHpLow : texHpFill;
            GUI.DrawTexture(new Rect(hpInner.x, hpInner.y, hpInner.width * hpFrac, hpInner.height), fill);
        }

        // Subtle medieval bronze 25% notch dividers across the HP bar
        GUI.color = new Color(0.12f, 0.06f, 0.04f, 0.55f);
        for (int s = 1; s <= 3; s++)
            GUI.DrawTexture(new Rect(hpInner.x + hpInner.width * (s * 0.25f), hpInner.y, 1.5f, hpInner.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        string hpTxt = hero.IsDown ? "DERRIBADO" : $"{hero.health} / 100";
        DrawShadowLabel(hpOuter, hpTxt, barTextStyle, barTextShadowStyle);

        // --- FORGED STEEL ARMOR BAR (Guerrero) OR ACTIVE ELEMENTAL CHARGE BAR (Mago) ---
        Rect subOuter = new Rect(contentX, r.y + 60f, contentW, 17f);
        GUI.DrawTexture(subOuter, texBarTrack);
        Rect subInner = new Rect(subOuter.x + 2f, subOuter.y + 2f, subOuter.width - 4f, subOuter.height - 4f);

        if (!hero.isMage)
        {
            float armFrac = hero.hasEquipment ? Mathf.Clamp01(hero.armor / 60f) : 0f;
            GUI.DrawTexture(subInner, texArmorEmpty);
            if (armFrac > 0.001f)
                GUI.DrawTexture(new Rect(subInner.x, subInner.y, subInner.width * armFrac, subInner.height), texArmorFill);
            // 3 plate dividers
            GUI.color = new Color(0.08f, 0.12f, 0.18f, 0.55f);
            for (int s = 1; s <= 2; s++)
                GUI.DrawTexture(new Rect(subInner.x + subInner.width * (s / 3f), subInner.y, 1.5f, subInner.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.DrawTexture(new Rect(subOuter.x + 4f, subOuter.y + 1f, 14f, 14f), texIconShield);
            string armTxt = hero.hasEquipment ? $"ARMADURA {hero.armor}/60" : "SIN ARMADURA · BUSCA COFRE";
            DrawShadowLabel(new Rect(subOuter.x + 14f, subOuter.y - 1f, subOuter.width - 14f, subOuter.height + 2f), armTxt, barTextStyle, barTextShadowStyle);
        }
        else
        {
            int sel = Mathf.Clamp(hero.selectedItem, 0, 2);
            float charge = hero.ItemCharge(sel);
            float maxC = VillageHero.ItemMaximum(sel);
            float frac = Mathf.Clamp01(charge / Mathf.Max(1f, maxC));
            Texture2D elemTex = sel == 0 ? texArcaneFire : sel == 1 ? texArcaneIce : texArcaneWard;
            GUI.DrawTexture(subInner, texArmorEmpty);
            if (frac > 0.001f)
                GUI.DrawTexture(new Rect(subInner.x, subInner.y, subInner.width * frac, subInner.height), elemTex);

            string elemName = VillageHero.ItemNames[sel].ToUpperInvariant();
            string subTxt = hero.itemActive ? $"{elemName} · ACTIVA" : elemName;
            DrawShadowLabel(new Rect(subOuter.x, subOuter.y - 1f, subOuter.width, subOuter.height + 2f), subTxt, barTextStyle, barTextShadowStyle);
        }

        // --- BOTTOM INLAID STRIP: PIXEL STAR CREST & RUBY LIFE HEART ---
        float rowY = r.y + 84f;
        GUI.DrawTexture(new Rect(r.x + 14f, rowY + 1f, 19f, 19f), texIconStar);
        GUI.Label(new Rect(r.x + 37f, rowY, 130f, 22f), $"{hero.stars} / 100", statGoldStyle);

        GUI.DrawTexture(new Rect(r.x + 184f, rowY + 2f, 18f, 17f), texIconHeart);
        GUI.Label(new Rect(r.x + 206f, rowY, 124f, 22f), $"VIDAS ×{hero.extraLives}", statRedStyle);
    }

    static void DrawShadowLabel(Rect r, string text, GUIStyle main, GUIStyle shadow)
    {
        GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, shadow);
        GUI.Label(r, text, main);
    }

    // ---------------- PROCEDURAL PIXEL & FORGED MEDIEVAL TEXTURE ART ----------------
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

    static Texture2D MakeSolidTex(Color c)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 2; y++) for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
        t.Apply();
        return t;
    }

    static Texture2D MakeForgedPlate(int w, int h, Color fill, Color goldOuter, Color bronzeInner, bool cornerRivets)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                int d = Mathf.Min(dx, dy);

                Color c;
                if (dx == 0 && dy == 0) c = Color.clear; // notched medieval corners!
                else if (d == 0) c = new Color(0.14f, 0.08f, 0.03f, 0.98f);
                else if (d <= 2)
                {
                    float sheen = 0.78f + 0.25f * ((float)y / h);
                    c = new Color(goldOuter.r * sheen, goldOuter.g * sheen, goldOuter.b * sheen, goldOuter.a);
                }
                else if (d == 3) c = bronzeInner;
                else if (cornerRivets && dx >= 5 && dx <= 7 && dy >= 5 && dy <= 7) c = goldOuter;
                else
                {
                    float grad = 0.80f + 0.26f * ((float)y / h);
                    float stone = ((x ^ y) & 3) == 0 ? 0.96f : 1.0f;
                    c = new Color(fill.r * grad * stone, fill.g * grad * stone, fill.b * grad * stone, fill.a);
                }
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D MakeBarTroughTex(int w, int h, Color bg, Color border)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                int d = Mathf.Min(dx, dy);
                Color c;
                if (d == 0) c = new Color(0.12f, 0.07f, 0.03f, 0.98f);
                else if (d == 1) c = border;
                else if (d == 2) c = new Color(0.02f, 0.01f, 0.02f, 0.98f);
                else c = bg;
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D MakeBeveledBarTex(int w, int h, Color topHighlight, Color midColor, Color bottomShade)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            Color c = v > 0.72f ? Color.Lerp(midColor, topHighlight, (v - 0.72f) / 0.28f)
                    : v > 0.30f ? midColor
                    : Color.Lerp(bottomShade, midColor, v / 0.30f);
            for (int x = 0; x < w; x++) t.SetPixel(x, y, c);
        }
        t.Apply();
        return t;
    }

    // Pixel-crisp 64x64 circular medieval hero medallion (Sword+Shield for Guerrero, Runic Staff+Gem for Mago)
    static Texture2D MakeHeroCrest(bool isMage)
    {
        const int sz = 64;
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
        Color bgInner = isMage ? new Color(0.14f, 0.08f, 0.26f, 1f) : new Color(0.10f, 0.14f, 0.28f, 1f);
        Color bgOuter = isMage ? new Color(0.05f, 0.03f, 0.12f, 1f) : new Color(0.04f, 0.05f, 0.11f, 1f);
        Color rimGold = new Color(0.95f, 0.74f, 0.26f, 1f);
        Color rimDark = new Color(0.30f, 0.18f, 0.07f, 1f);

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x - 31.5f) / 31.5f;
                float ny = (y - 31.5f) / 31.5f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r > 1.0f) { t.SetPixel(x, y, Color.clear); continue; }

                Color c;
                if (r > 0.80f)
                {
                    float bevel = Mathf.Sin((r - 0.80f) / 0.20f * Mathf.PI);
                    float light = 0.65f + 0.35f * Mathf.Clamp01(ny * 0.6f + 0.5f);
                    c = Color.Lerp(rimDark, rimGold, bevel * light);
                    // 4 bronze corner rivets on the crest ring
                    float rv = Mathf.Min(
                        Mathf.Min(Vector2.Distance(new Vector2(nx, ny), new Vector2(0, 0.90f)), Vector2.Distance(new Vector2(nx, ny), new Vector2(0, -0.90f))),
                        Mathf.Min(Vector2.Distance(new Vector2(nx, ny), new Vector2(0.90f, 0)), Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.90f, 0))));
                    if (rv < 0.075f) c = new Color(1f, 0.92f, 0.56f, 1f);
                }
                else
                {
                    c = Color.Lerp(bgInner, bgOuter, Mathf.Clamp01(r / 0.80f));
                    if (!isMage)
                    {
                        // Sword diagonal blade + gold crossguard + heater shield
                        float diag = Mathf.Abs(nx - ny);
                        float along = (nx + ny) * 0.707f;
                        if (diag < 0.095f && along > -0.35f && along < 0.62f)
                            c = Color.Lerp(new Color(0.65f, 0.74f, 0.86f), Color.white, 1f - diag / 0.095f);
                        float guardD = Mathf.Abs(nx + ny + 0.42f);
                        if (guardD < 0.08f && Mathf.Abs(nx - ny) < 0.32f)
                            c = rimGold;
                        // Heater shield overlapping right-center
                        bool inShield = nx > -0.30f && nx < 0.30f && ny > -0.44f && ny < 0.32f
                            && (ny > -0.05f || Mathf.Abs(nx) < (ny + 0.48f) * 0.72f);
                        if (inShield)
                        {
                            bool border = Mathf.Abs(nx) > 0.23f || ny > 0.25f || (ny <= -0.05f && Mathf.Abs(nx) > (ny + 0.48f) * 0.56f);
                            bool cross = Mathf.Abs(nx) < 0.06f || Mathf.Abs(ny - 0.03f) < 0.06f;
                            c = border ? rimGold : cross ? new Color(0.92f, 0.74f, 0.24f) : new Color(0.16f, 0.34f, 0.68f);
                        }
                    }
                    else
                    {
                        // Mage wooden runic staff + radiant emerald-violet star crystal
                        if (Mathf.Abs(nx + ny * 0.22f) < 0.075f && ny < 0.22f && ny > -0.62f)
                            c = Color.Lerp(new Color(0.36f, 0.22f, 0.10f), new Color(0.62f, 0.40f, 0.18f), 0.5f + nx * 4f);
                        // Crystal diamond at top of staff (0, 0.32)
                        float cx = nx, cy = ny - 0.28f;
                        float manhattan = Mathf.Abs(cx) * 1.15f + Mathf.Abs(cy) * 0.82f;
                        float glow = Mathf.Exp(-(cx * cx + cy * cy) * 9.5f);
                        c += new Color(0.24f, 0.82f, 0.92f) * glow * 0.65f;
                        if (manhattan < 0.26f)
                            c = Color.Lerp(new Color(0.22f, 0.96f, 0.78f), new Color(0.94f, 0.98f, 1.0f), 1f - manhattan / 0.26f);
                        // Orbiting violet arcane arc
                        float ringD = Mathf.Abs(Mathf.Sqrt(cx * cx + cy * cy) - 0.34f);
                        if (ringD < 0.035f) c = Color.Lerp(c, new Color(0.84f, 0.48f, 1.0f), 0.85f);
                    }
                }
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D MakePixelStar()
    {
        const int sz = 18;
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x - 8.5f) / 8.5f;
                float ny = (y - 8.5f) / 8.5f;
                float ang = Mathf.Atan2(ny, nx);
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float starR = 0.54f + 0.42f * Mathf.Cos(ang * 5f - Mathf.PI * 0.5f);
                if (r <= starR)
                    t.SetPixel(x, y, r > starR - 0.14f ? new Color(0.55f, 0.32f, 0.04f) : Color.Lerp(new Color(1f, 0.96f, 0.58f), new Color(0.96f, 0.68f, 0.10f), r / starR));
                else t.SetPixel(x, y, Color.clear);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D MakePixelHeart()
    {
        const int sz = 18;
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x - 8.5f) / 7.4f;
                float ny = (y - 8.0f) / 7.4f;
                float v = Mathf.Pow(nx * nx + ny * ny - 0.85f, 3f) - nx * nx * ny * ny * ny * 1.45f;
                if (v <= 0f)
                {
                    bool shine = nx < -0.15f && ny > 0.15f && v > -0.35f;
                    t.SetPixel(x, y, shine ? new Color(1f, 0.74f, 0.72f) : Color.Lerp(new Color(0.98f, 0.22f, 0.24f), new Color(0.58f, 0.04f, 0.08f), Mathf.Clamp01(-ny * 0.5f + 0.45f)));
                }
                else t.SetPixel(x, y, Color.clear);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D MakePixelShield()
    {
        const int sz = 16;
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x - 7.5f) / 7.5f;
                float ny = (y - 7.5f) / 7.5f;
                bool inside = Mathf.Abs(nx) < 0.76f && ny < 0.82f && ny > -0.88f && (ny > -0.05f || Mathf.Abs(nx) < (ny + 0.92f) * 0.88f);
                if (!inside) { t.SetPixel(x, y, Color.clear); continue; }
                bool rim = Mathf.Abs(nx) > 0.58f || ny > 0.62f || (ny <= -0.05f && Mathf.Abs(nx) > (ny + 0.92f) * 0.68f);
                t.SetPixel(x, y, rim ? new Color(0.92f, 0.74f, 0.26f) : new Color(0.58f, 0.78f, 0.98f));
            }
        }
        t.Apply();
        return t;
    }
}
