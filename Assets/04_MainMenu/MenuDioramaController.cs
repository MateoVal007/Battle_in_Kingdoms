using Kingdoms.ShootEmUp;
using UnityEngine;

namespace Kingdoms.Menu
{
    // Drives the live 3D Burning Village Diorama: gentle cinematic camera breathing,
    // flickering fire lights, and dynamic 3D hero showcase (Warrior+Mage vs Animal+Valkiria)!
    public sealed class MenuDioramaController : MonoBehaviour
    {
        public Transform cameraRig;
        public Transform heroStageAnchor;
        public Light[] fireLights;

        GameObject pairMedievalRoot; // Level 1 & 2: Warrior + Mage
        GameObject pairSciFiRoot;    // Level 3: Animal Ágil + Valkiria
        ShootEmUpHumanoidVisual valkyrieVisual;
        GameObject selectionRing;

        Vector3 baseCamPos;
        Quaternion baseCamRot;
        float[] baseLightIntensities;
        int currentPair = -1; // 0 = Warrior+Mage, 1 = Animal+Valkiria
        int highlightedSlot = 0;

        void Start()
        {
            if (!cameraRig && Camera.main) cameraRig = Camera.main.transform;
            if (cameraRig)
            {
                baseCamPos = cameraRig.position;
                baseCamRot = cameraRig.rotation;
            }

            if (fireLights != null && fireLights.Length > 0)
            {
                baseLightIntensities = new float[fireLights.Length];
                for (int i = 0; i < fireLights.Length; i++)
                    baseLightIntensities[i] = fireLights[i] ? fireLights[i].intensity : 2f;
            }

            BuildHeroShowcases();
            ShowHeroesForLevel(BattleMatchConfig.SelectedLevel, BattleMatchConfig.HostHeroSlot);
        }

        void BuildHeroShowcases()
        {
            if (!heroStageAnchor) return;

            // Forged gold rune ring showing which character YOU currently picked
            selectionRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            selectionRing.name = "Aro Selección Héroe";
            Destroy(selectionRing.GetComponent<Collider>());
            selectionRing.transform.SetParent(heroStageAnchor, false);
            selectionRing.transform.localScale = new Vector3(1.38f, 0.03f, 1.38f);
            var ringMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ringMat.SetColor("_BaseColor", new Color(0.72f, 0.48f, 0.14f));
            ringMat.SetFloat("_Metallic", 0.75f);
            ringMat.SetFloat("_Smoothness", 0.55f);
            ringMat.EnableKeyword("_EMISSION");
            ringMat.SetColor("_EmissionColor", new Color(0.95f, 0.52f, 0.10f) * 0.9f);
            selectionRing.GetComponent<Renderer>().sharedMaterial = ringMat;

            // Pair 0: Warrior & Mage (Levels 1 & 2)
            pairMedievalRoot = new GameObject("Showcase · Guerrero y Mago");
            pairMedievalRoot.transform.SetParent(heroStageAnchor, false);
            SpawnPreviewHero("VillageWarriorVisual", pairMedievalRoot.transform, new Vector3(-1.35f, 0f, 0.15f), 200f, isWarrior: true);
            SpawnPreviewHero("VillageMageVisual", pairMedievalRoot.transform, new Vector3(1.35f, 0f, -0.15f), 160f, isMage: true);
            pairMedievalRoot.SetActive(false);

            // Pair 1: Animal Ágil & Valkiria (Level 3)
            pairSciFiRoot = new GameObject("Showcase · Animal y Valkiria");
            pairSciFiRoot.transform.SetParent(heroStageAnchor, false);
            SpawnPreviewHero("VillageAnimalVisual", pairSciFiRoot.transform, new Vector3(-1.35f, 0f, 0.15f), 165f);
            var valkGo = SpawnPreviewHero("VillageValkyrieVisual", pairSciFiRoot.transform, new Vector3(1.35f, 0f, -0.15f), 195f);
            if (valkGo) valkyrieVisual = valkGo.GetComponent<ShootEmUpHumanoidVisual>();
            pairSciFiRoot.SetActive(false);

            // Force ShowHeroesForLevel to apply cleanly even if UI called it before Start()!
            currentPair = -1;
        }

