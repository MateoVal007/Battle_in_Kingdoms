using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    // Forgotten Worlds arcade incandescent flame-burn & horizontal fire-streak dissolve effect for dying Enemy Toads!
    public sealed class ShootEmUpToadBurnEffect : MonoBehaviour
    {
        public const float TotalDuration = 0.88f;

        static Material sharedBurnTemplate;
        static readonly int BurnProgressId = Shader.PropertyToID("_BurnProgress");

        Renderer[] targetRenderers;
        Material[][] originalMaterials;
        Material burnMatInstance;
        ParticleSystem emberPs;
        Light flashLight;
        float elapsed;
        bool active;

        static Material GetBurnTemplate()
        {
            if (sharedBurnTemplate) return sharedBurnTemplate;
            sharedBurnTemplate = Resources.Load<Material>("VFX/ToadArcadeBurnDeath");
            if (!sharedBurnTemplate)
            {
                var sh = Shader.Find("BattleInKingdoms/ToadArcadeBurnDeath");
                if (sh) sharedBurnTemplate = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            return sharedBurnTemplate;
        }

        public void BeginBurn(GameObject visualRoot)
        {
            if (!visualRoot) return;
            if (active) return;

            targetRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            if (targetRenderers == null || targetRenderers.Length == 0) return;

            var tmpl = GetBurnTemplate();
            if (!tmpl) return;

            originalMaterials = new Material[targetRenderers.Length][];
            burnMatInstance = new Material(tmpl) { hideFlags = HideFlags.HideAndDontSave };
            burnMatInstance.SetFloat(BurnProgressId, 0f);

            for (int i = 0; i < targetRenderers.Length; i++)
            {
                var r = targetRenderers[i];
                if (!r) continue;
                originalMaterials[i] = r.sharedMaterials;
                var mats = new Material[originalMaterials[i].Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = burnMatInstance;
                r.SetPropertyBlock(null);
                r.sharedMaterials = mats;
            }

            // Warm arcade flame flash light
            var lgo = new GameObject("ToadBurnLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.2f, -0.8f);
            flashLight = lgo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.0f, 0.62f, 0.14f);
            flashLight.range = 6.5f;
            flashLight.intensity = 5.5f;
            flashLight.shadows = LightShadows.None;

            SpawnArcadeEmbers();
            elapsed = 0f;
            active = true;
        }

        public void RestoreOriginal()
        {
            active = false;
            if (targetRenderers != null && originalMaterials != null)
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i] && originalMaterials[i] != null)
                    {
                        targetRenderers[i].SetPropertyBlock(null);
                        targetRenderers[i].sharedMaterials = originalMaterials[i];
                    }
                }
            }
            if (burnMatInstance) { Destroy(burnMatInstance); burnMatInstance = null; }
            if (flashLight) { Destroy(flashLight.gameObject); flashLight = null; }
            if (emberPs) { Destroy(emberPs.gameObject); emberPs = null; }
        }

        void Update()
        {
            if (!active) return;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / TotalDuration);

            if (burnMatInstance)
                burnMatInstance.SetFloat(BurnProgressId, p);

            if (flashLight)
                flashLight.intensity = Mathf.Lerp(6.0f, 0f, p * p);
        }

        void SpawnArcadeEmbers()
        {
            var go = new GameObject("ToadBurnEmbers");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            emberPs = go.AddComponent<ParticleSystem>();
            emberPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = emberPs.main;
            main.duration = TotalDuration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.maxParticles = 42;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.55f), new Color(1f, 0.34f, 0.04f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = emberPs.emission;
            emission.rateOverTime = 45f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 16), new ParticleSystem.Burst(0.38f, 18) });

            var shape = emberPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.75f, 1.35f, 0.45f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var sparkMat = Resources.Load<Material>("VFX/ArcaneSpark");
            if (sparkMat) psr.sharedMaterial = sparkMat;
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (sh) psr.sharedMaterial = new Material(sh) { color = new Color(1f, 0.72f, 0.15f) };
            }

            emberPs.Play();
        }

        void OnDestroy()
        {
            if (burnMatInstance) Destroy(burnMatInstance);
        }
    }
}
