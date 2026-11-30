using UnityEngine;

/// <summary>
/// Subtle organic warm firelight flicker for night-time burned houses, grass flames, and fortress torches.
/// </summary>
public class VillageFireLightFlicker : MonoBehaviour
{
    public Light targetLight;
    public float baseIntensity = 3.2f;
    public float flickerAmplitude = 0.65f;
    public float flickerSpeed = 6.5f;
    public float seed;

    void Reset()
    {
        targetLight = GetComponent<Light>();
        if (targetLight) baseIntensity = targetLight.intensity;
    }

    void Start()
    {
        if (!targetLight) targetLight = GetComponent<Light>();
        if (seed == 0f) seed = transform.position.x * 0.73f + transform.position.z * 1.19f;
    }

    void Update()
    {
        if (!targetLight) return;
        float t = Time.time * flickerSpeed + seed;
        float wave = Mathf.PerlinNoise(t, seed * 0.37f) * 2f - 1f;
        float fast = Mathf.Sin(t * 2.3f) * 0.35f;
        targetLight.intensity = Mathf.Max(0.4f, baseIntensity + (wave * 0.75f + fast * 0.25f) * flickerAmplitude);
    }
}
