using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

public class VillageGame : MonoBehaviour
{
    public VillageHero warrior, mage;
    public Camera view;
    public Transform gate, liftSeal;
    public VillageLift Lift { get; private set; }
    public VillageFinalFortress FinalFortress { get; private set; }
    public float checkpoint = 2;
    public bool gateOpen, completed;
    public float runeCharge;
    public int active;
    public bool reviewPanel;
    public string notice = "Busca cofres: ábrelos con espada o disparos";
    readonly string[] names = { "Llegada", "Huertos", "Tejados", "Arroyo", "Plaza", "Molino", "Bosque", "Puerta interior", "Camino real", "Patio de la torre" };
    public bool BothDown => warrior.IsDown && mage.IsDown;
    public VillageHero ActiveHero => active == 0 ? warrior : mage;
    VillageHero OtherHero => active == 0 ? mage : warrior;

    const float FinishPortalX = 233.2f;
    Transform finishPortalRing;
    Transform finishPortalInner;
    float nextLevelCountdown = -1f;
    bool nextLevelRequested;
    Vector3 warriorStartPos, mageStartPos;
    public int ResetCount { get; private set; }

    void SwitchLocalHero()
    {
        if (!VillageOnline.Instance && !OtherHero.IsDown) active = 1 - active;
    }

    void Awake()
    {
        Lift = gameObject.AddComponent<VillageLift>();
        Lift.Initialize(this);
    }

    void Start()
    {
        warrior.game = this; mage.game = this;
        warrior.extraLives = VillageHero.InitialExtraLives;
        mage.extraLives = VillageHero.InitialExtraLives;
        warriorStartPos = warrior.transform.position;
        mageStartPos = mage.transform.position;
        Physics.IgnoreCollision(warrior.GetComponent<CharacterController>(), mage.GetComponent<CharacterController>(), true);
        if (BattleMatchConfig.LaunchedFromMenu && !BattleMatchConfig.IsOnline)
            active = Mathf.Clamp(BattleMatchConfig.LocalHeroSlot, 0, 1);
        EnsureFinishPortal();
        FinalFortress = VillageFinalFortress.Ensure(this);
        FixFallenMountains();
        VillageIntroDialogue.TryStart(this);
    }

    static void FixFallenMountains()
    {
        // Blender-exported Mountain1/2/3 stand upright when local +Z points along world +Y (-90° X).
        // If a scene override wiped X=-90° back to 0°, stand the fallen mountain upright cleanly!
        foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
        {
            if (!mf || !mf.sharedMesh) continue;
            string n = mf.gameObject.name;
            string mn = mf.sharedMesh.name;
            bool isMountain = n.StartsWith("Mountain", System.StringComparison.OrdinalIgnoreCase)
                           || mn.StartsWith("Mountain", System.StringComparison.OrdinalIgnoreCase);
            if (!isMountain) continue;

            var t = mf.transform;
            if (Mathf.Abs(Vector3.Dot(t.forward, Vector3.up)) < 0.5f && Mathf.Abs(Vector3.Dot(t.up, Vector3.up)) > 0.65f)
            {
                float yaw = t.localEulerAngles.y;
                t.localRotation = Quaternion.Euler(-90f, yaw, 0f);
            }
        }
    }

