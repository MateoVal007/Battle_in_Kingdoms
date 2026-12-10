using UnityEngine;

public sealed class VillageLift : MonoBehaviour
{
    const float RequestDuration = 10f;
    const float CarryDuration = 8.5f;
    const float MinimumResponseTime = .22f;
    const float AcceptRange = 5.5f;
    const float TetherRange = 7.2f;
    const float MaxVerticalLift = 5.4f;

    VillageGame game;
    GameObject bubble;
    LineRenderer tetherBeam;
    Vector2 velocity;
    float liftOff;
    public int Requester { get; private set; }
    public float RequestLeft { get; private set; }
    public float CarryLeft { get; private set; }
    public bool Carrying => CarryLeft > 0;
    public bool ReleasedFromLift { get; private set; }

    public void Initialize(VillageGame owner)
    {
        game = owner;
        bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bubble.name = "Burbuja de traslado";
        bubble.SetActive(false);
        Destroy(bubble.GetComponent<Collider>());
        bubble.transform.SetParent(game.warrior.transform, false);
        bubble.transform.localScale = new Vector3(2.05f, 2.65f, 2.05f);
        var renderer = bubble.GetComponent<Renderer>();
        var fallbackMat = game.mage.protectionMaterial ? game.mage.protectionMaterial : game.mage.GetComponent<Renderer>().sharedMaterial;
        renderer.sharedMaterial = VillageSpellVisual.GetProtectionShieldMaterial(fallbackMat);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var edge = new GameObject("Borde de la burbuja");
        edge.transform.SetParent(bubble.transform, false);
        var rim = edge.AddComponent<LineRenderer>();
        rim.useWorldSpace = false;
        rim.loop = true;
        rim.positionCount = 48;
        rim.widthMultiplier = .024f;
        rim.sharedMaterial = game.mage.GetComponent<Renderer>().sharedMaterial;
        for (int i = 0; i < rim.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2 / rim.positionCount;
            rim.SetPosition(i, new Vector3(Mathf.Cos(angle) * .5f, Mathf.Sin(angle) * .5f, -.24f));
        }

        // Glowing arcane tether connecting Mage -> Warrior bubble during cooperative lift!
        var beamGo = new GameObject("Enlace cooperativo G");
        beamGo.transform.SetParent(transform, false);
        tetherBeam = beamGo.AddComponent<LineRenderer>();
        tetherBeam.useWorldSpace = true;
        tetherBeam.positionCount = 14;
        tetherBeam.widthMultiplier = 0.11f;
        tetherBeam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var beamSh = Shader.Find("BattleInKingdoms/Projectile Glow") ?? Shader.Find("Sprites/Default");
        var beamMat = new Material(beamSh);
        if (beamMat.HasProperty("_BaseColor")) beamMat.SetColor("_BaseColor", new Color(0.42f, 0.88f, 1.0f, 0.92f));
        beamMat.color = new Color(0.42f, 0.88f, 1.0f, 0.92f);
        tetherBeam.sharedMaterial = beamMat;
        tetherBeam.enabled = false;
    }

    public void Cancel()
    {
        Requester = 0;
        RequestLeft = CarryLeft = 0;
        ReleasedFromLift = false;
        velocity = Vector2.zero;
        if (bubble) bubble.SetActive(false);
        if (tetherBeam) tetherBeam.enabled = false;
    }

