using System.Collections.Generic;
using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kingdoms.Platformer3D
{
    /// <summary>
    /// Playable 3D Platformer Prototype — "ASGARD EN CAOS" (Fantasy Golden Kingdom torn apart by cosmic chaos!):
    /// - Shattered floating ivory-and-gold Asgardian temples, gilded houses, Bifrost-style Launch Stars,
    ///   sparse autumn/green vegetation, glowing volcanic chaos fissures & drifting embers.
    /// - Uses real Level 1 heroes (Guerrero & Mago with exact Level 1/2 animations), real 3D Chests,
    ///   Potions, Extra Lives, Armor & the real `LevelModels/Star` design!
    /// </summary>
    public sealed class Platformer3DManager : MonoBehaviour
    {
        public Platformer3DHero Warrior { get; private set; }
        public Platformer3DHero Mage { get; private set; }
        public int ActiveIndex { get; private set; }
        public Platformer3DHero ActiveHero => ActiveIndex == 0 ? Warrior : Mage;
        public Platformer3DHero PartnerHero => ActiveIndex == 0 ? Mage : Warrior;

        public int Lives { get; private set; } = 3;
        public int Stars { get; private set; }
        public int ChestsOpened { get; private set; }
        public int TotalChests { get; private set; }
        public bool Victory { get; private set; }
        public bool Defeat { get; private set; }

        Camera mainCam;
        float camYaw = 0f;
        float camPitch = 21f;
        float camDist = 11.8f;
        Vector3 camLookSmooth;

        Vector3 respawnPos = new Vector3(0f, 1.4f, 0f);
        string notice = "¡REINO DE ASGARD EN CAOS! Abre cofres con [F], recoge estrellas y conquista el Santuario Dorado.";
        float noticeUntil = 8f;
        float elapsedPlayTime;

        Material matMarble, matObsidian, matDarkRock, matMoss, matGold, matGoldTrim, matRoofBlue, matChaosLava, matCyan, matStarGlow, matFlame, matWood;
        readonly List<Transform> floatingEmbers = new List<Transform>();

        Texture2D texBg, texBorder, texTrack, texHp, texArmor, texGoldAccent;
        GUIStyle titleStyle, nameStyle, heartStyle, statStyle, subStyle, noticeStyle, btnStyle;

        void Start()
        {
            SetupCameraAndLighting();
            CreateMaterials();
            BuildAsgardChaosSky();
            BuildAsgardKingdomCourse();
            SpawnHeroes();
            camLookSmooth = ActiveHero.transform.position + Vector3.up * 1.4f;
        }

        void SetupCameraAndLighting()
        {
            mainCam = Camera.main;
            if (!mainCam)
            {
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                mainCam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }

            // Real open-air sunlit Asgard skybox (golden-hour daylight + warm chaos horizon — NOT dark space!)
            var procSky = Shader.Find("Skybox/Procedural");
            if (procSky)
            {
                var skyMat = new Material(procSky);
                skyMat.SetFloat("_SunDisk", 2f);
                skyMat.SetFloat("_SunSize", 0.055f);
                skyMat.SetFloat("_SunSizeConvergence", 4.2f);
                skyMat.SetFloat("_AtmosphereThickness", 1.38f);
                skyMat.SetColor("_SkyTint", new Color(0.30f, 0.56f, 0.88f));
                skyMat.SetColor("_GroundColor", new Color(0.62f, 0.50f, 0.42f));
                skyMat.SetFloat("_Exposure", 1.28f);
                RenderSettings.skybox = skyMat;
                mainCam.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.46f, 0.66f, 0.88f, 1f);
            }

            mainCam.fieldOfView = 55f;
            mainCam.farClipPlane = 520f;

            // Warm sunlit outdoor ambient lighting + soft golden valley haze
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.72f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.62f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.28f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.76f, 0.68f, 0.60f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 95f;
            RenderSettings.fogEndDistance = 320f;

            // Always configure the main Directional Sun (even if scene already has a default light!)
            Light sun = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (l && l.type == LightType.Directional) { sun = l; break; }
            }
            if (!sun)
            {
                var sunGo = new GameObject("Sol Dorado de Asgard");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.color = new Color(1.0f, 0.92f, 0.76f);
            sun.intensity = 2.15f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(34f, -28f, 0f);
            RenderSettings.sun = sun;
            DynamicGI.UpdateEnvironment();
        }

        static Material MakeMat(Color baseCol, float metallic = 0.10f, float smooth = 0.28f, Color? emission = null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        void CreateMaterials()
        {
            matMarble    = MakeMat(new Color(0.76f, 0.72f, 0.66f), 0.12f, 0.42f);
            matObsidian  = MakeMat(new Color(0.17f, 0.15f, 0.22f), 0.28f, 0.48f);
            matDarkRock  = MakeMat(new Color(0.24f, 0.20f, 0.24f), 0.10f, 0.20f);
            matMoss      = MakeMat(new Color(0.24f, 0.44f, 0.22f), 0.02f, 0.18f);
            matRoofBlue  = MakeMat(new Color(0.14f, 0.22f, 0.42f), 0.35f, 0.52f);
            matWood      = MakeMat(new Color(0.38f, 0.23f, 0.12f), 0.05f, 0.24f);
            matGold      = MakeMat(new Color(0.98f, 0.78f, 0.22f), 0.88f, 0.78f, new Color(0.65f, 0.42f, 0.06f));
            matGoldTrim  = MakeMat(new Color(1.00f, 0.84f, 0.28f), 0.85f, 0.82f, new Color(1.15f, 0.76f, 0.14f));
            matChaosLava = MakeMat(new Color(0.98f, 0.28f, 0.08f), 0.10f, 0.60f, new Color(2.60f, 0.55f, 0.08f));
            matStarGlow  = MakeMat(new Color(1.00f, 0.90f, 0.28f), 0.60f, 0.80f, new Color(2.20f, 1.65f, 0.25f));
            matCyan      = MakeMat(new Color(0.30f, 0.86f, 1.00f), 0.45f, 0.75f, new Color(0.55f, 1.55f, 2.20f));
            matFlame     = MakeMat(new Color(1.00f, 0.52f, 0.12f), 0.00f, 0.50f, new Color(2.60f, 0.95f, 0.15f));
        }

        void BuildAsgardChaosSky()
        {
            var holder = new GameObject("Paisaje Exterior Asgard").transform;
            holder.SetParent(transform, false);
            Random.InitState(777);

            // 1. Distant sunlit 3D Mountain Range framing the outdoor valley below the floating islands!
            string[] mKeys = { "LevelModels/Mountain1", "LevelModels/Mountain2", "LevelModels/Mountain3" };
            for (int i = 0; i < 16; i++)
            {
                float ang = i * (Mathf.PI * 2f / 16f);
                float dist = Random.Range(115f, 155f);
                Vector3 pos = new Vector3(Mathf.Cos(ang) * dist, -34f, 65f + Mathf.Sin(ang) * dist);
                var mRoot = new GameObject($"Cordillera_{i + 1}");
                mRoot.transform.SetParent(holder, false);
                mRoot.transform.position = pos;
                mRoot.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float mSize = Random.Range(56f, 82f);
                var loaded = Platformer3DModelHelper.AttachNormalized(mRoot.transform, mKeys[i % mKeys.Length], mSize, Vector3.zero, alignBottomToZero: true);
                if (!loaded)
                {
                    var cone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(cone.GetComponent<Collider>());
                    cone.transform.SetParent(mRoot.transform, false);
                    cone.transform.localScale = new Vector3(38f, 52f, 38f);
                    cone.transform.localPosition = new Vector3(0f, 22f, 0f);
                    cone.GetComponent<Renderer>().sharedMaterial = matDarkRock;
                }
            }

            // 2. Fluffy Sunlit & Sunset-Gold Clouds drifting below and high above the floating kingdom!
            var matCloudWhite = MakeMat(new Color(0.97f, 0.94f, 0.90f), 0.0f, 0.08f, new Color(0.24f, 0.20f, 0.16f));
            var matCloudGold  = MakeMat(new Color(0.98f, 0.80f, 0.62f), 0.0f, 0.08f, new Color(0.32f, 0.18f, 0.10f));
            for (int i = 0; i < 36; i++)
            {
                bool highCloud = i >= 22;
                Vector3 cPos = new Vector3(
                    Random.Range(-115f, 115f),
                    highCloud ? Random.Range(42f, 64f) : Random.Range(-15f, -5.5f),
                    Random.Range(-30f, 180f));
                var cloud = new GameObject($"Nube_{i + 1}").transform;
                cloud.SetParent(holder, false);
                cloud.position = cPos;

                int puffs = Random.Range(3, 6);
                for (int p = 0; p < puffs; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(puff.GetComponent<Collider>());
                    puff.transform.SetParent(cloud, false);
                    puff.transform.localPosition = new Vector3((p - puffs * 0.5f) * 3.8f, Random.Range(-0.8f, 1.1f), Random.Range(-2.2f, 2.2f));
                    puff.transform.localScale = new Vector3(Random.Range(6.5f, 11.5f), Random.Range(2.8f, 4.4f), Random.Range(5.5f, 9.5f));
                    var pr = puff.GetComponent<Renderer>();
                    pr.sharedMaterial = (i % 3 == 0) ? matCloudGold : matCloudWhite;
                    pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    pr.receiveShadows = false;
                }
                floatingEmbers.Add(cloud);
            }

            // 3. Subtle warm golden chaos embers drifting around the kingdom plazas (no dark space cubes!)
            for (int i = 0; i < 40; i++)
            {
                var ember = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(ember.GetComponent<Collider>());
                ember.transform.SetParent(holder, false);
                ember.transform.position = new Vector3(
                    Random.Range(-32f, 32f),
                    Random.Range(2f, 34f),
                    Random.Range(-8f, 148f));
                ember.transform.localScale = Vector3.one * Random.Range(0.14f, 0.28f);
                var r = ember.GetComponent<Renderer>();
                r.sharedMaterial = (i % 2 == 0) ? matFlame : matGoldTrim;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                floatingEmbers.Add(ember.transform);
            }
        }

        GameObject CreateAsgardIsland(string islandName, Vector3 topCenter, float width, float depth, bool chaosCracks = true, bool sparseMoss = false)
        {
            var root = new GameObject(islandName);
            root.transform.SetParent(transform, false);
            root.transform.position = topCenter;

            // Main walkable Asgardian marble-stone slab (top surface strictly at topCenter.y!)
            var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "Pavimento Asgard";
            top.transform.SetParent(root.transform, false);
            top.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            top.transform.localScale = new Vector3(width, 0.90f, depth);
            top.GetComponent<Renderer>().sharedMaterial = matMarble;

            // Gleaming Golden Rim Frame around the entire floating kingdom island!
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(rim.GetComponent<Collider>());
            rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = new Vector3(0f, -0.58f, 0f);
            rim.transform.localScale = new Vector3(width + 0.42f, 0.28f, depth + 0.42f);
            rim.GetComponent<Renderer>().sharedMaterial = matGold;

            // Shattered dark obsidian rock underside
            var under1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(under1.GetComponent<Collider>());
            under1.transform.SetParent(root.transform, false);
            under1.transform.localPosition = new Vector3(0f, -1.70f, 0f);
            under1.transform.localScale = new Vector3(width * 0.80f, 1.75f, depth * 0.80f);
            under1.GetComponent<Renderer>().sharedMaterial = matObsidian;

            var under2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(under2.GetComponent<Collider>());
            under2.transform.SetParent(root.transform, false);
            under2.transform.localPosition = new Vector3(0f, -3.30f, 0f);
            under2.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            under2.transform.localScale = new Vector3(width * 0.44f, 1.90f, depth * 0.44f);
            under2.GetComponent<Renderer>().sharedMaterial = matDarkRock;

            // Glowing Chaos Magma Fissure cutting diagonally across the marble!
            if (chaosCracks && width >= 7f)
            {
                var fissure = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(fissure.GetComponent<Collider>());
                fissure.transform.SetParent(root.transform, false);
                fissure.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                fissure.transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
                fissure.transform.localScale = new Vector3(width * 0.65f, 0.03f, 0.34f);
                fissure.GetComponent<Renderer>().sharedMaterial = matChaosLava;
            }

            // Sparse mossy kingdom patch (subtle vegetation, never overly green!)
            if (sparseMoss && width >= 7f)
            {
                var moss = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(moss.GetComponent<Collider>());
                moss.transform.SetParent(root.transform, false);
                moss.transform.localPosition = new Vector3(-width * 0.24f, 0.01f, -depth * 0.18f);
                moss.transform.localScale = new Vector3(width * 0.34f, 0.025f, depth * 0.30f);
                moss.GetComponent<Renderer>().sharedMaterial = matMoss;
            }

            return root;
        }

        void CreateAsgardHouse(Vector3 basePos, float yaw, float scale = 1.0f, bool burning = true)
        {
            var root = new GameObject("Casa Templo Asgard");
            root.transform.SetParent(transform, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            // Ivory marble walls
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            body.transform.localScale = new Vector3(3.6f, 3.7f, 3.2f);
            body.GetComponent<Renderer>().sharedMaterial = matMarble;

            // Golden corner columns & golden cornice bands (Asgardian architecture!)
            foreach (float cx in new[] { -1.78f, 1.78f })
                foreach (float cz in new[] { -1.58f, 1.58f })
                {
                    var col = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(col.GetComponent<Collider>());
                    col.transform.SetParent(root.transform, false);
                    col.transform.localPosition = new Vector3(cx, 1.9f, cz);
                    col.transform.localScale = new Vector3(0.32f, 3.9f, 0.32f);
                    col.GetComponent<Renderer>().sharedMaterial = matGold;
                }

            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(band.GetComponent<Collider>());
            band.transform.SetParent(root.transform, false);
            band.transform.localPosition = new Vector3(0f, 3.75f, 0f);
            band.transform.localScale = new Vector3(4.15f, 0.34f, 3.75f);
            band.GetComponent<Renderer>().sharedMaterial = matGoldTrim;

            // Stepped royal obsidian-blue roof with gleaming golden spire!
            var roof1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(roof1.GetComponent<Collider>());
            roof1.transform.SetParent(root.transform, false);
            roof1.transform.localPosition = new Vector3(0f, 4.40f, 0f);
            roof1.transform.localScale = new Vector3(3.4f, 0.95f, 3.0f);
            roof1.GetComponent<Renderer>().sharedMaterial = matRoofBlue;

            var roof2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(roof2.GetComponent<Collider>());
            roof2.transform.SetParent(root.transform, false);
            roof2.transform.localPosition = new Vector3(0f, 5.20f, 0f);
            roof2.transform.localScale = new Vector3(2.0f, 0.85f, 1.8f);
            roof2.GetComponent<Renderer>().sharedMaterial = matGold;

            var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(spire.GetComponent<Collider>());
            spire.transform.SetParent(root.transform, false);
            spire.transform.localPosition = new Vector3(0f, 6.25f, 0f);
            spire.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            spire.transform.localScale = new Vector3(0.45f, 1.65f, 0.45f);
            spire.GetComponent<Renderer>().sharedMaterial = matGoldTrim;

            // Glowing golden sanctuary doorway & window
            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(door.GetComponent<Collider>());
            door.transform.SetParent(root.transform, false);
            door.transform.localPosition = new Vector3(0f, 1.15f, -1.62f);
            door.transform.localScale = new Vector3(1.1f, 2.2f, 0.12f);
            door.GetComponent<Renderer>().sharedMaterial = matObsidian;

            var win = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(win.GetComponent<Collider>());
            win.transform.SetParent(root.transform, false);
            win.transform.localPosition = new Vector3(0f, 2.75f, -1.62f);
            win.transform.localScale = new Vector3(1.4f, 0.62f, 0.12f);
            win.GetComponent<Renderer>().sharedMaterial = burning ? matFlame : matGoldTrim;

            if (burning)
            {
                var ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ember.GetComponent<Collider>());
                ember.transform.SetParent(root.transform, false);
                ember.transform.localPosition = new Vector3(1.1f, 4.95f, -0.8f);
                ember.transform.localScale = new Vector3(0.85f, 1.15f, 0.85f);
                ember.GetComponent<Renderer>().sharedMaterial = matFlame;
            }
        }

        void CreateAsgardPillar(Vector3 basePos, float height, bool withFlame = true)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.transform.SetParent(transform, false);
            p.transform.position = basePos + Vector3.up * (height * 0.5f);
            p.transform.localScale = new Vector3(1.05f, height, 1.05f);
            p.GetComponent<Renderer>().sharedMaterial = matMarble;

            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(transform, false);
            cap.transform.position = basePos + Vector3.up * (height + 0.16f);
            cap.transform.localScale = new Vector3(1.42f, 0.32f, 1.42f);
            cap.GetComponent<Renderer>().sharedMaterial = matGoldTrim;

            if (withFlame)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(transform, false);
                f.transform.position = basePos + Vector3.up * (height + 0.68f);
                f.transform.localScale = new Vector3(0.75f, 1.0f, 0.75f);
                f.GetComponent<Renderer>().sharedMaterial = matFlame;
            }
        }

        void PlaceSparseTree(Vector3 pos, bool autumn)
        {
            var holder = new GameObject(autumn ? "ArbolDoradoAsgard" : "ArbolVerdeAsgard");
            holder.transform.SetParent(transform, false);
            holder.transform.position = pos;
            Platformer3DModelHelper.AttachNormalized(holder.transform, autumn ? "LevelModels/TreeAutumn" : "LevelModels/TreeGreen", 5.2f, Vector3.zero, alignBottomToZero: true);
        }

        void BuildAsgardKingdomCourse()
        {
            TotalChests = 0;

            // =========================================================
            // ISLA 1 — PUERTA DORADA DE ASGARD EN LLAMAS (0, 0, 2)
            // =========================================================
            CreateAsgardIsland("Isla 01 · Puerta de Asgard", new Vector3(0f, 0f, 2f), 17f, 17f, chaosCracks: true, sparseMoss: true);
            CreateAsgardHouse(new Vector3(-6.2f, 0f, -2.5f),  24f, 0.92f, burning: true);
            CreateAsgardHouse(new Vector3( 6.2f, 0f, -2.5f), -24f, 0.92f, burning: false);
            PlaceSparseTree(new Vector3(-6.6f, 0f, 6.2f), autumn: true);
            PlaceSparseTree(new Vector3( 6.6f, 0f, 6.2f), autumn: false);
            CreateAsgardPillar(new Vector3(-3.8f, 0f, 9.0f), 4.2f, withFlame: true);
            CreateAsgardPillar(new Vector3( 3.8f, 0f, 9.0f), 4.2f, withFlame: true);

            // 2 Real 3D Starter Chests (100% visible!)
            AddChest(new Vector3(-4.0f, 0f, 3.8f),  35f, CollectibleKind.Armor, 3);
            AddChest(new Vector3( 4.0f, 0f, 3.8f), -35f, CollectibleKind.Health, 3);

            // Real 3D Star arc guiding to the first Bifrost Launch Star
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * 1.9f;
                float z = 5.6f + Mathf.Cos((i - 2) * 0.55f) * 1.1f;
                Platformer3DCollectible.Create(this, new Vector3(x, 1.25f, z), CollectibleKind.Star, matStarGlow);
            }
            Platformer3DLaunchStar.Create(this, new Vector3(0f, 1.8f, 9.0f), new Vector3(0f, 5.2f, 24.5f), 10.5f, 1.15f, matGoldTrim);

            // =========================================================
            // ISLA 2 — PUENTE BIFROST ROTO + TEMPLO SECRETO (0, 4, 24..62)
            // =========================================================
            CreateAsgardIsland("Isla 02A · Mirador Bifrost", new Vector3(0f, 4f, 25f), 10f, 10f, chaosCracks: true, sparseMoss: true);
            PlaceSparseTree(new Vector3(3.6f, 4f, 27.8f), autumn: true);

            var mp1 = CreateAsgardIsland("Plataforma Bifrost 1", new Vector3(0f, 4.6f, 33.0f), 4.8f, 4.8f, chaosCracks: false);
            var m1 = mp1.AddComponent<Platformer3DMovingPlatform>();
            m1.moveOffset = new Vector3(0f, 0f, 6.2f);
            m1.moveSpeed = 1.25f;

            Platformer3DCollectible.Create(this, new Vector3(0f, 6.2f, 35.8f), CollectibleKind.Star, matStarGlow);
            Platformer3DCollectible.Create(this, new Vector3(0f, 6.7f, 38.5f), CollectibleKind.Star, matStarGlow);

            CreateAsgardIsland("Isla 02B · Cruce del Caos", new Vector3(0f, 5.4f, 44.5f), 9.0f, 9.0f, chaosCracks: true);

            // Secret Golden Shrine Island on the Left (Extra Life Chest + Golden House + Stars!)
            CreateAsgardIsland("Puente Secreto", new Vector3(-7.8f, 5.8f, 44.5f), 3.8f, 3.8f, chaosCracks: false);
            CreateAsgardIsland("Santuario Secreto · Vida Extra", new Vector3(-15.2f, 6.4f, 44.5f), 9.2f, 9.2f, chaosCracks: false, sparseMoss: true);
            CreateAsgardHouse(new Vector3(-17.8f, 6.4f, 46.8f), 125f, 0.78f, burning: false);
            PlaceSparseTree(new Vector3(-17.6f, 6.4f, 41.6f), autumn: true);
            AddChest(new Vector3(-14.6f, 6.4f, 44.5f), 90f, CollectibleKind.ExtraLife, 4);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f;
                Platformer3DCollectible.Create(this, new Vector3(-14.8f + Mathf.Cos(ang) * 2.5f, 7.6f, 44.5f + Mathf.Sin(ang) * 2.5f), CollectibleKind.Star, matStarGlow);
            }

            var mp2 = CreateAsgardIsland("Plataforma Bifrost 2", new Vector3(-3.0f, 6.4f, 52.5f), 5.2f, 4.6f, chaosCracks: false);
            var m2 = mp2.AddComponent<Platformer3DMovingPlatform>();
            m2.moveOffset = new Vector3(6.0f, 1.0f, 0f);
            m2.moveSpeed = 1.15f;

            CreateAsgardIsland("Isla 02C · Arco Bifrost", new Vector3(0f, 7.6f, 59.5f), 8.0f, 8.0f, chaosCracks: true);
            CreateAsgardPillar(new Vector3(-2.8f, 7.6f, 61.5f), 3.8f, withFlame: true);
            CreateAsgardPillar(new Vector3( 2.8f, 7.6f, 61.5f), 3.8f, withFlame: true);
            Platformer3DLaunchStar.Create(this, new Vector3(0f, 9.4f, 61.2f), new Vector3(0f, 11.4f, 75.5f), 11.0f, 1.15f, matGoldTrim);

            // =========================================================
            // ISLA 3 — PLAZA DEL CAOS (TEMPLO ASEDIADO + CHECKPOINT + ENEMIGOS)
            // =========================================================
            CreateAsgardIsland("Isla 03 · Plaza del Caos", new Vector3(0f, 10f, 82f), 20f, 20f, chaosCracks: true, sparseMoss: true);
            Platformer3DCheckpoint.Create(this, new Vector3(0f, 10f, 75.5f), matCyan, matGold);

            CreateAsgardHouse(new Vector3(-7.6f, 10f, 87.5f),  155f, 0.90f, burning: true);
            CreateAsgardHouse(new Vector3( 7.6f, 10f, 87.5f), -155f, 0.90f, burning: true);
            PlaceSparseTree(new Vector3(-7.8f, 10f, 76.2f), autumn: true);
            PlaceSparseTree(new Vector3( 7.8f, 10f, 76.2f), autumn: false);

            Platformer3DEnemy.Create(this, new Vector3(-4.5f, 10f, 82.5f), 7.0f, goblin: true,  starMat: matStarGlow);
            Platformer3DEnemy.Create(this, new Vector3( 4.5f, 10f, 83.5f), 7.0f, goblin: true,  starMat: matStarGlow);
            Platformer3DEnemy.Create(this, new Vector3( 0.0f, 10f, 86.5f), 7.5f, goblin: false, starMat: matStarGlow);

            AddChest(new Vector3(-7.0f, 10f, 81.8f),  90f, CollectibleKind.Health, 3);
            AddChest(new Vector3( 7.0f, 10f, 81.8f), -90f, CollectibleKind.Armor,  3);
            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI / 3f;
                Platformer3DCollectible.Create(this, new Vector3(Mathf.Cos(ang) * 4.6f, 11.3f, 82.5f + Mathf.Sin(ang) * 4.6f), CollectibleKind.Star, matStarGlow);
            }
            Platformer3DLaunchStar.Create(this, new Vector3(0f, 11.8f, 89.8f), new Vector3(0f, 15.2f, 102.5f), 11.5f, 1.15f, matGoldTrim);

            // =========================================================
            // ISLA 4 — ESCALERA DORADA DEL REINO (ESPIRAL ASCENDENTE)
            // =========================================================
            CreateAsgardIsland("Isla 04 · Base de la Aguja Dorada", new Vector3(0f, 14f, 105f), 9.0f, 9.0f, chaosCracks: true);

            // Towering Golden Asgardian Obelisk Spire with glowing chaos core!
            var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(spire.GetComponent<Collider>());
            spire.transform.SetParent(transform, false);
            spire.transform.position = new Vector3(0f, 20.8f, 114f);
            spire.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            spire.transform.localScale = new Vector3(2.6f, 15.5f, 2.6f);
            spire.GetComponent<Renderer>().sharedMaterial = matObsidian;

            var spireTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(spireTrim.GetComponent<Collider>());
            spireTrim.transform.SetParent(transform, false);
            spireTrim.transform.position = new Vector3(0f, 29.0f, 114f);
            spireTrim.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            spireTrim.transform.localScale = new Vector3(1.2f, 3.2f, 1.2f);
            spireTrim.GetComponent<Renderer>().sharedMaterial = matGoldTrim;

            Vector3[] spiralSteps =
            {
                new Vector3( 5.5f, 15.6f, 109.5f),
                new Vector3( 7.2f, 17.4f, 114.8f),
                new Vector3( 4.2f, 19.2f, 119.8f),
                new Vector3(-2.5f, 21.0f, 121.2f),
                new Vector3(-6.8f, 22.6f, 116.8f),
                new Vector3(-4.0f, 24.0f, 124.2f),
            };
            for (int i = 0; i < spiralSteps.Length; i++)
            {
                CreateAsgardIsland($"Peldaño Dorado {i + 1}", spiralSteps[i], 4.8f, 4.8f, chaosCracks: false);
                Platformer3DCollectible.Create(this, spiralSteps[i] + Vector3.up * 1.35f, CollectibleKind.Star, matStarGlow);
            }

            // =========================================================
            // ISLA 5 — CIUDADELA DORADA DE ASGARD (META FINAL!)
            // =========================================================
            CreateAsgardIsland("Isla 05 · Ciudadela Dorada", new Vector3(0f, 25.0f, 134.5f), 16.5f, 16.5f, chaosCracks: true, sparseMoss: true);
            CreateAsgardHouse(new Vector3(0f, 25.0f, 140.4f), 0f, 1.25f, burning: false);
            CreateAsgardPillar(new Vector3(-5.8f, 25f, 138.2f), 5.2f, withFlame: true);
            CreateAsgardPillar(new Vector3( 5.8f, 25f, 138.2f), 5.2f, withFlame: true);
            CreateAsgardPillar(new Vector3(-5.8f, 25f, 130.0f), 4.0f, withFlame: true);
            CreateAsgardPillar(new Vector3( 5.8f, 25f, 130.0f), 4.0f, withFlame: true);
            PlaceSparseTree(new Vector3(-6.6f, 25f, 134.2f), autumn: true);
            PlaceSparseTree(new Vector3( 6.6f, 25f, 134.2f), autumn: true);

            AddChest(new Vector3(0f, 25f, 129.8f), 180f, CollectibleKind.ExtraLife, 5);

            var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ped.transform.SetParent(transform, false);
            ped.transform.position = new Vector3(0f, 25.55f, 135.2f);
            ped.transform.localScale = new Vector3(3.6f, 0.55f, 3.6f);
            ped.GetComponent<Renderer>().sharedMaterial = matGold;

            Platformer3DCollectible.Create(this, new Vector3(0f, 28.2f, 135.2f), CollectibleKind.GrandStar, matStarGlow);
        }

        void AddChest(Vector3 pos, float yaw, CollectibleKind reward, int stars)
        {
            TotalChests++;
            Material rewardMat = reward == CollectibleKind.ExtraLife ? matFlame : reward == CollectibleKind.Armor ? matCyan : matMoss;
            Platformer3DChest.Create(this, pos, yaw, reward, stars, matWood, matStarGlow, rewardMat);
        }

        void SpawnHeroes()
        {
            var wGo = new GameObject("Guerrero3D");
            Warrior = wGo.AddComponent<Platformer3DHero>();
            Warrior.Initialize(this, mageRole: false, respawnPos + new Vector3(-1.1f, 0f, 0f));

            var mGo = new GameObject("Mago3D");
            Mage = mGo.AddComponent<Platformer3DHero>();
            Mage.Initialize(this, mageRole: true, respawnPos + new Vector3(1.1f, 0f, 0f));
        }

        public void SetNotice(string msg, float duration = 3.0f)
        {
            notice = msg;
            noticeUntil = Time.time + duration;
        }

        public void ActivateCheckpoint(Vector3 cpPos)
        {
            respawnPos = cpPos + Vector3.up * 0.5f;
            if (Warrior) Warrior.Heal(100);
            if (Mage) Mage.Heal(100);
            BattleSoundManager.Play(BattleSfx.ChantreesBookPick, 0.90f);
            SetNotice("¡OBELISCO CHECKPOINT ACTIVADO! Salud restaurada en la Plaza del Caos.", 3.5f);
        }

        public void OnChestOpened(CollectibleKind reward)
        {
            ChestsOpened++;
            string rName = reward == CollectibleKind.ExtraLife ? "Vida Extra" : reward == CollectibleKind.Armor ? "Armadura" : "Poción de Salud";
            SetNotice($"¡Cofre abierto ({ChestsOpened}/{TotalChests})! Recompensa: {rName} + Estrellas", 2.8f);
        }

        public void OnCollectItem(CollectibleKind kind, Platformer3DHero hero)
        {
            switch (kind)
            {
                case CollectibleKind.Star:
                    Stars++;
                    BattleSoundManager.Play(BattleSfx.StarPickUp, 0.72f, 0.08f, 0.04f);
                    if (Stars % 20 == 0)
                    {
                        Lives++;
                        SetNotice($"¡{Stars} Estrellas reunidas! +1 Vida Extra ({Lives})", 3.0f);
                    }
                    break;
                case CollectibleKind.ExtraLife:
                    Lives++;
                    BattleSoundManager.Play(BattleSfx.PotionPick, 0.92f);
                    SetNotice($"¡VIDA EXTRA! Vidas actuales: {Lives}", 2.8f);
                    break;
                case CollectibleKind.Health:
                    hero.Heal(40);
                    BattleSoundManager.Play(BattleSfx.PotionPick, 0.88f);
                    SetNotice($"¡{(hero.isMage ? "Mago" : "Guerrero")} recuperó +40 HP!", 2.2f);
                    break;
                case CollectibleKind.Armor:
                    hero.AddArmor(35);
                    BattleSoundManager.Play(BattleSfx.ArmorPick, 0.90f);
                    SetNotice($"¡{(hero.isMage ? "Mago" : "Guerrero")} obtuvo +35 Armadura!", 2.2f);
                    break;
                case CollectibleKind.GrandStar:
                    Victory = true;
                    Stars += 10;
                    BattleSoundManager.Play(BattleSfx.ChantreesBookPick, 1.0f);
                    SetNotice("¡GRAN ESTRELLA DE ASGARD OBTENIDA! ¡PROTOTIPO 3D COMPLETADO!", 10f);
                    break;
            }
        }

        public void OnHeroFellIntoVoid(Platformer3DHero hero) => SpendLifeAndRespawn(hero, "¡Caíste al abismo del caos!");
        public void OnHeroDefeated(Platformer3DHero hero) => SpendLifeAndRespawn(hero, $"¡{(hero.isMage ? "Mago" : "Guerrero")} cayó en combate!");

        void SpendLifeAndRespawn(Platformer3DHero hero, string reason)
        {
            if (Victory || Defeat) return;
            Lives--;
            BattleSoundManager.Play(BattleSfx.LostArmor, 0.92f);
            if (Lives <= 0)
            {
                Lives = 0;
                Defeat = true;
                SetNotice($"{reason} Sin vidas restantes.", 10f);
                return;
            }
            hero.health = hero.maxHealth;
            hero.Teleport(respawnPos);
            hero.GrantInvulnerability(2.2f);
            if (PartnerHero) PartnerHero.Teleport(respawnPos + Vector3.right * 1.6f);
            SetNotice($"{reason} Reapareces en el obelisco (-1 vida · Quedan {Lives}).", 3.2f);
        }

        void Update()
        {
            if (BattlePauseMenu.IsPaused) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = 0; i < floatingEmbers.Count; i++)
            {
                var t = floatingEmbers[i];
                if (!t) continue;
                if (t.name.StartsWith("Nube_"))
                {
                    t.position += Vector3.right * (0.65f * dt);
                    if (t.position.x > 130f) t.position = new Vector3(-130f, t.position.y, t.position.z);
                }
                else
                {
                    t.Rotate(16f * dt, 28f * dt, 10f * dt);
                    t.position += Vector3.up * (0.55f * dt);
                    if (t.position.y > 38f) t.position = new Vector3(t.position.x, 1.5f, t.position.z);
                }
            }

            if (Victory || Defeat)
            {
                UpdateCamera(dt);
                return;
            }

            elapsedPlayTime += dt;
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame && !ActiveHero.IsLaunching)
            {
                ActiveIndex = 1 - ActiveIndex;
                SetNotice($"Controlando a {(ActiveIndex == 0 ? "Guerrero" : "Mago")}", 1.8f);
            }

            if (kb != null)
            {
                if (kb.qKey.isPressed) camYaw -= 95f * dt;
                if (kb.eKey.isPressed) camYaw += 95f * dt;
            }
            var ms = Mouse.current;
            if (ms != null && ms.rightButton.isPressed)
            {
                Vector2 delta = ms.delta.ReadValue();
                camYaw += delta.x * 0.28f;
                camPitch = Mathf.Clamp(camPitch - delta.y * 0.22f, 8f, 48f);
            }

            ActiveHero.TickActive(dt, mainCam ? mainCam.transform : null);
            PartnerHero.TickFollowPartner(dt, ActiveHero);
            UpdateCamera(dt);
        }

        void UpdateCamera(float dt)
        {
            if (!mainCam || !ActiveHero) return;
            Vector3 desiredLook = ActiveHero.transform.position + Vector3.up * 1.45f;
            camLookSmooth = Vector3.Lerp(camLookSmooth, desiredLook, 1f - Mathf.Exp(-9f * dt));

            float targetDist = ActiveHero.IsLaunching ? 16.0f : 11.4f;
            camDist = Mathf.Lerp(camDist, targetDist, 1f - Mathf.Exp(-5f * dt));

            Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0f);
            Vector3 camPos = camLookSmooth + rot * new Vector3(0f, 0f, -camDist);
            mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, camPos, 1f - Mathf.Exp(-10f * dt));
            mainCam.transform.LookAt(camLookSmooth);
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(2, 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            return t;
        }

        void EnsureGui()
        {
            if (texBg) return;
            texBg         = MakeTex(new Color(0.06f, 0.05f, 0.10f, 0.92f));
            texBorder     = MakeTex(new Color(0.88f, 0.68f, 0.24f, 0.95f));
            texTrack      = MakeTex(new Color(0.03f, 0.03f, 0.06f, 0.95f));
            texHp         = MakeTex(new Color(0.86f, 0.17f, 0.20f, 1.00f));
            texArmor      = MakeTex(new Color(0.32f, 0.74f, 0.98f, 1.00f));
            texGoldAccent = MakeTex(new Color(0.98f, 0.78f, 0.26f, 0.98f));

            titleStyle  = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(titleStyle, new Color(1.0f, 0.88f, 0.36f));
            nameStyle   = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(nameStyle, new Color(1.0f, 0.92f, 0.66f));
            heartStyle  = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(heartStyle, new Color(0.98f, 0.24f, 0.30f));
            statStyle   = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            BattleUIStyles.SetTextColor(statStyle, new Color(0.98f, 0.96f, 0.90f));
            subStyle    = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(subStyle, new Color(0.86f, 0.80f, 0.66f));
            noticeStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            BattleUIStyles.SetTextColor(noticeStyle, new Color(1.0f, 0.94f, 0.78f));
            btnStyle    = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
            BattleUIStyles.SetTextColor(btnStyle, new Color(1.0f, 0.92f, 0.68f));
        }

        void DrawFrame(Rect r, Texture2D border = null)
        {
            GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), border ?? texBorder);
            GUI.DrawTexture(r, texBg);
        }

        void OnGUI()
        {
            if (BattlePauseMenu.IsPaused || !ActiveHero) return;
            EnsureGui();

            const float vw = 1280f;
            const float vh = 720f;
            var prev = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / vw, Screen.height / vh, 1f));

            try
            {
                Rect heroBox = new Rect(16f, 16f, 326f, 92f);
                DrawFrame(heroBox);
                string heroName = ActiveHero.isMage ? "MAGO · ASGARD EN CAOS" : "GUERRERO · ASGARD EN CAOS";
                GUI.Label(new Rect(heroBox.x + 12f, heroBox.y + 8f, 224f, 22f), heroName, nameStyle);
                GUI.Label(new Rect(heroBox.x + 226f, heroBox.y + 10f, 88f, 18f), "[TAB] Cambiar", subStyle);

                Rect hpBar = new Rect(heroBox.x + 12f, heroBox.y + 34f, heroBox.width - 24f, 18f);
                GUI.DrawTexture(hpBar, texTrack);
                GUI.DrawTexture(new Rect(hpBar.x, hpBar.y, hpBar.width * Mathf.Clamp01(ActiveHero.health / 100f), hpBar.height), texHp);
                GUI.Label(new Rect(hpBar.x + 8f, hpBar.y - 1f, hpBar.width, 20f), $"VIDA  {ActiveHero.health} / {ActiveHero.maxHealth}", statStyle);

                Rect armBar = new Rect(heroBox.x + 12f, heroBox.y + 58f, heroBox.width - 24f, 12f);
                GUI.DrawTexture(armBar, texTrack);
                GUI.DrawTexture(new Rect(armBar.x, armBar.y, armBar.width * Mathf.Clamp01(ActiveHero.armor / Mathf.Max(1f, (float)ActiveHero.maxArmor)), armBar.height), texArmor);
                GUI.Label(new Rect(heroBox.x + 12f, heroBox.y + 72f, heroBox.width - 24f, 16f), $"ARMADURA  {ActiveHero.armor} / {ActiveHero.maxArmor}", subStyle);

                Rect crest = new Rect(420f, 30f, 440f, 64f);
                DrawFrame(crest, texGoldAccent);
                int showHearts = Mathf.Clamp(Lives, 0, 5);
                string hearts = showHearts > 0 ? string.Join(" ", new string('♥', showHearts).ToCharArray()) : "✕";
                GUI.Label(new Rect(crest.x + 16f, crest.y + 10f, 115f, 26f), hearts, heartStyle);
                GUI.Label(new Rect(crest.x + 112f, crest.y + 14f, 90f, 22f), $"VIDAS x{Lives}", statStyle);
                GUI.Label(new Rect(crest.x + 210f, crest.y + 14f, 90f, 22f), $"★ {Stars}", titleStyle);
                GUI.Label(new Rect(crest.x + 312f, crest.y + 14f, 116f, 22f), $"COFRES {ChestsOpened}/{TotalChests}", statStyle);
                GUI.Label(new Rect(crest.x + 16f, crest.y + 40f, crest.width - 32f, 18f), "ASGARD EN CAOS 3D  ·  Objetivo: Conquista la Gran Estrella", subStyle);

                if (Time.time < noticeUntil && !string.IsNullOrEmpty(notice))
                {
                    Rect nb = new Rect(220f, vh - 56f, 840f, 34f);
                    DrawFrame(nb);
                    GUI.Label(new Rect(nb.x + 12f, nb.y + 6f, nb.width - 24f, 22f), notice, noticeStyle);
                }

                if (Victory || Defeat)
                {
                    Rect modal = new Rect(vw * 0.5f - 250f, vh * 0.5f - 95f, 500f, 190f);
                    DrawFrame(modal);
                    GUI.Label(new Rect(modal.x + 20f, modal.y + 18f, modal.width - 40f, 30f),
                        Victory ? "¡GRAN ESTRELLA DE ASGARD OBTENIDA!" : "SIN VIDAS · FIN DEL INTENTO", titleStyle);
                    GUI.Label(new Rect(modal.x + 20f, modal.y + 60f, modal.width - 40f, 44f),
                        $"Estrellas: ★ {Stars}   ·   Cofres: {ChestsOpened}/{TotalChests}   ·   Vidas: {Lives}\nTiempo: {elapsedPlayTime:F1} s", noticeStyle);
                    if (GUI.Button(new Rect(modal.x + 42f, modal.y + 124f, 196f, 40f), "Rejugar Asgard 3D", btnStyle))
                        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    if (GUI.Button(new Rect(modal.x + 262f, modal.y + 124f, 196f, 40f), "Menú Principal", btnStyle))
                        BattleCampaignFlow.ReturnToMainMenu();
                }
            }
            finally
            {
                GUI.matrix = prev;
            }
        }
    }
}