    void EnsureFinishPortal()
    {
        if (GameObject.Find("Portal Final Nivel 1")) return;
        Vector3 ground = SafeSpawn(FinishPortalX, 14f);
        float baseY = ground.y - 1.25f;

        var root = new GameObject("Portal Final Nivel 1");
        root.transform.position = new Vector3(FinishPortalX, baseY, 0f);

        var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        var stoneMat = new Material(urpLit);
        stoneMat.SetColor("_BaseColor", new Color(0.24f, 0.25f, 0.30f));
        stoneMat.SetFloat("_Metallic", 0.35f);
        stoneMat.SetFloat("_Smoothness", 0.35f);

        var goldMat = new Material(urpLit);
        goldMat.SetColor("_BaseColor", new Color(0.95f, 0.78f, 0.26f));
        goldMat.SetFloat("_Metallic", 0.80f);
        goldMat.SetFloat("_Smoothness", 0.72f);
        goldMat.EnableKeyword("_EMISSION");
        goldMat.SetColor("_EmissionColor", new Color(0.55f, 0.42f, 0.08f));

        var portalMat = Resources.Load<Material>("VFX/PortalBeacon");
        if (!portalMat)
        {
            var glowSh = Shader.Find("BattleInKingdoms/Projectile Glow") ?? urpLit;
            portalMat = new Material(glowSh);
            portalMat.SetColor("_BaseColor", new Color(0.22f, 1.0f, 0.68f, 1f));
        }

        // Base plinth
        var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plinth.name = "Base Portal";
        Destroy(plinth.GetComponent<Collider>());
        plinth.transform.SetParent(root.transform, false);
        plinth.transform.localPosition = new Vector3(0f, 0.12f, 0.35f);
        plinth.transform.localScale = new Vector3(3.6f, 0.24f, 1.8f);
        plinth.GetComponent<Renderer>().sharedMaterial = stoneMat;

        // Twin stone-gold columns
        foreach (float side in new[] { -1.35f, 1.35f })
        {
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = side < 0 ? "Columna Izq" : "Columna Der";
            Destroy(pillar.GetComponent<Collider>());
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = new Vector3(side, 2.2f, 0.5f);
            pillar.transform.localScale = new Vector3(0.42f, 4.2f, 0.55f);
            pillar.GetComponent<Renderer>().sharedMaterial = stoneMat;

            var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "Orbe Dorado";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(side, 4.45f, 0.5f);
            cap.transform.localScale = Vector3.one * 0.55f;
            cap.GetComponent<Renderer>().sharedMaterial = goldMat;
        }

        // Top lintel arch
        var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lintel.name = "Arco Superior";
        Destroy(lintel.GetComponent<Collider>());
        lintel.transform.SetParent(root.transform, false);
        lintel.transform.localPosition = new Vector3(0f, 4.35f, 0.5f);
        lintel.transform.localScale = new Vector3(3.3f, 0.42f, 0.65f);
        lintel.GetComponent<Renderer>().sharedMaterial = goldMat;

        // Rotating outer portal rune ring (8 glowing segments)
        var ringHolder = new GameObject("Anillo Portal").transform;
        ringHolder.SetParent(root.transform, false);
        ringHolder.localPosition = new Vector3(0f, 2.2f, 0.45f);
        for (int i = 0; i < 12; i++)
        {
            float ang = i * Mathf.PI * 2f / 12f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(seg.GetComponent<Collider>());
            seg.transform.SetParent(ringHolder, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * 1.15f, Mathf.Sin(ang) * 1.55f, 0f);
            seg.transform.localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg);
            seg.transform.localScale = new Vector3(0.18f, 0.46f, 0.14f);
            seg.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? portalMat : goldMat;
        }
        finishPortalRing = ringHolder;

        // Pulsing inner core diamond
        var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        core.name = "Nucleo Portal";
        Destroy(core.GetComponent<Collider>());
        core.transform.SetParent(root.transform, false);
        core.transform.localPosition = new Vector3(0f, 2.2f, 0.52f);
        core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        core.transform.localScale = new Vector3(0.75f, 0.75f, 0.75f);
        core.GetComponent<Renderer>().sharedMaterial = portalMat;
        finishPortalInner = core.transform;

