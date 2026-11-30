using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kingdoms.Menu.Editor
{
    public static class MainMenuBuilder
    {
        public const string ScenePath = "Assets/00_Scenes/MenuPrincipal.unity";
        const string Medieval = "Assets/07_Models/MedievalModular/Prefabs/";
        const string VfxMats = "Assets/08_VFX/Materials/";
        const string VfxPrefabs = "Assets/02_Prefabs/Resources/VillageVFX/";

        [MenuItem("Battle in Kingdoms/Menú Principal/Crear escena Menú Principal 3D")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Sal de Play Mode antes de crear el Menú Principal.");
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Dramatic burning-village dusk atmosphere (smoky twilight sky + warm crimson-amber fire haze!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.16f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.17f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.11f, 0.07f, 0.10f);
            RenderSettings.fogDensity = 0.018f;

            // Cool moonlight key light + warm fire bounce light
            var moon = new GameObject("Luz Luna Crepúsculo").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.95f;
            moon.color = new Color(0.55f, 0.68f, 1.0f);
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(34f, -142f, 0f);

            var fireBounce = new GameObject("Resplandor Incendio").AddComponent<Light>();
            fireBounce.type = LightType.Directional;
            fireBounce.intensity = 0.68f;
            fireBounce.color = new Color(1.0f, 0.50f, 0.22f);
            fireBounce.transform.rotation = Quaternion.Euler(18f, 38f, 0f);

            // Heroic cinematic camera (rule-of-thirds: right 60% frames the burning village street & 2 animated heroes!)
            var camObj = new GameObject("Cámara Menú Principal");
            var cam = camObj.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 34f;
            cam.farClipPlane = 180f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.04f, 0.09f);
            camObj.AddComponent<AudioListener>();
            camObj.transform.position = new Vector3(-2.6f, 2.35f, -9.8f);
            camObj.transform.LookAt(new Vector3(1.1f, 1.85f, 3.8f));

            var envRoot = new GameObject("Diorama · Pueblo en Llamas").transform;

            var groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/07_Models/MedievalModular/Materiales/Ground.mat");
            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Calle empedrada";
            road.transform.SetParent(envRoot, false);
            road.transform.position = new Vector3(2f, -0.5f, 6f);
            road.transform.localScale = new Vector3(46f, 1.0f, 38f);
            if (groundMat) road.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Place real Grass1 floor patches around the burning street edges
            var grassFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/07_Models/Grass1/Grass1.fbx");
            if (grassFbx)
            {
                Vector3[] grassSpots =
                {
                    new Vector3(-5.5f, 0.02f, 2.2f), new Vector3(7.2f, 0.02f, 2.5f),
                    new Vector3(-6.2f, 0.02f, 8.5f), new Vector3(9.5f, 0.02f, 9.2f),
                    new Vector3(1.2f, 0.02f, 15.0f), new Vector3(6.5f, 0.02f, 16.0f),
                };
                for (int i = 0; i < grassSpots.Length; i++)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(grassFbx, envRoot);
                    g.name = $"Pasto Menú {i + 1}";
                    g.transform.position = grassSpots[i];
                    g.transform.rotation = Quaternion.Euler(-90f, (i % 4) * 90f, 0f);
                    g.transform.localScale = Vector3.one * 2.2f;
                }
            }

            // Real MedievalModular Houses (with scorched & burning raid damage!) + Medieval Watchtower
            var mainScorched = AssetDatabase.LoadAssetAtPath<Material>(VfxMats + "House_MAIN_Scorched.mat");
            var roofScorched = AssetDatabase.LoadAssetAtPath<Material>(VfxMats + "House_ROOFM_Scorched.mat");
            var fireRoofPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VfxPrefabs + "Fire_HouseRoof.prefab");
            var fireSmallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VfxPrefabs + "Fire_HouseSmall.prefab");
            var fireGrassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VfxPrefabs + "Fire_GrassPatch.prefab");

            var fireLights = new List<Light>();

            // Iconic burning houses framing the dramatic village vista!
            PlaceBurningHouse(envRoot, Medieval + "Casas/BH7.prefab", "Casa Quemada Principal", new Vector3(6.8f, 0f, 7.6f), 198f, 1.12f,
                mainScorched, roofScorched, fireRoofPrefab, fireSmallPrefab, fireLights, burnRadius: 4.5f, burnIntensity: 0.92f);

            PlaceBurningHouse(envRoot, Medieval + "Casas/RH4.prefab", "Casa Quemada Centro", new Vector3(-2.4f, 0f, 12.2f), 164f, 1.05f,
                mainScorched, roofScorched, fireRoofPrefab, fireSmallPrefab, fireLights, burnRadius: 4.0f, burnIntensity: 0.85f);

            PlaceBurningHouse(envRoot, Medieval + "Casas/BH2.prefab", "Casa Quemada Fondo Der", new Vector3(13.5f, 0f, 14.5f), 215f, 1.08f,
                mainScorched, roofScorched, fireRoofPrefab, fireSmallPrefab, fireLights, burnRadius: 3.8f, burnIntensity: 0.80f);

            PlaceSimplePrefab(envRoot, Medieval + "Casas/BH5.prefab", "Casa Fondo Izq", new Vector3(-9.5f, 0f, 13.5f), 148f, 1.0f);
            PlaceSimplePrefab(envRoot, Medieval + "Torres/Tower.prefab", "Torre Vigía Fondo", new Vector3(3.4f, 0f, 18.8f), 180f, 1.25f);

            // Burning ground patches on the street!
            Vector3[] groundFires = { new Vector3(4.2f, 0.03f, 4.4f), new Vector3(-0.6f, 0.03f, 7.8f), new Vector3(8.4f, 0.03f, 4.6f) };
            for (int i = 0; i < groundFires.Length; i++)
            {
                if (fireGrassPrefab)
                {
                    var fg = (GameObject)PrefabUtility.InstantiatePrefab(fireGrassPrefab, envRoot);
                    fg.name = $"Fuego suelo {i + 1}";
                    fg.transform.position = groundFires[i];
                    fg.transform.localScale = Vector3.one * (1.1f + i * 0.15f);
                }
                fireLights.Add(CreateFireLight(envRoot, $"Luz Fuego Suelo {i + 1}", groundFires[i] + Vector3.up * 1.1f, 7.5f, 11f));
            }

            // Trees, lanterns, crates, barrels & logs framing the hero stage
            PlaceSimplePrefab(envRoot, "Assets/02_Prefabs/Resources/LevelModels/TreeAutumn.prefab", "Árbol Otoño Der", new Vector3(11.4f, 0f, 6.2f), 25f, 1.05f);
            PlaceSimplePrefab(envRoot, "Assets/02_Prefabs/Resources/LevelModels/TreeGreen.prefab", "Árbol Fondo", new Vector3(-5.8f, 0f, 17.0f), 110f, 1.15f);
            PlaceSimplePrefab(envRoot, Medieval + "Faroles/Lamp.prefab", "Farol Escenario", new Vector3(-0.8f, 0f, 2.2f), 25f, 1.05f);
            PlaceSimplePrefab(envRoot, Medieval + "Faroles/Lamp.prefab", "Farol Calle", new Vector3(5.6f, 0f, 5.2f), -35f, 1.05f);
            PlaceSimplePrefab(envRoot, Medieval + "Decoracion/Crate1.prefab", "Caja 1", new Vector3(5.3f, 0f, 1.8f), 22f, 1.0f);
            PlaceSimplePrefab(envRoot, Medieval + "Decoracion/Barel.prefab", "Barril 1", new Vector3(6.2f, 0f, 2.3f), 0f, 1.0f);
            PlaceSimplePrefab(envRoot, Medieval + "Decoracion/WoodLog1.prefab", "Troncos", new Vector3(-2.0f, 0f, 4.2f), 40f, 1.0f);

            // Warm hero showcase key spotlight illuminating the 2 heroes on the right half of the frame!
            var heroAnchor = new GameObject("Escenario Héroes").transform;
            heroAnchor.SetParent(envRoot, false);
            heroAnchor.position = new Vector3(2.35f, 0f, -1.6f);
            heroAnchor.rotation = Quaternion.Euler(0f, -16f, 0f);

            var heroLight = new GameObject("Luz Héroes Menú").AddComponent<Light>();
            heroLight.type = LightType.Point;
            heroLight.color = new Color(1.0f, 0.80f, 0.56f);
            heroLight.intensity = 9.5f;
            heroLight.range = 10f;
            heroLight.transform.SetParent(envRoot, false);
            heroLight.transform.position = new Vector3(1.5f, 3.1f, -3.9f);

            // Atmospheric glowing embers drifting across the burning village!
            CreateAmbientEmbers(envRoot, new Vector3(2.5f, 0.4f, 3.5f));

            // Wire Main Menu Controller, Lobby & Diorama
            var menuRoot = new GameObject("Sistema Menú Principal");
            var diorama = menuRoot.AddComponent<MenuDioramaController>();
            diorama.cameraRig = camObj.transform;
            diorama.heroStageAnchor = heroAnchor;
            diorama.fireLights = fireLights.ToArray();

            var lobby = menuRoot.AddComponent<MainMenuLobby>();
            var ui = menuRoot.AddComponent<MainMenuUI>();
            ui.diorama = diorama;
            ui.lobby = lobby;

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Register MenuPrincipal as Scene 0 + ensure all 3 gameplay levels are in Build Settings!
            string[] orderedScenes =
            {
                ScenePath,
                "Assets/00_Scenes/Pueblo_Online.unity",
                "Assets/00_Scenes/Pueblo_01_Blockout.unity",
                "Assets/00_Scenes/Supervivencia_02.unity",
                "Assets/00_Scenes/ShootEmUp_03.unity",
            };
            var list = new List<EditorBuildSettingsScene>();
            foreach (var sp in orderedScenes)
                if (System.IO.File.Exists(sp))
                    list.Add(new EditorBuildSettingsScene(sp, true));
            foreach (var existing in EditorBuildSettings.scenes)
                if (!list.Any(x => x.path == existing.path))
                    list.Add(existing);
            EditorBuildSettings.scenes = list.ToArray();

            AssetDatabase.SaveAssets();
            Debug.Log("MAIN_MENU_3D_BUILD_PASS (Pueblo quemado + UI Kbron + Lobby Online Photon) -> " + ScenePath);
        }

        static void PlaceBurningHouse(Transform parent, string prefabPath, string name, Vector3 pos, float yaw, float scale,
            Material mainScorched, Material roofScorched, GameObject fireRoof, GameObject fireSmall, List<Light> lights,
            float burnRadius, float burnIntensity)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!prefab) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;

            // Swap house materials to scorched variants if available
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i]) continue;
                    string mn = mats[i].name.ToUpperInvariant();
                    if (mn.Contains("ROOF") && roofScorched) { mats[i] = roofScorched; changed = true; }
                    else if (mn.Contains("MAIN") && mainScorched) { mats[i] = mainScorched; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }

            // Compute house bounds to place real scorched halo & roof/wall flames accurately!
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

                Vector3 burnOrigin = new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.55f), b.min.z + 0.3f);
                var target = go.AddComponent<VillageScorchTarget>();
                target.burnLocalOffset = go.transform.InverseTransformPoint(burnOrigin);
                target.burnRadius = burnRadius;
                target.burnIntensity = burnIntensity;
                target.emberStrength = 0.75f;
                target.Apply();

                if (fireRoof)
                {
                    var fr = (GameObject)PrefabUtility.InstantiatePrefab(fireRoof, parent);
                    fr.name = name + " · Fuego Techo";
                    fr.transform.position = new Vector3(b.center.x, b.max.y - 0.85f, b.center.z - 0.5f);
                    fr.transform.localScale = Vector3.one * 1.25f;
                    lights.Add(CreateFireLight(parent, name + " · Luz Techo", fr.transform.position + Vector3.up * 1.2f, 16f, 18f));
                }
                if (fireSmall)
                {
                    var fs = (GameObject)PrefabUtility.InstantiatePrefab(fireSmall, parent);
                    fs.name = name + " · Fuego Fachada";
                    fs.transform.position = new Vector3(b.center.x - 0.9f, b.min.y + 1.2f, b.min.z - 0.1f);
                    fs.transform.localScale = Vector3.one * 1.05f;
                }
            }
        }

        static void PlaceSimplePrefab(Transform parent, string path, string name, Vector3 pos, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        static Light CreateFireLight(Transform parent, string name, Vector3 pos, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.44f, 0.12f);
            l.intensity = intensity;
            l.range = range;
            l.transform.SetParent(parent, false);
            l.transform.position = pos;
            return l;
        }

        static void CreateAmbientEmbers(Transform parent, Vector3 center)
        {
            var go = new GameObject("Brasas Flotantes Menú");
            go.transform.SetParent(parent, false);
            go.transform.position = center;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.72f, 0.22f, 0.95f), new Color(1.0f, 0.28f, 0.08f, 0.90f));
            main.maxParticles = 140;
            main.gravityModifier = -0.06f;

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 1.0f, 14f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.9f, -0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f); // all 3 axes TwoConstants (zero ParticleSystem error!)

            var rend = go.GetComponent<ParticleSystemRenderer>();
            var sparkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/VFX/FireSpark.mat");
            if (sparkMat) rend.sharedMaterial = sparkMat;
        }
    }
}
