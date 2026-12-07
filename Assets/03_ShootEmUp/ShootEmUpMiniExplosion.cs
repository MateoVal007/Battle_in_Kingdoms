using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Compact GPU-shader arcade explosion for Level 3 Sci-Fi drones, turrets, gunships & enemy shots!
    public sealed class ShootEmUpMiniExplosion : MonoBehaviour
    {
        static Material sharedTemplate;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        Material matInst;
        Transform coreSphere;
        Transform shockRing;
        Light flashLight;
        float duration = 0.38f;
        float maxRadius = 1.25f;
        float elapsed;

        static Material GetTemplate()
        {
            if (sharedTemplate) return sharedTemplate;
            sharedTemplate = Resources.Load<Material>("VFX/ArcadeMiniExplosion");
            if (!sharedTemplate)
            {
                var sh = Shader.Find("BattleInKingdoms/ArcadeMiniExplosion");
                if (sh) sharedTemplate = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            return sharedTemplate;
        }

        public static void Spawn(Vector3 pos, float radius = 1.25f, float durationSec = 0.38f)
        {
            var go = new GameObject("ArcadeMiniExplosion");
            go.transform.position = pos;
            var fx = go.AddComponent<ShootEmUpMiniExplosion>();
            fx.Init(radius, durationSec);
        }

        void Init(float radius, float durationSec)
        {
            maxRadius = Mathf.Max(0.25f, radius);
            duration = Mathf.Max(0.16f, durationSec);

            var tmpl = GetTemplate();
            if (tmpl) matInst = new Material(tmpl) { hideFlags = HideFlags.HideAndDontSave };

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * (maxRadius * 0.35f);
            if (matInst) sphere.GetComponent<Renderer>().sharedMaterial = matInst;
            sphere.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            coreSphere = sphere.transform;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(maxRadius * 0.5f, 0.03f, maxRadius * 0.5f);
            if (matInst) ring.GetComponent<Renderer>().sharedMaterial = matInst;
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shockRing = ring.transform;

            if (maxRadius >= 0.7f)
            {
                var lgo = new GameObject("BlastLight");
                lgo.transform.SetParent(transform, false);
                lgo.transform.localPosition = new Vector3(0f, 0f, -0.7f);
                flashLight = lgo.AddComponent<Light>();
                flashLight.type = LightType.Point;
                flashLight.color = new Color(1.0f, 0.56f, 0.14f);
                flashLight.range = maxRadius * 4.5f;
                flashLight.intensity = 5.5f;
                flashLight.shadows = LightShadows.None;
            }
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - Mathf.Pow(1f - p, 2.6f);

            if (matInst) matInst.SetFloat(ProgressId, p);
            if (coreSphere) coreSphere.localScale = Vector3.one * Mathf.Lerp(maxRadius * 0.32f, maxRadius * 1.45f, ease);
            if (shockRing)
            {
                float r = Mathf.Lerp(maxRadius * 0.45f, maxRadius * 2.1f, ease);
                shockRing.localScale = new Vector3(r, 0.025f, r);
            }
            if (flashLight) flashLight.intensity = Mathf.Lerp(5.5f, 0f, p * p);

            if (elapsed >= duration)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (matInst) Destroy(matInst);
        }
    }
}