    void UpdateVisualBeam()
    {
        if (!tetherBeam) return;
        bool active = Carrying && game && game.warrior && game.mage;
        tetherBeam.enabled = active;
        if (!active) return;

        Vector3 start = game.mage.transform.position + new Vector3(game.mage.Facing * 0.4f, 0.55f, -0.15f);
        Vector3 end = game.warrior.transform.position + new Vector3(0f, 0.1f, -0.15f);
        int n = tetherBeam.positionCount;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            Vector3 p = Vector3.Lerp(start, end, t);
            float wave = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(Time.time * 12f + t * 9f) * 0.14f;
            p.y += wave;
            tetherBeam.SetPosition(i, p);
        }
        if (bubble)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.04f;
            bubble.transform.localScale = new Vector3(2.05f * pulse, 2.65f * pulse, 2.05f * pulse);
        }
    }

    public void Tick(float dt, bool warriorPressed, bool magePressed, Vector2 direction)
    {
        if (game.warrior.IsDown || game.mage.IsDown)
        {
            Cancel();
            return;
        }

        if (Carrying)
        {
            CarryLeft = Mathf.Max(0, CarryLeft - dt);
            if (warriorPressed || magePressed || !Carrying)
            {
                CarryLeft = 0;
                ReleasedFromLift = true;
                bubble.SetActive(false);
                if (tetherBeam) tetherBeam.enabled = false;
                BattleSoundManager.Play(BattleSfx.ShieldDesactivation, 0.75f);
                game.notice = "Burbuja liberada";
                return;
            }

            // The mage anchors the spell. The passenger accelerates and brakes smoothly.
            Vector2 target = Vector2.Scale(Vector2.ClampMagnitude(direction, 1), new Vector2(4.3f, 3.7f));
            liftOff = Mathf.Max(0, liftOff - dt);
            if (liftOff > 0 && target.y >= 0) target.y = Mathf.Max(2.2f, target.y);
            velocity = Vector2.MoveTowards(velocity, target, 6.8f * dt);
            Vector2 offset = game.warrior.transform.position - game.mage.transform.position;
            Vector2 step = velocity * dt;
            if ((offset + step).sqrMagnitude > TetherRange * TetherRange
                && Vector2.Dot(step, offset) > 0)
                step = Vector2.ClampMagnitude(offset + step, TetherRange) - offset;
            // Cap maximum vertical lift above the Mage so Warrior reaches high seals/ledges without flying onto cave roofs!
            if (offset.y + step.y > MaxVerticalLift && step.y > 0f)
            {
                step.y = Mathf.Max(0f, MaxVerticalLift - offset.y);
                if (velocity.y > 0f) velocity.y = 0f;
            }
            var collisions = game.warrior.MoveInLift(step);
            if ((collisions & CollisionFlags.Sides) != 0) velocity.x = 0;
            if ((collisions & (CollisionFlags.Above | CollisionFlags.Below)) != 0) velocity.y = 0;
            UpdateVisualBeam();
            return;
        }

        UpdateVisualBeam();
        RequestLeft = Mathf.Max(0, RequestLeft - dt);
        if (RequestLeft == 0) Requester = 0;
        // Only a new press by the other player can accept an existing request.
        if (warriorPressed == magePressed) return;
        int sender = warriorPressed ? 1 : 2;
        if (Requester == 0)
        {
            Requester = sender;
            RequestLeft = RequestDuration;
            return;
        }
        if (Requester == sender || RequestLeft > RequestDuration - MinimumResponseTime) return;
        Vector3 separation = game.warrior.transform.position - game.mage.transform.position;
        if (separation.sqrMagnitude > AcceptRange * AcceptRange || !ClearPath(separation))
        {
            game.notice = "Burbuja [G]: acérquense sin obstáculos y vuelvan a pulsar G";
            return;
        }

        Requester = 0;
        RequestLeft = 0;
        CarryLeft = CarryDuration;
        ReleasedFromLift = false;
        velocity = Vector2.zero;
        liftOff = .65f;
        bubble.SetActive(true);
        BattleSoundManager.Play(BattleSfx.ShieldEnergyActive, 0.85f);
        UpdateVisualBeam();
        game.notice = "Burbuja activa · Mago dirige (WASD) · G para soltar";
    }

    bool ClearPath(Vector3 separation)
    {
        foreach (var hit in Physics.RaycastAll(game.mage.transform.position, separation.normalized,
                     separation.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.collider.GetComponentInParent<VillageHero>()) return false;
        return true;
    }

    public void ApplyRemote(int requester, float requestLeft, float carryLeft)
    {
        Requester = requester;
        RequestLeft = requestLeft;
        CarryLeft = carryLeft;
        if (bubble) bubble.SetActive(Carrying);
        UpdateVisualBeam();
    }

    public void Draw()
    {
        if (Carrying)
        {
            Rect r = new Rect(416f, 128f, 448f, 54f);
            VillageFantasyHUD.DrawLiftBanner(r,
                $"BURBUJA COOPERATIVA [G] · {CarryLeft:F1} s",
                "Mago dirige (WASD)  ·  [G] soltar",
                CarryLeft / CarryDuration,
                isActiveCarry: true);
            return;
        }
        if (Requester == 0) return;
        var hero = Requester == 1 ? game.warrior : game.mage;
        var point = game.view.WorldToViewportPoint(hero.transform.position + Vector3.up * 1.9f);
        var label = Requester == 1 ? "GUERRERO · BURBUJA [G]" : "MAGO · BURBUJA [G]";
        float x = Mathf.Clamp(point.x * 1280f - 126f, 16f, 1012f);
        float y = Mathf.Clamp((1f - point.y) * 720f - 54f, 198f, 600f);
        VillageFantasyHUD.DrawLiftBanner(new Rect(x, y, 252f, 52f),
            label,
            $"Pulsa [G] para elevar · {Mathf.CeilToInt(RequestLeft)} s",
            RequestLeft / RequestDuration,
            isActiveCarry: false);
    }
}

