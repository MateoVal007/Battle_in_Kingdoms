using UnityEngine;

/// <summary>
/// Interactive medieval runic pressure-plate switch mechanism on the elevated seal in Level 1.
/// Depresses smoothly when triggered by the hero, changes rune glow from cyan to emerald-gold,
/// emits sparks, and hoists the fortress gate upward cleanly.
/// </summary>
public class VillageGateSwitch : MonoBehaviour
{
    public Transform movingPlate;
    public Transform runeCrystal;
    public Renderer[] glowRenderers;
    public Light runeLight;
    public Transform linkedGate;
    public float pressDepth = 0.14f;
    public float gateRaiseHeight = 5.8f;

    bool activated;
    float pressProgress;
    float gateProgress;
    Vector3 plateStartLocal;
    Vector3 crystalStartLocal;
    Vector3 gateStartWorld;
    bool initialized;
    MaterialPropertyBlock glowBlock;

    static readonly Color IdleColor = new Color(0.20f, 0.72f, 1.0f, 1f);
    static readonly Color IdleEmission = new Color(0.28f, 0.95f, 1.45f, 1f);
    static readonly Color ActiveColor = new Color(0.32f, 1.0f, 0.56f, 1f);
    static readonly Color ActiveEmission = new Color(0.45f, 1.65f, 0.75f, 1f);

    void Start()
    {
        CacheStarts();
    }

    void CacheStarts()
    {
        if (initialized) return;
        glowBlock = new MaterialPropertyBlock();
        if (movingPlate) plateStartLocal = movingPlate.localPosition;
        if (runeCrystal) crystalStartLocal = runeCrystal.localPosition;
        if (linkedGate) gateStartWorld = linkedGate.position;
        initialized = true;
    }

    public void Activate(Transform gateOverride = null)
    {
        CacheStarts();
        if (gateOverride && !linkedGate)
        {
            linkedGate = gateOverride;
            gateStartWorld = linkedGate.position;
        }
        if (activated) return;
        activated = true;

        if (linkedGate)
        {
            foreach (var c in linkedGate.GetComponentsInChildren<Collider>(true))
                c.enabled = false;
        }
        SpawnActivationSparks();
    }

    public void ResetSwitch()
    {
        CacheStarts();
        activated = false;
        pressProgress = 0f;
        gateProgress = 0f;
        if (movingPlate) movingPlate.localPosition = plateStartLocal;
        if (runeCrystal) runeCrystal.localPosition = crystalStartLocal;
        if (linkedGate)
        {
            linkedGate.position = gateStartWorld;
            linkedGate.gameObject.SetActive(true);
            foreach (var c in linkedGate.GetComponentsInChildren<Collider>(true))
                c.enabled = true;
        }
    }

    void Update()
    {
        CacheStarts();

        // Sync automatically if gateOpen flipped remotely (online client)
        if (!activated)
        {
            var game = FindAnyObjectByType<VillageGame>();
            if (game && game.gateOpen) Activate(game.gate);
        }

        if (activated)
        {
            pressProgress = Mathf.MoveTowards(pressProgress, 1f, Time.deltaTime * 4.5f);
            gateProgress = Mathf.MoveTowards(gateProgress, 1f, Time.deltaTime * 0.92f);

            if (linkedGate)
            {
                float eased = 1f - Mathf.Pow(1f - gateProgress, 3f);
                float rumble = gateProgress < 0.96f ? Mathf.Sin(Time.time * 55f) * 0.03f : 0f;
                linkedGate.position = gateStartWorld + new Vector3(rumble, eased * gateRaiseHeight, 0f);
                if (gateProgress >= 1f && linkedGate.gameObject.activeSelf)
                    linkedGate.gameObject.SetActive(false);
            }
        }

        float smoothPress = pressProgress * pressProgress * (3f - 2f * pressProgress);
        if (movingPlate)
            movingPlate.localPosition = plateStartLocal + Vector3.down * (smoothPress * pressDepth);

        if (runeCrystal)
        {
            float bob = activated ? 0f : Mathf.Sin(Time.time * 2.6f) * 0.045f;
            runeCrystal.localPosition = crystalStartLocal + new Vector3(0f, bob - smoothPress * (pressDepth * 0.9f), 0f);
            runeCrystal.Rotate(Vector3.up, (activated ? 120f : 38f) * Time.deltaTime, Space.Self);
        }

        float pulse = activated ? 1.15f : (0.78f + Mathf.Sin(Time.time * 3.4f) * 0.22f);
        Color baseCol = Color.Lerp(IdleColor, ActiveColor, smoothPress);
        Color emisCol = Color.Lerp(IdleEmission, ActiveEmission, smoothPress) * pulse;

        if (glowRenderers != null)
        {
            glowBlock.SetColor("_BaseColor", baseCol);
            glowBlock.SetColor("_Color", baseCol);
            glowBlock.SetColor("_EmissionColor", emisCol);
            for (int i = 0; i < glowRenderers.Length; i++)
                if (glowRenderers[i]) glowRenderers[i].SetPropertyBlock(glowBlock);
        }

        if (runeLight)
        {
            runeLight.color = baseCol;
            runeLight.intensity = Mathf.Lerp(1.1f, 1.85f, smoothPress) * pulse;
        }
    }

    void SpawnActivationSparks()
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        var mat = new Material(shader);
        mat.SetColor("_BaseColor", ActiveColor);
        mat.color = ActiveColor;

        for (int i = 0; i < 10; i++)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = "Chispa interruptor";
            Destroy(p.GetComponent<Collider>());
            float angle = i * Mathf.PI * 2f / 10f;
            p.transform.position = transform.position + new Vector3(Mathf.Cos(angle) * 0.7f, 0.25f, Mathf.Sin(angle) * 0.5f);
            p.transform.localScale = Vector3.one * 0.14f;
            var r = p.GetComponent<Renderer>();
            if (r)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var mover = p.AddComponent<SwitchSparkMover>();
            mover.velocity = new Vector3(Mathf.Cos(angle) * 2.4f, Random.Range(3.2f, 5.4f), Mathf.Sin(angle) * 1.4f);
            Destroy(p, 0.65f);
        }
    }

    sealed class SwitchSparkMover : MonoBehaviour
    {
        public Vector3 velocity;
        void Update()
        {
            velocity += Vector3.down * 9f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(new Vector3(260f, 320f, 180f) * Time.deltaTime, Space.Self);
            transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.zero, Time.deltaTime * 0.22f);
        }
    }
}