        GameObject SpawnPreviewHero(string resourceName, Transform parent, Vector3 localPos, float yaw, bool isWarrior = false, bool isMage = false)
        {
            var prefab = Resources.Load<GameObject>(resourceName);
            if (!prefab) return null;
            var go = Instantiate(prefab, parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * (isWarrior || isMage ? 1.12f : 1.06f);

            var wv = go.GetComponent<VillageWarriorVisual>();
            if (wv)
            {
                wv.enabled = false;
                if (wv.bare) wv.bare.gameObject.SetActive(false);
                if (wv.libraryAttack) wv.libraryAttack.gameObject.SetActive(false);
                if (wv.libraryBare) wv.libraryBare.gameObject.SetActive(false);
                if (wv.equipped)
                {
                    wv.equipped.gameObject.SetActive(true);
                    wv.equipped.Play("ReadyEquipped", 0, 0f);
                }
            }
            var mv = go.GetComponent<VillageMageVisual>();
            if (mv)
            {
                mv.enabled = false;
                if (mv.animator) mv.animator.Play("Idle", 0, 0f);
            }
            var hv = go.GetComponent<ShootEmUpHumanoidVisual>();
            if (hv && hv.animator)
            {
                hv.animator.Play("Idle", 0, 0f);
            }
            foreach (var p in go.GetComponentsInChildren<SwordSidePreview>(true)) p.enabled = false;
            return go;
        }

        public void ShowHeroesForLevel(BattleLevelId level, int selectedSlot)
        {
            int pair = level == BattleLevelId.Level3_ShootEmUp ? 1 : 0;
            highlightedSlot = Mathf.Clamp(selectedSlot, 0, 1);

            if (currentPair != pair)
            {
                currentPair = pair;
                if (pairMedievalRoot) pairMedievalRoot.SetActive(pair == 0);
                if (pairSciFiRoot) pairSciFiRoot.SetActive(pair == 1);
            }

            if (selectionRing)
                selectionRing.transform.localPosition = new Vector3(highlightedSlot == 0 ? -1.35f : 1.35f, 0.04f, highlightedSlot == 0 ? 0.15f : -0.15f);
        }

        void Update()
        {
            float t = Time.time;

            // Gentle cinematic breathing dolly/parallax over the burning village
            if (cameraRig)
            {
                Vector3 drift = new Vector3(Mathf.Sin(t * 0.24f) * 0.42f, Mathf.Sin(t * 0.37f) * 0.14f, Mathf.Cos(t * 0.19f) * 0.28f);
                cameraRig.position = baseCamPos + drift;
                cameraRig.rotation = baseCamRot * Quaternion.Euler(Mathf.Sin(t * 0.28f) * 0.55f, Mathf.Cos(t * 0.21f) * 0.95f, 0f);
            }

            // Organic firelight flicker across the burning houses
            if (fireLights != null && baseLightIntensities != null)
            {
                for (int i = 0; i < fireLights.Length; i++)
                {
                    if (!fireLights[i]) continue;
                    float flicker = 0.82f + 0.18f * Mathf.Sin(t * (7.5f + i * 2.1f) + i * 1.7f)
                                  + 0.10f * Mathf.Sin(t * (15.3f + i * 3.4f));
                    fireLights[i].intensity = baseLightIntensities[i] * flicker;
                }
            }

            // Gently breathe Valkiria's 3D wings when Level 3 is previewed!
            if (valkyrieVisual && pairSciFiRoot && pairSciFiRoot.activeSelf)
                valkyrieVisual.AnimateWings(flyingOrGliding: false, moveIntensity: 0.25f);
        }
    }
}