        // Point light beacon so the exit shines clearly against the dusk courtyard
        var lightGo = new GameObject("Luz Portal Final");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.4f, -0.8f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.32f, 1f, 0.72f);
        light.intensity = 10f;
        light.range = 14f;
    }
    void Update()
    {
        var keyboard = Keyboard.current;
        if(keyboard!=null&&keyboard.f1Key.wasPressedThisFrame)reviewPanel=!reviewPanel;
        if (keyboard != null && !VillageOnline.Instance)
        {
            if (keyboard.tabKey.wasPressedThisFrame) SwitchLocalHero();
            if (BothDown && keyboard.rKey.wasPressedThisFrame) RestartPair();
            bool skill = keyboard.gKey.wasPressedThisFrame;
            var aim = new Vector2(
                ((keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) ? 1 : 0) - ((keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) ? 1 : 0),
                ((keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) ? 1 : 0) - ((keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) ? 1 : 0));
            bool wPress = skill && (active == 0 || (!Lift.Carrying && Lift.Requester == 2));
            bool mPress = skill && (active == 1 || (!Lift.Carrying && Lift.Requester == 1));
            Lift.Tick(Time.deltaTime, wPress, mPress, aim);
        }
        if(VillageOnline.Instance && VillageOnline.Instance.Connected)active=VillageOnline.Instance.IsHost?0:1;
        var tracked = ActiveHero;
        if (tracked.IsDown && !BothDown) { active = 1 - active; tracked = ActiveHero; }
        float ahead = tracked.IsDown ? 0 : tracked.Facing * 1.7f;
        bool river=tracked.transform.position.x>67&&tracked.transform.position.x<106;
        var target = new Vector3(Mathf.Clamp(tracked.transform.position.x + ahead, 11.5f, 226.5f), river?5.8f:Mathf.Max(5.8f, tracked.transform.position.y + 2.8f), river?-26:-22);
        if (tracked.transform.position.x >= 167 && tracked.transform.position.x < 193)
            target = new Vector3(target.x, Mathf.Max(6.4f, target.y), -26);
        if (Lift.Carrying)
        {
            var center = (warrior.transform.position + mage.transform.position) * .5f;
            target = new Vector3(Mathf.Clamp(center.x, 11.5f, 226.5f), Mathf.Max(5.8f, center.y + 2.4f), -26);
        }
        view.transform.position = Vector3.Lerp(view.transform.position, target, 1 - Mathf.Exp(-5 * Time.deltaTime));

        if (finishPortalRing) finishPortalRing.Rotate(0f, 0f, 65f * Time.deltaTime);
        if (finishPortalInner)
        {
            finishPortalInner.Rotate(42f * Time.deltaTime, 90f * Time.deltaTime, 30f * Time.deltaTime);
            float pulse = 0.72f + Mathf.Sin(Time.time * 4.2f) * 0.14f;
            finishPortalInner.localScale = new Vector3(pulse, pulse, pulse);
        }

        // Handle Level 1 -> Level 2 transition on BOTH local, Host, and Online Client!
        bool isSmoke = VillageOnline.Instance && VillageOnline.Instance.Smoke;
        if (completed && !isSmoke)
        {
            if (nextLevelCountdown < 0f) nextLevelCountdown = 3.5f;
            nextLevelCountdown = Mathf.Max(0f, nextLevelCountdown - Time.deltaTime);
            notice = $"¡NIVEL 1 COMPLETADO! Pasando al Nivel 2 en {Mathf.CeilToInt(Mathf.Max(0.1f, nextLevelCountdown))} s...";
            bool isOnline = (VillageOnline.Instance && (VillageOnline.Instance.Connected || VillageOnline.Instance.IsHost))
                || (BattleMatchConfig.LaunchedFromMenu && BattleMatchConfig.IsOnline);
            bool isHost = !isOnline || (VillageOnline.Instance ? VillageOnline.Instance.IsHost : BattleMatchConfig.IsHost);
            float triggerAt = (isOnline && isHost) ? 0.35f : 0f;
            if (nextLevelCountdown <= triggerAt && !nextLevelRequested)
            {
                nextLevelRequested = true;
                string roomCode = VillageOnline.Instance && !string.IsNullOrWhiteSpace(VillageOnline.Instance.RoomName)
                    ? VillageOnline.Instance.RoomName : BattleMatchConfig.RoomCode;
                BattleCampaignFlow.AdvanceToLevel(BattleLevelId.Level2_Survival, isOnline, isHost, roomCode);
            }
        }

        if(!VillageOnline.CanSimulate)return;
        // Temporalmente desactivado: mantener ambas habilidades durante 3 segundos.
        // bool protect = !warrior.IsDown && warrior.blocking && Mathf.Abs(warrior.transform.position.x-132)<2.2f;
        // bool channel = !mage.IsDown && mage.casting && Mathf.Abs(mage.transform.position.x-137)<2.2f;
        // runeCharge=Mathf.Clamp(runeCharge+(protect&&channel?Time.deltaTime:-Time.deltaTime*.5f),0,3);
        if(!gateOpen)
        {
            bool ready = liftSeal
                ? Lift.ReleasedFromLift && !mage.IsDown && StandingOnPad(warrior, liftSeal.position.x, liftSeal.position.y + .075f)
                : StandingOnPad(warrior, 132, .325f) && StandingOnPad(mage, 137, .325f);
            runeCharge = ready ? 3 : 0;
            if (ready)
            {
                gateOpen = true;
                BattleSoundManager.Play(BattleSfx.DoorOpen, 0.95f);
                var gateSwitch = liftSeal ? liftSeal.GetComponent<VillageGateSwitch>() : null;
                if (gateSwitch) gateSwitch.Activate(gate);
                else if (gate) gate.gameObject.SetActive(false);
                notice = liftSeal ? "Interruptor activado · puerta de la fortaleza abierta" : "Paso abierto: ambos en sus pisos de color";
            }
        }
        if (!completed)
        {
            // Require both heroes at the exit portal if both can play/revive;
            // if one partner is permanently dead (0 extra lives left), allow the surviving hero alone to finish!
            bool warriorCantRevive = warrior.IsDown && warrior.extraLives <= 0;
            bool mageCantRevive = mage.IsDown && mage.extraLives <= 0;
            bool warriorAtExit = !warrior.IsDown && warrior.transform.position.x > 230.5f;
            bool mageAtExit = !mage.IsDown && mage.transform.position.x > 230.5f;

            bool reachedPortal = VillageOnline.Instance && VillageOnline.Instance.Connected
                ? ((warriorAtExit || warriorCantRevive) && (mageAtExit || mageCantRevive) && (warriorAtExit || mageAtExit))
                : (!ActiveHero.IsDown && ActiveHero.transform.position.x > 230.5f);
            if (reachedPortal)
            {
                int remainingNearExit = CountEnemiesNearExit();
                if (FinalFortress && !FinalFortress.GateDestroyed)
                {
                    notice = "¡Destruye la puerta de la fortaleza de rocas para llegar al portal!";
                }
                else if (remainingNearExit > 0)
                {
                    notice = $"¡Derrota a los {remainingNearExit} enemigo{(remainingNearExit == 1 ? "" : "s")} de la fortaleza para activar el portal al Nivel 2!";
                }
                else
                {
                    completed = true;
                    nextLevelCountdown = 3.5f;
                    notice = "¡NIVEL 1 COMPLETADO! Pasando al Nivel 2 en 4 s...";
                }
            }
        }
    }
    static int CountEnemiesNearExit()
    {
        int count = 0;
        foreach (var e in FindObjectsByType<VillageEnemy>(FindObjectsInactive.Exclude))
        {
            if (e && e.gameObject.activeInHierarchy && e.health > 0 && e.transform.position.x >= 202f)
                count++;
        }
        return count;
    }

    static bool StandingOnPad(VillageHero hero, float x, float surface) =>
        !hero.IsDown && hero.Grounded && Mathf.Abs(hero.transform.position.x - x) < 1.3f
        && Mathf.Abs(hero.transform.position.y - 1 - surface) < .2f;
    public void OnDown(VillageHero hero)
    {
        Lift.Cancel();
        notice = BothDown ? "Ambos están derribados. R: reiniciar todo el nivel" : "Compañero derribado";
        if(hero.extraLives>0)notice+=" · "+(VillageOnline.Instance?"T":hero.isMage?"Y":"T")+": usar vida extra propia para revivir";
        if (!BothDown) active = hero.isMage ? 0 : 1;
        if (hero.transform.position.y < -7) hero.Teleport(SafeSpawnNear(hero.LastSafePosition));
    }
    public bool CollectHealth(VillageHero collector)
    {
        if (collector.IsDown) return false;
        // Health pickups ONLY heal the hero who picks them up (never revive a downed partner!).
        if (collector.health >= 100) return false;
        collector.health = Mathf.Min(100, collector.health + 30);
        notice = "Salud recuperada (+30 HP)";
        return true;
    }
    public void RestartPair()
    {
        if (!VillageOnline.CanSimulate || !BothDown) return;
        ResetCount++;
        checkpoint = 2f;
        gateOpen = false;
        runeCharge = 0f;
        completed = false;
        nextLevelCountdown = -1f;
        nextLevelRequested = false;
        Lift.Cancel();

        var gateSwitch = liftSeal ? liftSeal.GetComponent<VillageGateSwitch>() : null;
        if (gateSwitch) gateSwitch.ResetSwitch();
        else if (gate)
        {
            gate.gameObject.SetActive(true);
            foreach (var c in gate.GetComponentsInChildren<Collider>(true)) c.enabled = true;
        }

        if (FinalFortress) FinalFortress.ResetFortress();

        foreach (var bolt in FindObjectsByType<VillageBolt>(FindObjectsInactive.Include))
            if (bolt) Destroy(bolt.gameObject);
        foreach (var eBolt in FindObjectsByType<VillageEnemyBolt>(FindObjectsInactive.Include))
            if (eBolt) Destroy(eBolt.gameObject);

        foreach (var enemy in FindObjectsByType<VillageEnemy>(FindObjectsInactive.Include))
        {
            if (!enemy) continue;
            if (enemy.isSiegeSpawned) Destroy(enemy.gameObject);
            else enemy.ResetEnemy();
        }

        foreach (var chest in FindObjectsByType<VillageChest>(FindObjectsInactive.Include))
            if (chest) chest.ResetChest();
        foreach (var zone in FindObjectsByType<VillageZone>(FindObjectsInactive.Include))
        {
            if (!zone) continue;
            if (zone.spawnedByChest) Destroy(zone.gameObject);
            else zone.ResetPickup();
        }
        foreach (var star in FindObjectsByType<VillageStar>(FindObjectsInactive.Include))
            if (star) star.ApplyMask(0);

        warrior.ResetForLevelStart(warriorStartPos.sqrMagnitude > 0.01f ? warriorStartPos : SafeSpawn(2f));
        mage.ResetForLevelStart(mageStartPos.sqrMagnitude > 0.01f ? mageStartPos : SafeSpawn(4f));
        if (!VillageOnline.Instance) active = 0;
        notice = "Nivel reiniciado desde el inicio · enemigos, cofres y puertas restaurados";
    }
    public Vector3 SafeSpawnNear(Vector3 pos)
    {
        float fromY = pos.y + 2.2f;
        var hits = Physics.RaycastAll(new Vector3(pos.x, fromY, 0f), Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
            if (!hit.collider.GetComponentInParent<VillageHero>() && !hit.collider.GetComponentInParent<VillageEnemy>() && !hit.collider.GetComponentInParent<VillageChest>())
                return hit.point + Vector3.up * 1.25f;
        return SafeSpawn(pos.x, Mathf.Max(fromY + 2f, 15f));
    }
    public void JumpSection(int section)
    {
        if(VillageOnline.Instance)return;
        Lift.Cancel();
        float x = section * 24 + 1;
        float fromY = section == 7 ? 4 : 15;
        warrior.Teleport(SafeSpawn(x, fromY)); mage.Teleport(SafeSpawn(x + 2, fromY));
    }
    public Vector3 SafeSpawn(float x, float fromY = 15)
    {
        var hits = Physics.RaycastAll(new Vector3(x, fromY, 0), Vector3.down, 25, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
            if (!hit.collider.GetComponentInParent<VillageHero>() && !hit.collider.GetComponentInParent<VillageEnemy>() && !hit.collider.GetComponentInParent<VillageChest>())
                return hit.point + Vector3.up * 1.25f;
        return new Vector3(checkpoint, 2, 0);
    }
    void OnGUI()
    {
        if (VillageIntroDialogue.IsActive) return;
        BattleUIStyles.LockSkinLabels();
        var matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1280f, Screen.height / 720f, 1));
        GUI.skin.label.fontSize = 15; GUI.skin.button.fontSize = 14; GUI.color = Color.white;

        int section = Mathf.Clamp(Mathf.FloorToInt(ActiveHero.transform.position.x / 24), 0, names.Length - 1);
        string sectionLabel = (section + 1).ToString("00") + " · " + names[section];
        bool isOnline = VillageOnline.Instance != null;

        VillageFantasyHUD.Draw(
            this,
            sectionLabel,
            isOnline,
            SwitchLocalHero,
            RestartPair,
            () =>
            {
                nextLevelRequested = true;
                BattleCampaignFlow.AdvanceToLevel(BattleLevelId.Level2_Survival, false, true, BattleMatchConfig.RoomCode);
            });

        if (completed && !(VillageOnline.Instance && VillageOnline.Instance.Smoke))
        {
            bool onlineNow = VillageOnline.Instance && VillageOnline.Instance.Connected;
            System.Action continueNow = (!onlineNow && !nextLevelRequested)
                ? (System.Action)(() =>
                {
                    nextLevelRequested = true;
                    BattleCampaignFlow.AdvanceToLevel(BattleLevelId.Level2_Survival, false, true, BattleMatchConfig.RoomCode);
                })
                : null;
            BattleLevelTransitionUI.DrawLevelTransition(
                completedLevelNumber: 1,
                title: "¡NIVEL 1 COMPLETADO!",
                subtitle: "La Fortaleza del Pueblo del Roble ha caído.\n¡El Guerrero y el Mago avanzan hacia la defensa de la Plaza!",
                countdownSeconds: nextLevelCountdown,
                totalCountdownSeconds: 3.5f,
                isOnline: onlineNow,
                onContinueNow: continueNow,
                primaryBtnLabel: "IR AL NIVEL 2 AHORA →");
        }
        if (reviewPanel)
        {
            GUI.Box(new Rect(16, 548, 1248, 118), "", VillageFantasyHUD.PlateStyle);
            GUI.Label(new Rect(28, 558, 1224, 24), "Guerrero: A/D · Espacio/W salto · S agachar · L cubrir · L+W arriba · L+F atacar cubierto · T vida extra");
            GUI.Label(new Rect(28, 584, 1224, 24), "Mago: flechas (online A/D) · K/F disparo · S/abajo agachar · G burbuja · flechas dirigen · Q/E elegir · R magia especial · T vida extra online / Y local");
            for (int i = 0; i < names.Length; i++) if (GUI.Button(new Rect(28 + i * 123, 620, 118, 28), (i + 1).ToString("00") + " " + names[i])) JumpSection(i);
        }
        GUI.matrix = matrix;
    }
}

