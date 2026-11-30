using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kingdoms.ShootEmUp.Editor
{
    public static class ShootEmUpBuilder
    {
        public const string ScenePath = "Assets/00_Scenes/ShootEmUp_03.unity";
        const string ArtFolder = "Assets/03_ShootEmUp/Art/";
        const string SciFiFolder = "Assets/07_Models/SciFiFortress/";

        // Real project 3D prefab paths
        const string Medieval = "Assets/07_Models/MedievalModular/Prefabs/";
        const string Cave = "Assets/07_Models/CuevaModular/Prefabs/";
        const string Nature = "Assets/07_Models/NaturalezaModular/Prefabs/";

        // Real textured materials + custom URP Sci-Fi shader materials
        static Material stoneGroundMat, mossRockMat, caveWallMat, caveGroundMat, caveTopMat;
        static Material sciFiHullMat, sciFiHullRedMat, sciFiTrimMat, sciFiForcefieldMat, sciFiGateFieldMat, sciFiSkyMat;
        static Material ladderMat, turretBarrel, serpentGold;
        static Material animalShot, valkyrieShot, enemyShot, goldAccent, portalCyan, coreMat, flightAura;

        static GameObject sciFiTowerFbx, sciFiArchFbx, sciFiTurretFbx, sciFiDroneFbx, sciFiGunshipFbx, sciFiCoreFbx;
        static int toadDroneSpawnCounter, toadGunnerSpawnCounter;

        [MenuItem("Battle in Kingdoms/Nivel 3/Crear nivel 3 (Shoot 'em up + Beat 'em up)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Sal de Play Mode antes de crear el Nivel 3.");
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            BuildInternal();
        }

        public static void BuildInternal()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Ensure Character 3 (Animal Ágil), Character 4 (Valkiria) & 4 Enemy Toad aerial shooter prefabs are ready
            Characters34Setup.SetupAll(silent: true);
            EnemyToadSetup.SetupAll(silent: true);
            toadDroneSpawnCounter = 0;
            toadGunnerSpawnCounter = 0;

            EnsureFolder(ArtFolder.TrimEnd('/'));
            BuildMaterials();
            ConfigureSciFiModels();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Sci-Fi twilight/cyber fortress lighting
            var sun = new GameObject("Luz Fortaleza Sci-Fi").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.65f;
            sun.color = new Color(0.92f, 0.96f, 1.0f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(32f, -26f, 0f);

            var rim = new GameObject("Luz de Relleno Neón").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.65f;
            rim.color = new Color(0.32f, 0.72f, 1.0f);
            rim.transform.rotation = Quaternion.Euler(14f, 145f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.42f, 0.56f);

            var manager = new GameObject("Nivel 3 · Fortaleza Aérea Sci-Fi").AddComponent<ShootEmUpManager>();
            manager.animalShotMat = animalShot;
            manager.valkyrieShotMat = valkyrieShot;
            manager.enemyShotMat = enemyShot;
            manager.accentGoldMat = goldAccent;
            manager.flightAuraMat = flightAura;

            var hud = manager.gameObject.AddComponent<ShootEmUpHUD>();
            hud.manager = manager;

            // Photon Fusion NetworkObject for Online Co-op (baked AFTER first SaveScene so scene hash != 0!)
            var network = new GameObject("Estado compartido Nivel 3");
            var netObj = network.AddComponent<NetworkObject>();
            network.AddComponent<ShootEmUpNetworkWorld>();

            // Camera
            var camObj = new GameObject("Cámara Nivel 3");
            var cam = camObj.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 35f;
            cam.farClipPlane = 340f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.04f, 0.11f);
            camObj.AddComponent<AudioListener>();
            var camCtrl = camObj.AddComponent<ShootEmUpCamera>();
            camCtrl.manager = manager;
            manager.levelCamera = camCtrl;
            camObj.transform.position = new Vector3(4.5f, 4.2f, -19.5f);

            // ONLY Animal Ágil (Character 3) & Valkiria (Character 4) in Level 3!
            HeroArchetype[] roster = { HeroArchetype.AgileAnimal, HeroArchetype.Valkyrie };
            manager.heroes = new ShootEmUpHero[2];
            for (int i = 0; i < 2; i++)
            {
                string label = i == 0 ? "Animal Ágil" : "Valkiria";
                var hObj = new GameObject($"Jugador {i + 1} · {label}");
                hObj.transform.position = new Vector3(i == 0 ? 2.2f : 4.6f, 0.15f, 0f);
                var cc = hObj.AddComponent<CharacterController>();
                cc.height = 1.90f;
                cc.radius = 0.40f;
                cc.center = new Vector3(0f, 0.95f, 0f);
                cc.stepOffset = 0.35f;
                cc.skinWidth = 0.03f;
                var hero = hObj.AddComponent<ShootEmUpHero>();
                hero.id = i;
                hero.archetype = roster[i];
                manager.heroes[i] = hero;
            }

            BuildBackdrop();
            BuildSection1_EntranceBeatEmUp();
            BuildSection2_SciFiForgottenWorldsFlight();
            BuildSection3_LegendaryWingsChamber(manager);
            BuildSection4_SciFiAerialCanyon();
            BuildSection5_DoubleFrontTrench();
            BuildSection6_SciFiReactorCore();
            BuildSection7_FinalSanctuaryOnFoot();
            BuildSection8_FinalFlightAndDragonBoss();

            // Save scene & refresh AssetDatabase so Unity registers the scene GUID, then reopen and bake Photon Fusion cleanly!
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var netWorld = Object.FindAnyObjectByType<ShootEmUpNetworkWorld>();
            if (netWorld)
            {
                var bakedObj = netWorld.GetComponent<NetworkObject>();
                new NetworkObjectBaker().Bake(netWorld.gameObject);
                if (bakedObj)
                {
                    bakedObj.SortKey = 0x03000001u;
                    EditorUtility.SetDirty(bakedObj);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            // Ensure ShootEmUp_03.unity is registered in Build Settings so Photon Fusion SceneRef works!
            if (!EditorBuildSettings.scenes.Any(s => s.path == ScenePath))
            {
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) })
                    .ToArray();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("NIVEL3_SHOOTEMUP_BUILD_PASS (450m Sci-Fi · Animal+Valkiria · Photon Fusion baked OK) -> " + ScenePath);
        }

        [MenuItem("Battle in Kingdoms/Nivel 3/Compilar ejecutable online Nivel 3 (2 jugadores)")]
        public static void BuildOnlinePlayer()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Sal de Play Mode antes de compilar.");
                return;
            }
            BuildInternal();
            string outDir = "Builds/Nivel3_Online";
            Directory.CreateDirectory(outDir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir + "/Nivel3_Online.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            Debug.Log($"NIVEL3_ONLINE_BUILD -> {report.summary.result} (errors={report.summary.totalErrors}) en {outDir}/Nivel3_Online.exe");
        }

        static Material LoadMatOrFallback(string path, Material fallback)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            return m ? m : fallback;
        }

        static Material ShaderMat(string name, string shaderName)
        {
            string path = ArtFolder + name + ".mat";
            var sh = Shader.Find(shaderName);
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            return m;
        }

        static void BuildMaterials()
        {
            var stoneFallback = Mat("N3_StoneFallback", new Color(0.42f, 0.45f, 0.48f), 0.1f, 0.2f);
            stoneGroundMat = LoadMatOrFallback("Assets/07_Models/MedievalModular/Materiales/Ground.mat", stoneFallback);
            mossRockMat = LoadMatOrFallback("Assets/07_Models/MedievalModular/Materiales/MossNRock.001.mat", stoneGroundMat);
            caveWallMat = LoadMatOrFallback("Assets/07_Models/CuevaModular/Materiales/T_CaveSetWall01.mat", stoneGroundMat);
            caveGroundMat = LoadMatOrFallback("Assets/07_Models/CuevaModular/Materiales/T_CaveSetGround.mat", stoneGroundMat);
            caveTopMat = LoadMatOrFallback("Assets/07_Models/CuevaModular/Materiales/T_CaveSetTop.mat", caveWallMat);

            // Custom URP Sci-Fi Shaders!
            sciFiHullMat = ShaderMat("N3_SciFiHull", "Kingdoms/SciFiHullGrid");
            sciFiHullMat.SetColor("_BaseColor", new Color(0.12f, 0.17f, 0.26f, 1f));
            sciFiHullMat.SetColor("_PanelColor", new Color(0.22f, 0.30f, 0.42f, 1f));
            sciFiHullMat.SetColor("_GlowColor", new Color(0.10f, 0.92f, 1.0f, 1f));
            sciFiHullMat.SetColor("_RimColor", new Color(0.20f, 0.75f, 1.0f, 1f));
            sciFiHullMat.SetFloat("_GridScale", 0.72f);
            sciFiHullMat.SetFloat("_GlowIntensity", 1.85f);
            EditorUtility.SetDirty(sciFiHullMat);

            sciFiHullRedMat = ShaderMat("N3_SciFiHullCrimson", "Kingdoms/SciFiHullGrid");
            sciFiHullRedMat.SetColor("_BaseColor", new Color(0.18f, 0.12f, 0.20f, 1f));
            sciFiHullRedMat.SetColor("_PanelColor", new Color(0.28f, 0.18f, 0.28f, 1f));
            sciFiHullRedMat.SetColor("_GlowColor", new Color(1.0f, 0.22f, 0.40f, 1f));
            sciFiHullRedMat.SetColor("_RimColor", new Color(1.0f, 0.36f, 0.55f, 1f));
            sciFiHullRedMat.SetFloat("_GridScale", 0.75f);
            sciFiHullRedMat.SetFloat("_GlowIntensity", 2.0f);
            EditorUtility.SetDirty(sciFiHullRedMat);

            sciFiTrimMat = Mat("N3_SciFiTrim", new Color(0.36f, 0.44f, 0.54f), 0.85f, 0.55f);

            sciFiForcefieldMat = ShaderMat("N3_SciFiForcefield", "Kingdoms/SciFiForcefield");
            sciFiForcefieldMat.SetColor("_BaseColor", new Color(0.10f, 0.88f, 1.0f, 0.36f));
            sciFiForcefieldMat.SetColor("_RimColor", new Color(0.55f, 0.98f, 1.0f, 1.0f));
            sciFiForcefieldMat.SetFloat("_ScanDensity", 12f);
            sciFiForcefieldMat.SetFloat("_Speed", 2.8f);
            EditorUtility.SetDirty(sciFiForcefieldMat);

            sciFiGateFieldMat = ShaderMat("N3_SciFiGateField", "Kingdoms/SciFiForcefield");
            sciFiGateFieldMat.SetColor("_BaseColor", new Color(1.0f, 0.18f, 0.34f, 0.44f));
            sciFiGateFieldMat.SetColor("_RimColor", new Color(1.0f, 0.60f, 0.45f, 1.0f));
            sciFiGateFieldMat.SetFloat("_ScanDensity", 14f);
            sciFiGateFieldMat.SetFloat("_Speed", 3.4f);
            EditorUtility.SetDirty(sciFiGateFieldMat);

            sciFiSkyMat = ShaderMat("N3_SciFiSky", "Kingdoms/SciFiSpaceHorizon");
            EditorUtility.SetDirty(sciFiSkyMat);

            ladderMat = Mat("N3_Ladder", new Color(0.84f, 0.72f, 0.48f), 0.35f, 0.4f);
            turretBarrel = Mat("N3_TurretBarrel", new Color(0.74f, 0.80f, 0.88f), 0.82f, 0.55f);
            serpentGold = Mat("N3_SerpentGold", new Color(0.90f, 0.72f, 0.16f), 0.35f, 0.42f);

            animalShot = EmissiveMat("N3_AnimalShot", new Color(0.24f, 0.96f, 0.52f), new Color(0.32f, 1.35f, 0.65f) * 2.1f);
            valkyrieShot = EmissiveMat("N3_ValkyrieShot", new Color(1.0f, 0.86f, 0.32f), new Color(1.55f, 1.15f, 0.35f) * 2.2f);
            enemyShot = EmissiveMat("N3_EnemyShot", new Color(1.0f, 0.22f, 0.14f), new Color(1.7f, 0.35f, 0.12f) * 2.2f);
            goldAccent = EmissiveMat("N3_GoldAccent", new Color(1.0f, 0.82f, 0.24f), new Color(1.4f, 0.95f, 0.2f) * 1.6f);
            portalCyan = EmissiveMat("N3_PortalCyan", new Color(0.18f, 0.88f, 1.0f), new Color(0.25f, 1.15f, 1.5f) * 2.0f);
            coreMat = EmissiveMat("N3_FortressCore", new Color(0.95f, 0.18f, 0.35f), new Color(1.8f, 0.22f, 0.45f) * 2.4f);

            flightAura = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "N3_FlightAura.mat");
            if (!flightAura)
            {
                flightAura = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(flightAura, ArtFolder + "N3_FlightAura.mat");
            }
            flightAura.SetFloat("_Surface", 1f);
            flightAura.SetFloat("_Blend", 0f);
            flightAura.SetColor("_BaseColor", new Color(1f, 0.84f, 0.25f, 0.22f));
            flightAura.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            flightAura.renderQueue = 3000;
            EditorUtility.SetDirty(flightAura);
        }

        static void ConfigureSciFiModels()
        {
            string[] names = { "SciFi_Tower", "SciFi_Arch", "SciFi_Turret", "SciFi_Drone", "SciFi_Gunship", "SciFi_Core" };
            foreach (var n in names)
            {
                string path = SciFiFolder + n + ".fbx";
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!imp) continue;
                imp.importCameras = false;
                imp.importLights = false;
                imp.bakeAxisConversion = true;
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SciFi_Hull"),
                    n == "SciFi_Core" || n == "SciFi_Gunship" ? sciFiHullRedMat : sciFiHullMat);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SciFi_Trim"), sciFiTrimMat);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SciFi_Glow"), portalCyan);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SciFi_Core"), coreMat);
                imp.SaveAndReimport();
            }

            sciFiTowerFbx = LoadPrefab(SciFiFolder + "SciFi_Tower.fbx");
            sciFiArchFbx = LoadPrefab(SciFiFolder + "SciFi_Arch.fbx");
            sciFiTurretFbx = LoadPrefab(SciFiFolder + "SciFi_Turret.fbx");
            sciFiDroneFbx = LoadPrefab(SciFiFolder + "SciFi_Drone.fbx");
            sciFiGunshipFbx = LoadPrefab(SciFiFolder + "SciFi_Gunship.fbx");
            sciFiCoreFbx = LoadPrefab(SciFiFolder + "SciFi_Core.fbx");
        }

        // ---------------- SCENIC SCI-FI COSMIC SKYLINE + DISTANT CITADEL SILHOUETTES ----------------
        static void BuildBackdrop()
        {
            var root = new GameObject("Fondo · Horizonte Sci-Fi y Montañas").transform;

            // Custom URP Sci-Fi Nebula & Cyber Horizon backdrop wall spanning the full 860m+ level!
            var skyWall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            skyWall.name = "Horizonte Espacial Sci-Fi";
            Object.DestroyImmediate(skyWall.GetComponent<Collider>());
            skyWall.transform.SetParent(root, false);
            skyWall.transform.position = new Vector3(440f, 10f, 52f);
            skyWall.transform.localScale = new Vector3(1060f, 44f, 1f);
            skyWall.GetComponent<Renderer>().sharedMaterial = sciFiSkyMat;

            // Cyber metallic lower trench floor
            Box(root, "Fosa inferior Sci-Fi", new Vector3(440f, -6.2f, 24f), new Vector3(1040f, 1.2f, 54f), sciFiHullMat, false);

            // Layered distant Sci-Fi Citadel Skyline (two parallax depth rows across 920m!)
            for (int i = 0; i < 42; i++)
            {
                float x = -6f + i * 23f;
                if (sciFiTowerFbx)
                {
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Ciudadela fondo A {i + 1:00}",
                        new Vector3(x, -5.6f, 22f + (i % 2) * 4f),
                        new Vector3(7.5f, 13f + (i % 3) * 4.5f, 4.8f), 0f);
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Ciudadela fondo B {i + 1:00}",
                        new Vector3(x + 11.5f, -5.6f, 34f + (i % 3) * 3f),
                        new Vector3(10.5f, 18f + ((i + 1) % 4) * 4.2f, 6.2f), 0f);
                }
            }
        }

        // ---------------- TRAMO 1: ENTRADA A PIE (X = 0..48 · FORTALEZA HÍBRIDA + TÚNEL AGACHADO) ----------------
        static void BuildSection1_EntranceBeatEmUp()
        {
            var root = new GameObject("01 · Entrada Beat em up").transform;

            // Main runway with a short jumpable trench gap at X=19..21.5 so pitfall danger exists cleanly too!
            Box(root, "Suelo entrada A", new Vector3(8.0f, -1.0f, 0f), new Vector3(22f, 2.0f, 3.8f), stoneGroundMat, true);
            Box(root, "Suelo entrada B", new Vector3(34.5f, -1.0f, 0f), new Vector3(27f, 2.0f, 3.8f), sciFiHullMat, true);
            Box(root, "Límite izquierdo", new Vector3(-2.5f, 4f, 0f), new Vector3(1f, 10f, 4f), caveWallMat, true).GetComponent<Renderer>().enabled = false;

            // Glowing bridge rim under the sci-fi docking deck
            Box(root, "Conduit pista entrada", new Vector3(34.5f, -0.05f, -1.92f), new Vector3(26.5f, 0.16f, 0.08f), portalCyan, false);

            var tower = LoadPrefab(Medieval + "Torres/Tower.prefab");
            var wall1 = LoadPrefab(Medieval + "Modulos/Wall1.prefab");
            var doorWall = LoadPrefab(Medieval + "Modulos/DoorWall.prefab");
            var winWall = LoadPrefab(Medieval + "Modulos/WindowWall.prefab");
            var lamp = LoadPrefab(Medieval + "Faroles/Lamp.prefab");
            var crate = LoadPrefab(Medieval + "Decoracion/Crate1.prefab");
            var rockA = LoadPrefab(Medieval + "Terreno/RockA.prefab");
            var crystal1 = LoadPrefab(Nature + "Cristales/Crystel1.prefab");

            PlaceFittedPrefab(tower, root, "Torre izquierda entrada", new Vector3(-2.8f, -0.5f, 3.3f), new Vector3(5.6f, 10.5f, 5.6f), 0f);
            PlaceFittedPrefab(wall1, root, "Muralla entrada 1", new Vector3(4.5f, -0.2f, 3.6f), new Vector3(2.2f, 5.2f, 6.5f), 90f);
            PlaceFittedPrefab(doorWall, root, "Portón entrada", new Vector3(11.0f, -0.2f, 3.6f), new Vector3(2.2f, 5.2f, 6.5f), 90f);
            PlaceFittedPrefab(winWall, root, "Muralla transición", new Vector3(17.5f, -0.2f, 3.6f), new Vector3(2.2f, 5.2f, 6.5f), 90f);

            // Transition into Sci-Fi Docking Bay at right half of Section 1!
            if (sciFiTowerFbx)
            {
                PlaceFittedPrefab(sciFiTowerFbx, root, "Torre Sci-Fi entrada A", new Vector3(27.0f, -0.5f, 4.2f), new Vector3(6.8f, 9.2f, 4.2f), 0f);
                PlaceFittedPrefab(sciFiTowerFbx, root, "Torre Sci-Fi portal 1", new Vector3(45.5f, -0.5f, 4.4f), new Vector3(7.2f, 11.4f, 4.6f), 0f);
            }
            if (sciFiArchFbx)
                PlaceFittedPrefab(sciFiArchFbx, root, "Viga hangar entrada", new Vector3(36.0f, 5.6f, 2.5f), new Vector3(12f, 3.0f, 3.2f), 0f);

            foreach (float lx in new[] { 3.5f, 14.5f, 26.5f, 39.5f })
                PlaceFittedPrefab(lamp, root, $"Farol entrada {lx:F0}", new Vector3(lx, 0f, 2.1f), new Vector3(1.2f, 3.4f, 1.2f), 0f);

            PlaceFittedPrefab(crate, root, "Caja 1", new Vector3(6.2f, 0f, 1.6f), new Vector3(1.2f, 1.1f, 1.2f), 15f);
            PlaceFittedPrefab(rockA, root, "Roca base 1", new Vector3(4f, -4.6f, 0.6f), new Vector3(5.8f, 3.8f, 4.4f), 15f);
            PlaceFittedPrefab(rockA, root, "Roca base 2", new Vector3(13f, -4.6f, 0.6f), new Vector3(5.8f, 3.8f, 4.4f), 45f);

            // Elevated platform over the trench gap
            Box(root, "Plataforma sobre fosa", new Vector3(19.5f, 2.2f, 0f), new Vector3(5.4f, 0.45f, 2.6f), sciFiTrimMat, true);
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(19.8f, 3.0f, 0f));

            // Low Sci-Fi beam (1.42 m clearance -> requires crouching S/↓ to pass cleanly underneath!)
            Box(root, "Viga baja Sci-Fi (agacharse S)", new Vector3(30.5f, 2.12f, 0f), new Vector3(5.8f, 1.40f, 3.1f), sciFiHullMat, true);
            Box(root, "Plataforma sobre viga", new Vector3(30.5f, 2.90f, 0f), new Vector3(6.2f, 0.25f, 3.2f), sciFiTrimMat, true);
            SpawnPickup(root, PickupKind.Star, new Vector3(29.0f, 0.65f, 0f));
            SpawnPickup(root, PickupKind.Star, new Vector3(30.5f, 0.65f, 0f));
            SpawnPickup(root, PickupKind.Star, new Vector3(32.0f, 0.65f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(39.0f, 0.85f, 0f));

            PlaceFittedPrefab(crystal1, root, "Cristal energía izq", new Vector3(41.8f, 0f, 1.5f), new Vector3(1.1f, 2.1f, 1.1f), 15f);

            SpawnGroundEnemy(root, "Guardia entrada 1", "VillageEnemy1Visual", new Vector3(13.0f, 0.05f, 0f), 45, false);
            SpawnGroundEnemy(root, "Duende entrada 1", "VillageGoblinVisual", new Vector3(24.5f, 0.05f, 0f), 40, false);
            SpawnGroundEnemy(root, "Lanzabombas entrada", "VillageBomber1Visual", new Vector3(27.0f, 0.05f, 0f), 50, false);
            SpawnGroundEnemy(root, "Guardia entrada 2", "VillageEnemy1Visual", new Vector3(36.0f, 0.05f, 0f), 50, false);
            SpawnGroundEnemy(root, "Duende entrada 2", "VillageGoblinVisual", new Vector3(40.2f, 0.05f, 0f), 45, false);

            // Flight Portal Gate 01 + OnFoot stopper wall behind it
            var stopWall = Box(root, "Barrera borde portal 1", new Vector3(47.4f, 4.5f, 0f), new Vector3(0.8f, 11f, 4f), sciFiForcefieldMat, true);
            SpawnModeGate(root, "Punto de Vuelo 01", ModeGateKind.FlightStart, new Vector3(44f, 0.05f, 0f),
                flightEndX: 228f, flightBaseY: 5.4f, stopperWall: stopWall);
        }

        // ---------------- TRAMO 2: ASALTO AÉREO SCI-FI 360° (X = 48..228 · CON EMBOSCADAS POR DETRÁS!) ----------------
        static void BuildSection2_SciFiForgottenWorldsFlight()
        {
            var root = new GameObject("02 · Perímetro Sci-Fi 360 (Forgotten Worlds)").transform;

            (float x, float w, float topY, bool turret)[] towers =
            {
                (58f, 6.8f, 2.0f, true),
                (68f, 7.6f, 3.4f, true),
                (82f, 6.2f, 1.9f, false),
                (92f, 7.6f, 4.1f, true),
                (103f, 6.4f, 2.5f, true),
                (118f, 7.2f, 3.0f, true),
                (128f, 8.0f, 4.3f, true),
                (144f, 6.6f, 2.1f, false),
                (154f, 7.6f, 3.6f, true),
                (167f, 6.8f, 2.6f, true),
                (180f, 8.2f, 4.0f, true),
                (194f, 7.2f, 2.4f, true),
                (206f, 7.4f, 3.7f, true),
                (218f, 6.8f, 2.2f, false),
            };

            foreach (var t in towers)
            {
                float h = t.topY + 4.8f;
                Box(root, $"Colisión torre Sci-Fi {t.x:F0}", new Vector3(t.x, t.topY - h * 0.5f, 0f), new Vector3(t.w * 0.92f, h, 2.6f), sciFiHullMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiTowerFbx;
                if (sciFiTowerFbx)
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Torre Sci-Fi {t.x:F0}", new Vector3(t.x, -4.8f, 0f), new Vector3(t.w, h, 3.4f), 0f);

                if (t.turret)
                    SpawnFortressTurret(root, $"Torreta Sci-Fi {t.x:F0}", new Vector3(t.x, t.topY + 0.55f, 0f));
            }

            foreach (float ax in new[] { 78f, 136f, 190f })
            {
                Box(root, $"Colisión arco Sci-Fi {ax:F0}", new Vector3(ax, 10.6f, 0f), new Vector3(11.0f, 2.3f, 2.8f), sciFiHullMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiArchFbx;
                if (sciFiArchFbx)
                    PlaceFittedPrefab(sciFiArchFbx, root, $"Arco Hangar Sci-Fi {ax:F0}", new Vector3(ax, 9.1f, 0f), new Vector3(11.8f, 3.1f, 3.4f), 0f);
            }

            // Frontal Sci-Fi Interceptor Drones
            foreach (float sx in new[] { 64f, 67f, 70f, 108f, 111f, 114f, 150f, 153f, 156f, 188f, 191f, 194f })
                SpawnSkyDrone(root, $"Dron Frontal {sx:F0}", new Vector3(sx, 6.2f + ((int)sx % 3 - 1) * 1.15f, 0f), attackFromBehind: false);

            // REAR-AMBUSH Pursuer Drones swooping in from BEHIND (left side of screen!) — forces 360° spinning!
            foreach (float rx in new[] { 86f, 88f, 90f, 134f, 136f, 138f, 178f, 180f, 182f })
                SpawnSkyDrone(root, $"Perseguidor Trasero {rx:F0}", new Vector3(rx, 5.4f + ((int)rx % 3 - 1) * 1.3f, 0f), attackFromBehind: true);

            // Frontal + Rear-Flank Armored Gunships!
            SpawnSkyGunner(root, "Cañonero Frontal 1", new Vector3(98f, 6.8f, 0f), attackFromBehind: false);
            SpawnSkyGunner(root, "Cañonero Retaguardia 1", new Vector3(152f, 5.8f, 0f), attackFromBehind: true);
            SpawnSkyGunner(root, "Cañonero Frontal 2", new Vector3(204f, 6.8f, 0f), attackFromBehind: false);

            for (int i = 0; i < 24; i++)
                SpawnPickup(root, PickupKind.Star, new Vector3(54f + i * 7.0f, 5.4f + Mathf.Sin(i * 0.85f) * 2.4f, 0f));

            SpawnPickup(root, PickupKind.Health, new Vector3(84f, 6.4f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(124f, 7.2f, 0f));
            // Strictly 1 Extra Life per character in the Flight sections: Animal Ágil here in Flight Stretch 2!
            SpawnPickup(root, PickupKind.AnimalLife, new Vector3(148f, 7.6f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(208f, 5.5f, 0f));

            SpawnModeGate(root, "Zona de Aterrizaje", ModeGateKind.LandingZone, new Vector3(228f, 0.05f, 0f), setsCheckpoint: true);
        }

        // ---------------- TRAMO 3: CÁMARA CERRADA + 4 ESCALERAS (X = 228..320 · LEGENDARY WINGS) ----------------
        static void BuildSection3_LegendaryWingsChamber(ShootEmUpManager manager)
        {
            var root = new GameObject("03 · Cámara Cerrada (Legendary Wings)").transform;

            var caveWall1 = LoadPrefab(Cave + "Paredes/S_CaveWall01_11.prefab");
            var caveWall2 = LoadPrefab(Cave + "Paredes/S_CaveWall02_12.prefab");
            var caveWall3 = LoadPrefab(Cave + "Paredes/S_CaveWall03_13.prefab");
            var caveCol = LoadPrefab(Cave + "Columnas/S_CaveRockColumn_3.prefab");
            var caveTop1 = LoadPrefab(Cave + "Techo/S_CaveTopSpears01_7.prefab");
            var caveTop2 = LoadPrefab(Cave + "Techo/S_CaveTopSpears02_8.prefab");
            var caveRock = LoadPrefab(Cave + "Rocas/S_CaveRock01_0.prefab");
            var lamp2 = LoadPrefab(Medieval + "Faroles/Lamp2.prefab");
            var crystal2 = LoadPrefab(Nature + "Cristales/Crystel2.prefab");

            const float shift = 20f; // shifted cleanly from 208..298 -> 228..318
            Box(root, "Fondo sólido cámara", new Vector3(253f + shift, 5.6f, 2.8f), new Vector3(94f, 13f, 0.8f), sciFiHullMat, false);
            Box(root, "Techo cámara", new Vector3(253f + shift, 11.7f, 0f), new Vector3(94f, 0.8f, 3.6f), caveTopMat, true);
            Box(root, "Piso 1 (Base)", new Vector3(253f + shift, -0.8f, 0f), new Vector3(94f, 1.6f, 3.6f), caveGroundMat, true);
            Box(root, "Muro entrada cámara", new Vector3(206.0f + shift, 5.5f, 0f), new Vector3(0.8f, 12f, 4f), sciFiHullMat, true).GetComponent<Renderer>().enabled = false;

            Box(root, "Piso 2 · A", new Vector3(215.5f + shift, 3.6f, 0f), new Vector3(13.5f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Piso 2 · B", new Vector3(243.0f + shift, 3.6f, 0f), new Vector3(34.0f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Piso 2 · C", new Vector3(271.0f + shift, 3.6f, 0f), new Vector3(14.5f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Piso 2 · D", new Vector3(289.5f + shift, 3.6f, 0f), new Vector3(15.5f, 0.45f, 3.2f), sciFiHullMat, true);

            Box(root, "Piso 3 · A", new Vector3(225.0f + shift, 7.4f, 0f), new Vector3(30.5f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Piso 3 · B", new Vector3(261.0f + shift, 7.4f, 0f), new Vector3(34.5f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Piso 3 · C", new Vector3(288.0f + shift, 7.4f, 0f), new Vector3(12.5f, 0.45f, 3.2f), sciFiHullMat, true);

            Box(root, "Dintel agachado cámara", new Vector3(250.5f + shift, 2.25f, 0f), new Vector3(7.0f, 1.65f, 3.1f), sciFiHullMat, true);
            SpawnPickup(root, PickupKind.Star, new Vector3(248.5f + shift, 0.65f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(250.5f + shift, 0.72f, 0f));
            SpawnPickup(root, PickupKind.Star, new Vector3(252.5f + shift, 0.65f, 0f));

            var walls = new[] { caveWall1, caveWall2, caveWall3 };
            for (int i = 0; i < 12; i++)
            {
                float wx = 210f + shift + i * 8f;
                PlaceFittedPrefab(walls[i % walls.Length], root, $"Pared cueva {i + 1:00}", new Vector3(wx, -0.4f, 2.0f), new Vector3(9.2f, 12.2f, 2.2f), 0f);
                PlaceFittedPrefab(i % 2 == 0 ? caveTop1 : caveTop2, root, $"Estalactitas techo {i + 1:00}", new Vector3(wx, 10.1f, 0.6f), new Vector3(8.2f, 1.7f, 2.8f), 0f);
            }

            for (float cx = 212f + shift; cx <= 294f + shift; cx += 10.5f)
            {
                PlaceFittedPrefab(caveCol, root, $"Columna roca {cx:F0}", new Vector3(cx, 0f, 1.5f), new Vector3(1.6f, 11.4f, 1.6f), cx * 11f);
                PlaceFittedPrefab(lamp2, root, $"Farol cámara {cx:F0}", new Vector3(cx + 2.2f, 0f, 1.4f), new Vector3(1.1f, 2.8f, 1.1f), 0f);
            }

            PlaceFittedPrefab(caveRock, root, "Roca cámara A", new Vector3(220f + shift, 0f, 1.3f), new Vector3(2.2f, 1.3f, 1.8f), 20f);
            PlaceFittedPrefab(caveRock, root, "Roca cámara B", new Vector3(269f + shift, 0f, 1.3f), new Vector3(2.4f, 1.4f, 1.8f), -35f);
            PlaceFittedPrefab(crystal2, root, "Cristal cámara P2", new Vector3(230f + shift, 3.82f, 1.3f), new Vector3(1.0f, 1.8f, 1.0f), 10f);
            PlaceFittedPrefab(crystal2, root, "Cristal cámara P3", new Vector3(215f + shift, 7.62f, 1.3f), new Vector3(1.1f, 2.0f, 1.1f), -20f);

            SpawnLadder(root, "Escalera Piso 1-2 (Oeste)", new Vector3(224f + shift, 0f, 0f), 4.0f);
            SpawnLadder(root, "Escalera Piso 2-3 (Centro-Oeste)", new Vector3(242f + shift, 3.8f, 0f), 4.0f);
            SpawnLadder(root, "Escalera Piso 1-2 (Centro-Este)", new Vector3(262f + shift, 0f, 0f), 4.0f);
            SpawnLadder(root, "Escalera Piso 1-3 (Este)", new Vector3(280f + shift, 0f, 0f), 7.8f);

            SpawnChamberSerpent(root, "Serpiente P2 · A", new Vector3(218f + shift, 4.45f, 0f));
            SpawnChamberSerpent(root, "Serpiente P2 · B", new Vector3(236f + shift, 4.45f, 0f));
            SpawnChamberSerpent(root, "Serpiente P2 · C", new Vector3(254f + shift, 4.45f, 0f));
            SpawnChamberSerpent(root, "Serpiente P2 · D", new Vector3(272f + shift, 4.45f, 0f));
            SpawnChamberSerpent(root, "Serpiente P3 · A", new Vector3(220f + shift, 8.25f, 0f));
            SpawnChamberSerpent(root, "Serpiente P3 · B", new Vector3(249f + shift, 8.25f, 0f));
            SpawnChamberSerpent(root, "Serpiente P3 · C", new Vector3(272f + shift, 8.25f, 0f));

            SpawnGroundEnemy(root, "Guardia cámara P1 A", "VillageEnemy1Visual", new Vector3(232f + shift, 0.05f, 0f), 55, true);
            SpawnGroundEnemy(root, "Duende cámara P1", "VillageGoblinVisual", new Vector3(244f + shift, 0.05f, 0f), 45, true);
            SpawnGroundEnemy(root, "Lanzabombas cámara P1", "VillageBomberVisual", new Vector3(270f + shift, 0.05f, 0f), 55, true);
            SpawnGroundEnemy(root, "Guardia cámara P2", "VillageEnemy1Visual", new Vector3(246f + shift, 3.85f, 0f), 55, true);
            SpawnGroundEnemy(root, "Lanzabombas cámara P2", "VillageBomber1Visual", new Vector3(268f + shift, 3.85f, 0f), 55, true);

            SpawnPickup(root, PickupKind.Health, new Vector3(216f + shift, 0.85f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(216f + shift, 4.65f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(286f + shift, 8.45f, 0f));

            var gate = Box(root, "Compuerta fuerza cámara", new Vector3(290f + shift, 2.0f, 0f), new Vector3(0.55f, 4.2f, 3.2f), sciFiGateFieldMat, true);
            manager.chamberGate = gate.transform;

            var stopWall2 = Box(root, "Barrera borde portal 2", new Vector3(297.6f + shift, 4.5f, 0f), new Vector3(0.8f, 11f, 4f), sciFiForcefieldMat, true);
            SpawnModeGate(root, "Punto de Vuelo 02", ModeGateKind.FlightStart, new Vector3(294f + shift, 0.05f, 0f),
                flightEndX: 634f, flightBaseY: 5.4f, stopperWall: stopWall2);
        }

        // ---------------- TRAMO 4: CAÑÓN ORBITAL SCI-FI 360° (X = 320..468 · ATAQUES FRONTALES Y TRASEROS) ----------------
        static void BuildSection4_SciFiAerialCanyon()
        {
            var root = new GameObject("04 · Cañón Orbital Sci-Fi 360").transform;

            (float x, float w, float topY, bool turret)[] canyonTowers =
            {
                (334f, 7.2f, 2.6f, true),
                (348f, 7.6f, 3.8f, true),
                (366f, 6.8f, 2.2f, true),
                (382f, 8.0f, 4.1f, true),
                (398f, 7.0f, 2.8f, true),
                (414f, 7.8f, 3.6f, true),
                (432f, 7.2f, 2.5f, true),
                (450f, 8.2f, 4.0f, true),
            };

            foreach (var t in canyonTowers)
            {
                float h = t.topY + 4.8f;
                Box(root, $"Colisión torre cañón {t.x:F0}", new Vector3(t.x, t.topY - h * 0.5f, 0f), new Vector3(t.w * 0.92f, h, 2.6f), sciFiHullRedMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiTowerFbx;
                if (sciFiTowerFbx)
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Torre Sci-Fi cañón {t.x:F0}", new Vector3(t.x, -4.8f, 0f), new Vector3(t.w, h, 3.4f), 0f);
                if (t.turret)
                    SpawnFortressTurret(root, $"Torreta cañón {t.x:F0}", new Vector3(t.x, t.topY + 0.55f, 0f));
            }

            foreach (float ax in new[] { 356f, 404f, 444f })
            {
                Box(root, $"Colisión arco cañón {ax:F0}", new Vector3(ax, 10.5f, 0f), new Vector3(12.6f, 2.4f, 2.8f), sciFiHullRedMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiArchFbx;
                if (sciFiArchFbx)
                    PlaceFittedPrefab(sciFiArchFbx, root, $"Arco Sci-Fi cañón {ax:F0}", new Vector3(ax, 8.9f, 0f), new Vector3(13.2f, 3.2f, 3.4f), 0f);
            }

            // Frontal drones + 3 REAR-AMBUSH pursuer waves!
            foreach (float sx in new[] { 340f, 343f, 346f, 388f, 391f, 394f, 438f, 441f, 444f })
                SpawnSkyDrone(root, $"Dron cañón F {sx:F0}", new Vector3(sx, 6.4f + ((int)sx % 3 - 1) * 1.15f, 0f), attackFromBehind: false);

            foreach (float rx in new[] { 362f, 364f, 366f, 412f, 414f, 416f, 456f, 458f, 460f })
                SpawnSkyDrone(root, $"Perseguidor cañón R {rx:F0}", new Vector3(rx, 5.6f + ((int)rx % 3 - 1) * 1.35f, 0f), attackFromBehind: true);

            SpawnSkyGunner(root, "Cañonero cañón Frontal", new Vector3(374f, 7.0f, 0f), attackFromBehind: false);
            SpawnSkyGunner(root, "Cañonero cañón Retaguardia", new Vector3(424f, 6.2f, 0f), attackFromBehind: true);

            for (int i = 0; i < 20; i++)
                SpawnPickup(root, PickupKind.Star, new Vector3(328f + i * 6.8f, 5.5f + Mathf.Cos(i * 0.9f) * 2.2f, 0f));

            SpawnPickup(root, PickupKind.Health, new Vector3(360f, 5.8f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(402f, 7.0f, 0f));
            // Strictly 1 Extra Life per character in the Flight sections: Valkiria here in Flight Stretch 4!
            SpawnPickup(root, PickupKind.ValkyrieLife, new Vector3(430f, 7.4f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(464f, 5.6f, 0f));
        }

        // ---------------- TRAMO 5: TRINCHERA DE DOBLE FRENTE (X = 468..576 · TENAZA FRONTAL + TRASERA!) ----------------
        static void BuildSection5_DoubleFrontTrench()
        {
            var root = new GameObject("05 · Trinchera de Doble Frente").transform;

            (float x, float w, float topY, bool turret)[] trenchTowers =
            {
                (482f, 7.4f, 3.0f, true),
                (500f, 7.6f, 4.2f, true),
                (518f, 6.8f, 2.4f, true),
                (538f, 8.0f, 3.8f, true),
                (558f, 7.4f, 3.2f, true),
            };

            foreach (var t in trenchTowers)
            {
                float h = t.topY + 4.8f;
                Box(root, $"Colisión trinchera {t.x:F0}", new Vector3(t.x, t.topY - h * 0.5f, 0f), new Vector3(t.w * 0.92f, h, 2.6f), sciFiHullRedMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiTowerFbx;
                if (sciFiTowerFbx)
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Torre trinchera {t.x:F0}", new Vector3(t.x, -4.8f, 0f), new Vector3(t.w, h, 3.4f), 0f);
                if (t.turret)
                    SpawnFortressTurret(root, $"Torreta trinchera {t.x:F0}", new Vector3(t.x, t.topY + 0.55f, 0f));
            }

            foreach (float ax in new[] { 492f, 546f })
            {
                Box(root, $"Colisión techo trinchera {ax:F0}", new Vector3(ax, 10.6f, 0f), new Vector3(13f, 2.4f, 2.8f), sciFiHullRedMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiArchFbx;
                if (sciFiArchFbx)
                    PlaceFittedPrefab(sciFiArchFbx, root, $"Arco trinchera {ax:F0}", new Vector3(ax, 9.0f, 0f), new Vector3(13.5f, 3.2f, 3.4f), 0f);
            }

            // Simultaneous pinch attacks from FRONT and BEHIND!
            foreach (float sx in new[] { 488f, 491f, 526f, 529f, 562f, 565f })
                SpawnSkyDrone(root, $"Dron trinchera F {sx:F0}", new Vector3(sx, 6.6f, 0f), attackFromBehind: false);

            foreach (float rx in new[] { 490f, 493f, 528f, 531f, 560f, 563f })
                SpawnSkyDrone(root, $"Perseguidor trinchera R {rx:F0}", new Vector3(rx, 4.8f, 0f), attackFromBehind: true);

            SpawnSkyGunner(root, "Cañonero trinchera Frontal", new Vector3(512f, 7.2f, 0f), attackFromBehind: false);
            SpawnSkyGunner(root, "Cañonero trinchera Retaguardia", new Vector3(536f, 5.4f, 0f), attackFromBehind: true);

            for (int i = 0; i < 14; i++)
                SpawnPickup(root, PickupKind.Star, new Vector3(476f + i * 7.0f, 5.8f + Mathf.Sin(i) * 2.0f, 0f));

            SpawnPickup(root, PickupKind.Health, new Vector3(516f, 5.8f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(550f, 6.8f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(574f, 5.8f, 0f));
        }

        // ---------------- TRAMO 6: REACTOR FINAL SCI-FI (X = 576..636) ----------------
        static void BuildSection6_SciFiReactorCore()
        {
            var root = new GameObject("06 · Reactor Final de la Fortaleza").transform;

            Box(root, "Torre final A", new Vector3(594f, 0.4f, 0f), new Vector3(6.6f, 5.2f, 2.6f), sciFiHullRedMat, true)
                .GetComponent<Renderer>().enabled = !sciFiTowerFbx;
            if (sciFiTowerFbx)
                PlaceFittedPrefab(sciFiTowerFbx, root, "Torre Sci-Fi final A", new Vector3(594f, -3.5f, 0f), new Vector3(7.2f, 6.8f, 3.6f), 0f);
            SpawnFortressTurret(root, "Torreta final A", new Vector3(594f, 3.55f, 0f));

            Box(root, "Torre final B", new Vector3(610f, 0.8f, 0f), new Vector3(6.6f, 6.0f, 2.6f), sciFiHullRedMat, true)
                .GetComponent<Renderer>().enabled = !sciFiTowerFbx;
            if (sciFiTowerFbx)
                PlaceFittedPrefab(sciFiTowerFbx, root, "Torre Sci-Fi final B", new Vector3(610f, -3.5f, 0f), new Vector3(7.2f, 7.6f, 3.6f), 0f);
            SpawnFortressTurret(root, "Torreta final B", new Vector3(610f, 4.35f, 0f));

            SpawnSkyDrone(root, "Dron escolta 1", new Vector3(602f, 7.4f, 0f), attackFromBehind: false);
            SpawnSkyDrone(root, "Perseguidor escolta 2", new Vector3(606f, 5.2f, 0f), attackFromBehind: true);
            SpawnSkyDrone(root, "Dron escolta 3", new Vector3(614f, 7.0f, 0f), attackFromBehind: false);

            SpawnPickup(root, PickupKind.Health, new Vector3(600f, 5.5f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(612f, 6.8f, 0f));

            SpawnFortressCore(root, new Vector3(628f, 5.4f, 0f));
        }

        // ---------------- TRAMO 7: PUENTE FINAL A PIE TRAS EL VUELO (X = 634..716) ----------------
        static void BuildSection7_FinalSanctuaryOnFoot()
        {
            var root = new GameObject("07 · Puente Final a Pie (Post-Vuelo)").transform;

            // Landing Zone at X = 638 triggers smooth TransitionToFoot right after destroying the Fortress Core!
            SpawnModeGate(root, "Zona Aterrizaje Final", ModeGateKind.LandingZone, new Vector3(638f, 0.25f, 0f), setsCheckpoint: true);

            // Main fortress steel bridge deck (X = 634..716, top Y = 0.0)
            Box(root, "Puente final base", new Vector3(675f, -0.8f, 0f), new Vector3(84f, 1.6f, 3.6f), sciFiHullMat, true);
            Box(root, "Muro trasero puente final", new Vector3(632.5f, 5.5f, 0f), new Vector3(0.8f, 12f, 4f), sciFiHullMat, true).GetComponent<Renderer>().enabled = false;

            // Upper Sci-Fi catwalk split around 2 ladders (ladders auto-cap with one-way landing decks!)
            Box(root, "Pasarela alta A", new Vector3(650.5f, 3.6f, 0f), new Vector3(11.0f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Pasarela alta B", new Vector3(672.5f, 3.6f, 0f), new Vector3(25.0f, 0.45f, 3.2f), sciFiHullMat, true);
            Box(root, "Pasarela alta C", new Vector3(694.5f, 3.6f, 0f), new Vector3(11.0f, 0.45f, 3.2f), sciFiHullMat, true);

            // Low beam to test crouching on foot + stars underneath
            Box(root, "Dintel agachado final", new Vector3(672f, 2.25f, 0f), new Vector3(6.2f, 1.65f, 3.1f), sciFiHullRedMat, true);

            // 2 ladders connecting main deck (Y=0) <-> upper catwalk (Y=3.825)
            SpawnLadder(root, "Escalera Puente Oeste", new Vector3(658f, 0f, 0f), 4.0f);
            SpawnLadder(root, "Escalera Puente Este", new Vector3(687f, 0f, 0f), 4.0f);

            // Sci-Fi decorative arches & backdrop towers framing the final run
            if (sciFiArchFbx)
            {
                foreach (float ax in new[] { 646f, 672f, 698f })
                    PlaceFittedPrefab(sciFiArchFbx, root, $"Arco final {ax:F0}", new Vector3(ax, 6.2f, 1.8f), new Vector3(12f, 3.2f, 3.2f), 0f);
            }
            if (sciFiTowerFbx)
            {
                foreach (float tx in new[] { 642f, 664f, 684f, 704f })
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Torre fondo final {tx:F0}", new Vector3(tx, -3.5f, 5.2f), new Vector3(6.5f, 14f, 4.5f), 0f);
            }

            // Final ground defenders (beat 'em up / run 'n gun finale!)
            SpawnGroundEnemy(root, "Guardia final A", "VillageEnemy1Visual", new Vector3(654f, 0.05f, 0f), 65, false);
            SpawnGroundEnemy(root, "Duende final", "VillageGoblinVisual", new Vector3(664f, 0.05f, 0f), 55, false);
            SpawnGroundEnemy(root, "Lanzabombas final", "VillageBomberVisual", new Vector3(682f, 0.05f, 0f), 65, false);
            SpawnGroundEnemy(root, "Guardia élite salida", "VillageEnemy1Visual", new Vector3(696f, 0.05f, 0f), 75, false);
            SpawnChamberSerpent(root, "Torreta serpiente puente A", new Vector3(666f, 4.45f, 0f));
            SpawnChamberSerpent(root, "Torreta serpiente puente B", new Vector3(680f, 4.45f, 0f));

            // Pickups & final victory star trail
            SpawnPickup(root, PickupKind.Health, new Vector3(648f, 0.85f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(672f, 4.65f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(692f, 4.65f, 0f));
            for (int i = 0; i < 6; i++)
                SpawnPickup(root, PickupKind.Star, new Vector3(668f + i * 1.6f, 0.7f, 0f));

            // Launch Portal into Final Aerial Flight & Dragon Boss (Tramo 8)!
            var flightStop3 = Box(root, "Barrera borde portal 3", new Vector3(713.5f, 4.5f, 0f), new Vector3(0.8f, 11f, 4f), sciFiForcefieldMat, true);
            SpawnModeGate(root, "Punto de Vuelo 03 · Rumbo al Dragón", ModeGateKind.FlightStart, new Vector3(708f, 0.05f, 0f),
                flightEndX: 836f, flightBaseY: 5.6f, setsCheckpoint: true, stopperWall: flightStop3);
        }

        // ---------------- TRAMO 8: VUELO FINAL Y JEFE DRAGÓN (X = 716..844) ----------------
        static void BuildSection8_FinalFlightAndDragonBoss()
        {
            var root = new GameObject("08 · Vuelo Final y Jefe Dragón").transform;

            // Dramatic final aerial corridor with glowing Sci-Fi arches & citadel spires
            foreach (float ax in new[] { 738f, 768f, 798f })
            {
                Box(root, $"Colisión arco final {ax:F0}", new Vector3(ax, 10.8f, 0f), new Vector3(11.5f, 2.2f, 2.8f), sciFiHullRedMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiArchFbx;
                if (sciFiArchFbx)
                    PlaceFittedPrefab(sciFiArchFbx, root, $"Arco aéreo final {ax:F0}", new Vector3(ax, 9.2f, 0f), new Vector3(12.2f, 3.0f, 3.4f), 0f);
            }
            foreach (float tx in new[] { 746f, 778f })
            {
                Box(root, $"Colisión torre final {tx:F0}", new Vector3(tx, -0.6f, 0f), new Vector3(6.4f, 6.2f, 2.6f), sciFiHullRedMat, true)
                    .GetComponent<Renderer>().enabled = !sciFiTowerFbx;
                if (sciFiTowerFbx)
                    PlaceFittedPrefab(sciFiTowerFbx, root, $"Torre aérea final {tx:F0}", new Vector3(tx, -4.4f, 0f), new Vector3(7.0f, 7.0f, 3.6f), 0f);
                SpawnFortressTurret(root, $"Torreta final dragón {tx:F0}", new Vector3(tx, 2.95f, 0f));
            }

            // Final escort wave before reaching the Cyber-Dragon arena
            foreach (float sx in new[] { 732f, 735f, 758f, 761f, 788f, 791f })
                SpawnSkyDrone(root, $"Dron guardia dragón {sx:F0}", new Vector3(sx, 6.2f + ((int)sx % 3 - 1) * 1.25f, 0f), attackFromBehind: false);
            foreach (float rx in new[] { 750f, 753f, 780f, 783f })
                SpawnSkyDrone(root, $"Perseguidor dragón R {rx:F0}", new Vector3(rx, 5.4f + ((int)rx % 2 == 0 ? 1.2f : -1.2f), 0f), attackFromBehind: true);

            SpawnSkyGunner(root, "Cañonero escolta dragón", new Vector3(772f, 7.2f, 0f), attackFromBehind: false);

            // Final supply run before the Boss!
            for (int i = 0; i < 12; i++)
                SpawnPickup(root, PickupKind.Star, new Vector3(726f + i * 7.2f, 5.6f + Mathf.Sin(i * 0.8f) * 2.0f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(744f, 6.0f, 0f));
            SpawnPickup(root, PickupKind.PowerBoost, new Vector3(776f, 6.6f, 0f));
            SpawnPickup(root, PickupKind.Health, new Vector3(804f, 5.6f, 0f));

            // EPIC FINAL BOSS: Cyber-Dragon hovering at X = 832, Y = 5.6!
            SpawnDragonBoss(root, new Vector3(832f, 5.6f, 0f));
        }

        static void SpawnDragonBoss(Transform parent, Vector3 pos)
        {
            var go = new GameObject("JEFE FINAL · Dragón Cyber-Fortaleza");
            go.transform.SetParent(parent);
            go.transform.position = pos;

            var dragonDark = Mat("N3_DragonScales", new Color(0.14f, 0.11f, 0.18f), 0.72f, 0.52f);
            var dragonCrimson = Mat("N3_DragonArmor", new Color(0.62f, 0.12f, 0.16f), 0.65f, 0.58f);
            var dragonFlame = EmissiveMat("N3_DragonFlame", new Color(1.0f, 0.45f, 0.10f), new Color(2.4f, 0.95f, 0.18f) * 2.6f);
            var dragonWingMembrane = EmissiveMat("N3_DragonWingEnergy", new Color(0.75f, 0.16f, 0.28f), new Color(1.4f, 0.25f, 0.35f) * 1.4f);

            // Armored Torso & Glowing Plasma Chest Core
            var torso = Shape(go.transform, "Torso", PrimitiveType.Capsule, pos, new Vector3(2.1f, 2.4f, 1.9f), dragonDark, false);
            torso.transform.localPosition = new Vector3(0.3f, 0f, 0f);
            torso.transform.localRotation = Quaternion.Euler(0f, 0f, 75f);

            var chestPlate = Shape(go.transform, "Coraza Pecho", PrimitiveType.Cube, pos, new Vector3(1.8f, 1.35f, 1.65f), dragonCrimson, false);
            chestPlate.transform.localPosition = new Vector3(-0.35f, -0.15f, 0f);
            chestPlate.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);

            var heart = Shape(go.transform, "Nucleo Dragon", PrimitiveType.Sphere, pos, new Vector3(1.05f, 0.95f, 1.15f), dragonFlame, false);
            heart.transform.localPosition = new Vector3(-0.9f, -0.12f, 0f);

            // Sinuous Neck & Horned Dragon Head facing LEFT (-X) toward the heroes!
            var neck = Shape(go.transform, "Cuello", PrimitiveType.Capsule, pos, new Vector3(0.95f, 1.45f, 0.95f), dragonCrimson, false);
            neck.transform.localPosition = new Vector3(-1.45f, 0.55f, 0f);
            neck.transform.localRotation = Quaternion.Euler(0f, 0f, 52f);

            var headPivot = new GameObject("Cabeza Dragon").transform;
            headPivot.SetParent(go.transform, false);
            headPivot.localPosition = new Vector3(-2.35f, 0.95f, 0f);

            var skull = Shape(headPivot, "Craneo", PrimitiveType.Cube, pos, new Vector3(1.55f, 0.78f, 0.95f), dragonDark, false);
            skull.transform.localPosition = new Vector3(-0.35f, 0.15f, 0f);
            var snout = Shape(headPivot, "Hocico", PrimitiveType.Cube, pos, new Vector3(1.15f, 0.44f, 0.72f), dragonCrimson, false);
            snout.transform.localPosition = new Vector3(-1.25f, 0.12f, 0f);

            // Horns & blazing eyes
            foreach (float side in new[] { -1f, 1f })
            {
                var horn = Shape(headPivot, side < 0 ? "Cuerno Izq" : "Cuerno Der", PrimitiveType.Cube, pos, new Vector3(1.35f, 0.22f, 0.22f), goldAccent, false);
                horn.transform.localPosition = new Vector3(0.45f, 0.62f, side * 0.42f);
                horn.transform.localRotation = Quaternion.Euler(0f, side * 14f, 28f);

                var eye = Shape(headPivot, side < 0 ? "Ojo Izq" : "Ojo Der", PrimitiveType.Sphere, pos, Vector3.one * 0.28f, dragonFlame, false);
                eye.transform.localPosition = new Vector3(-0.78f, 0.28f, side * 0.45f);
            }

            // Articulated Fiery Lower Jaw (opens wide when charging dragon breath!)
            var jawPivot = new GameObject("Mandibula").transform;
            jawPivot.SetParent(headPivot, false);
            jawPivot.localPosition = new Vector3(-0.45f, -0.18f, 0f);
            var jaw = Shape(jawPivot, "Quijada", PrimitiveType.Cube, pos, new Vector3(1.45f, 0.28f, 0.68f), dragonDark, false);
            jaw.transform.localPosition = new Vector3(-0.62f, -0.05f, 0f);
            var mawGlow = Shape(jawPivot, "Fuego Boca", PrimitiveType.Sphere, pos, new Vector3(0.65f, 0.35f, 0.48f), dragonFlame, false);
            mawGlow.transform.localPosition = new Vector3(-0.55f, 0.12f, 0f);

            // Huge Articulated Flapping Cyber-Dragon Wings (5.6m wingspan!)
            Transform BuildDragonWing(string wname, float zSign)
            {
                var wp = new GameObject(wname).transform;
                wp.SetParent(go.transform, false);
                wp.localPosition = new Vector3(0.25f, 0.65f, zSign * 0.72f);

                var spar1 = Shape(wp, "Brazo Ala", PrimitiveType.Cube, pos, new Vector3(0.42f, 2.7f, 0.34f), dragonCrimson, false);
                spar1.transform.localPosition = new Vector3(0.4f, 1.25f, zSign * 0.55f);
                spar1.transform.localRotation = Quaternion.Euler(zSign * 18f, 0f, -18f);

                var mem1 = Shape(wp, "Membrana Primaria", PrimitiveType.Cube, pos, new Vector3(2.4f, 2.65f, 0.12f), dragonWingMembrane, false);
                mem1.transform.localPosition = new Vector3(1.35f, 1.55f, zSign * 0.85f);
                mem1.transform.localRotation = Quaternion.Euler(zSign * 22f, 0f, -24f);

                var mem2 = Shape(wp, "Membrana Punta", PrimitiveType.Cube, pos, new Vector3(2.1f, 1.85f, 0.10f), dragonWingMembrane, false);
                mem2.transform.localPosition = new Vector3(2.45f, 2.35f, zSign * 1.25f);
                mem2.transform.localRotation = Quaternion.Euler(zSign * 26f, 0f, -38f);
                return wp;
            }

            var leftWing = BuildDragonWing("Ala Dragon Izq", -1f);
            var rightWing = BuildDragonWing("Ala Dragon Der", 1f);

            // 5-Segment Undulating Spiked Tail
            var tailSegs = new Transform[5];
            Transform prevTail = go.transform;
            for (int t = 0; t < tailSegs.Length; t++)
            {
                var segPivot = new GameObject($"Cola_{t}").transform;
                segPivot.SetParent(prevTail, false);
                segPivot.localPosition = t == 0 ? new Vector3(1.85f, -0.20f, 0f) : new Vector3(1.05f, 0f, 0f);
                float thick = Mathf.Lerp(0.88f, 0.30f, t / 4f);
                var seg = Shape(segPivot, "Segmento", PrimitiveType.Cube, pos, new Vector3(1.15f, thick, thick), t % 2 == 0 ? dragonDark : dragonCrimson, false);
                seg.transform.localPosition = new Vector3(0.50f, 0f, 0f);
                var spike = Shape(segPivot, "Pua", PrimitiveType.Cube, pos, new Vector3(0.28f, thick * 0.95f, 0.18f), dragonFlame, false);
                spike.transform.localPosition = new Vector3(0.55f, thick * 0.62f, 0f);
                spike.transform.localRotation = Quaternion.Euler(0f, 0f, -24f);
                tailSegs[t] = segPivot;
                prevTail = segPivot;
            }

            var e = go.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.DragonBoss;
            e.maxHealth = 2200;
            e.damage = 20;
            e.fireInterval = 1.65f;
            e.detectionRange = 22f;
            e.dragonLeftWing = leftWing;
            e.dragonRightWing = rightWing;
            e.dragonJaw = jawPivot;
            e.dragonTail = tailSegs;
        }

        // ---------------- PREFAB & SPAWN HELPERS ----------------
        static GameObject LoadPrefab(string assetPath) => AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);

        static GameObject PlaceFittedPrefab(GameObject prefab, Transform parent, string name, Vector3 bottomCenter, Vector3 targetSize, float yawDeg)
        {
            if (!prefab) return null;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = bottomCenter;
            holder.transform.rotation = Quaternion.identity;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);

            var rs = inst.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                if (b.size.x > 0.001f && b.size.y > 0.001f && b.size.z > 0.001f)
                {
                    inst.transform.localScale = new Vector3(targetSize.x / b.size.x, targetSize.y / b.size.y, targetSize.z / b.size.z);
                    b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    inst.transform.position += bottomCenter - new Vector3(b.center.x, b.min.y, b.center.z);
                }
            }
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            return holder;
        }

        static void SpawnGroundEnemy(Transform parent, string name, string visualRes, Vector3 pos, int hp, bool inChamber)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.position = pos;
            var e = go.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.GroundBeatEmUp;
            e.visualResource = visualRes;
            e.maxHealth = hp;
            e.damage = 12;
            e.fireInterval = 1.6f;
            e.inClosedChamber = inChamber;
        }

        static void SpawnChamberSerpent(Transform parent, string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            Shape(root.transform, "Base serpiente", PrimitiveType.Sphere, pos + new Vector3(0f, -0.35f, 0f), new Vector3(1.1f, 0.55f, 0.9f), serpentGold, false);
            Shape(root.transform, "Cuello serpiente", PrimitiveType.Cylinder, pos + new Vector3(-0.1f, 0.2f, 0f), new Vector3(0.45f, 0.65f, 0.45f), serpentGold, false);
            Shape(root.transform, "Cabeza serpiente", PrimitiveType.Sphere, pos + new Vector3(0.25f, 0.72f, 0f), new Vector3(0.75f, 0.55f, 0.55f), serpentGold, false);
            Shape(root.transform, "Cresta", PrimitiveType.Cube, pos + new Vector3(-0.22f, 0.75f, 0f), new Vector3(0.38f, 0.55f, 0.14f), portalCyan, false);

            var e = root.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.ChamberSerpent;
            e.maxHealth = 48;
            e.damage = 14;
            e.fireInterval = 2.1f;
            e.inClosedChamber = true;
        }

        static void SpawnFortressTurret(Transform parent, string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            if (sciFiTurretFbx)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(sciFiTurretFbx, root.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one * 0.92f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            else
            {
                Shape(root.transform, "Domo torreta", PrimitiveType.Sphere, pos, new Vector3(1.25f, 1.1f, 1.25f), sciFiHullMat, false);
            }

            var pivot = new GameObject("Cañón pivote").transform;
            pivot.SetParent(root.transform, false);
            var barrel = Shape(pivot, "Cañón plasma", PrimitiveType.Cube, pos, new Vector3(1.15f, 0.24f, 0.24f), turretBarrel, false);
            barrel.transform.localPosition = new Vector3(0.74f, 0.12f, 0f);
            var tip = Shape(pivot, "Boquilla neón", PrimitiveType.Sphere, pos, Vector3.one * 0.22f, coreMat, false);
            tip.transform.localPosition = new Vector3(1.30f, 0.12f, 0f);

            var e = root.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.FortressTurret;
            e.barrelPivot = pivot;
            e.maxHealth = 55;
            e.damage = 14;
            e.fireInterval = 2.1f;
        }

        static void SpawnSkyDrone(Transform parent, string name, Vector3 pos, bool attackFromBehind = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            if (sciFiDroneFbx)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(sciFiDroneFbx, root.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one * 1.1f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            else
            {
                Shape(root.transform, "Cuerpo dron", PrimitiveType.Sphere, pos, new Vector3(1.05f, 0.75f, 0.85f), sciFiHullMat, false);
            }

            var e = root.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.SkyDrone;
            e.attackFromBehind = attackFromBehind;
            e.maxHealth = 32;
            e.damage = 12;
            e.moveSpeed = 3.2f;
            e.fireInterval = 2.3f;

            // Half of the aerial patrol & rear-ambush squadrons are flying Enemy Toad troopers!
            if (toadDroneSpawnCounter % 2 == 0)
            {
                string variant = EnemyToadSetup.PickDroneToadVariant(pos.x, attackFromBehind, toadDroneSpawnCounter);
                e.visualResource = variant;
                e.maxHealth = variant.Contains("CarmesiElite") ? 55
                            : variant.Contains("PurpuraAcero") ? 46
                            : 38;
            }
            toadDroneSpawnCounter++;
        }

        static void SpawnSkyGunner(Transform parent, string name, Vector3 pos, bool attackFromBehind = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            if (sciFiGunshipFbx)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(sciFiGunshipFbx, root.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one * 1.15f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            else
            {
                Shape(root.transform, "Casco cañonero", PrimitiveType.Cube, pos, new Vector3(1.6f, 1.0f, 1.1f), sciFiHullRedMat, false);
            }

            var e = root.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.SkyGunner;
            e.attackFromBehind = attackFromBehind;
            string gunnerVariant = EnemyToadSetup.PickGunnerToadVariant(pos.x, attackFromBehind, toadGunnerSpawnCounter++);
            e.visualResource = gunnerVariant;
            e.maxHealth = gunnerVariant.Contains("CarmesiElite") ? 135
                        : gunnerVariant.Contains("PurpuraAcero") ? 115
                        : 95;
            e.damage = 14;
            e.fireInterval = gunnerVariant.Contains("CarmesiElite") ? 1.85f : 2.15f;
        }

        static void SpawnFortressCore(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Reactor de la Fortaleza");
            root.transform.SetParent(parent);
            root.transform.position = pos;

            var ring = new GameObject("Anillo Reactor").transform;
            ring.SetParent(root.transform, false);

            if (sciFiCoreFbx)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(sciFiCoreFbx, ring);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one * 1.15f;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            else
            {
                Shape(ring, "Esfera núcleo", PrimitiveType.Sphere, pos, Vector3.one * 3.1f, coreMat, false);
            }

            // Outer translucent holographic forcefield shell around the reactor core!
            var shield = Shape(root.transform, "Escudo Holográfico Reactor", PrimitiveType.Sphere, pos, Vector3.one * 4.4f, sciFiForcefieldMat, false);
            shield.transform.localPosition = Vector3.zero;

            var e = root.AddComponent<ShootEmUpEnemy>();
            e.kind = EnemyKind.FortressCore;
            e.barrelPivot = ring;
            e.maxHealth = 1350;
            e.damage = 16;
            e.fireInterval = 1.75f;
            e.detectionRange = 19f;
        }

        static void SpawnLadder(Transform parent, string name, Vector3 bottomPos, float height)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = bottomPos;

            var ladder = root.AddComponent<ShootEmUpLadder>();
            ladder.height = height;
            ladder.halfWidth = 0.85f;

            foreach (float sx in new[] { -0.45f, 0.45f })
                Box(root.transform, "Riel escalera", bottomPos + new Vector3(sx, height * 0.5f, 0.35f), new Vector3(0.12f, height, 0.12f), ladderMat, false);

            int rungs = Mathf.Max(4, Mathf.RoundToInt(height * 2.2f));
            for (int i = 1; i < rungs; i++)
            {
                float y = (height / rungs) * i;
                Box(root.transform, $"Peldaño {i}", bottomPos + new Vector3(0f, y, 0.35f), new Vector3(0.96f, 0.10f, 0.10f), ladderMat, false);
            }
        }

        static void SpawnModeGate(Transform parent, string name, ModeGateKind kind, Vector3 pos,
            float flightEndX = 208f, float flightBaseY = 5.4f, bool setsCheckpoint = true, GameObject stopperWall = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            var gate = root.AddComponent<ShootEmUpModeGate>();
            gate.kind = kind;
            gate.flightEndX = flightEndX;
            gate.flightBaseY = flightBaseY;
            gate.setsCheckpoint = setsCheckpoint;
            gate.onFootStopperWall = stopperWall;

            Material mat = kind == ModeGateKind.FlightStart ? portalCyan : goldAccent;
            Box(root.transform, "Base portal", pos + Vector3.up * 0.12f, new Vector3(2.8f, 0.24f, 2.2f), sciFiTrimMat, false);

            // Translucent vertical Sci-Fi Hologram Forcefield disc inside the portal ring!
            var field = Shape(root.transform, "Campo Holográfico Portal", PrimitiveType.Cylinder, pos + Vector3.up * 1.75f, new Vector3(2.3f, 0.08f, 2.3f), sciFiForcefieldMat, false);
            field.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ring = new GameObject("Aro portal").transform;
            ring.SetParent(root.transform, false);
            ring.localPosition = new Vector3(0f, 1.75f, 0.1f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var seg = Shape(ring, $"Seg {i}", PrimitiveType.Cube, pos, new Vector3(0.22f, 0.55f, 0.22f), mat, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.30f, Mathf.Sin(a) * 1.30f, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }
            gate.visualRing = ring;
        }

        static void SpawnPickup(Transform parent, PickupKind kind, Vector3 pos)
        {
            var root = new GameObject($"Objeto · {kind}");
            root.transform.SetParent(parent);
            root.transform.position = pos;

            var pk = root.AddComponent<ShootEmUpPickup>();
            pk.kind = kind;

            string resPath = kind switch
            {
                PickupKind.Health => "VillageProps/PocionSalud",
                PickupKind.ExtraLife => "VillageProps/AnimalLife",
                PickupKind.AnimalLife => "VillageProps/AnimalLife",
                PickupKind.ValkyrieLife => "VillageProps/ValkiriaLife",
                PickupKind.Armor => "VillageProps/ItemArmor",
                PickupKind.Star => "LevelModels/Star",
                _ => null
            };

            var prefab = !string.IsNullOrEmpty(resPath) ? Resources.Load<GameObject>(resPath) : null;
            if (prefab)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                inst.transform.localPosition = Vector3.zero;
                float sc = kind == PickupKind.Star ? 0.55f
                         : (kind == PickupKind.AnimalLife || kind == PickupKind.ValkyrieLife) ? 1.15f
                         : 0.95f;
                inst.transform.localScale = Vector3.one * sc;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            else
            {
                Material mat = kind == PickupKind.PowerBoost ? portalCyan : goldAccent;
                var orb = Shape(root.transform, "Icono", PrimitiveType.Sphere, pos, Vector3.one * 0.65f, mat, false);
                orb.transform.localPosition = Vector3.zero;
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool solid)
            => Shape(parent, name, PrimitiveType.Cube, pos, scale, mat, solid);

        static GameObject Shape(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, bool solid)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Material Mat(string name, Color color, float metallic, float smoothness)
        {
            string path = ArtFolder + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material EmissiveMat(string name, Color baseColor, Color emission)
        {
            var m = Mat(name, baseColor, 0.1f, 0.45f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
