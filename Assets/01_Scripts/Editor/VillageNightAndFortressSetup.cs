using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Upgrades both Level 1 scenes (Pueblo_01_Blockout & Pueblo_Online) with:
/// 1. Crisp moonlit night lighting (readable brightness + soft shadows, NOT overly dark).
/// 2. Extra flames on village houses & burning grass patches + warm flickering fire PointLights.
/// 3. Upright, full-height grey fortress stone cladding (CastleWall_Stone.fbx) matching collider bounds 1:1 (ZERO invisible walls!).
/// 4. Continuous visible meadow ground under EVERY tree & house + extra 3D grass on green house yards and meadows.
/// 5. Interactive 3D medieval runic pressure-plate switch (VillageGateSwitch) on liftSeal + fortified rising portcullis gate.
/// </summary>
[InitializeOnLoad]
public static class VillageNightAndFortressSetup
{
    const string AutoRunKey = "BIK_VillageNightFortress_v18";
    const string NightVfxRootName = "Efectos noche · Llamas y luces";
    const string StoneWallsRootName = "Muros piedra · Fortaleza Nivel 1";
    const string ExtraGroundRootName = "Suelo pradera · Continuo fondo";
    const string ExtraGrassRootName = "Pasto extra · Casas y pradera";
    const string RockRampsRootName = "Rocas de subida · Nivel 1";
    const string FloorRockPlatformsRootName = "Plataformas FloorRock · Nivel 1";
    const string ExtraVeg2RootName = "Vegetacion extra · Grass2 y Helechos";
    const string SwitchVisualName = "Interruptor runico 3D";
    const string GateVisualName = "Reja fortaleza 3D";

    const string StoneWallFbxPath = "Assets/07_Models/GameplayProps/CastleWalls/CastleWall_Stone.fbx";
    const string StoneWallMatPath = "Assets/07_Models/GameplayProps/CastleWalls/CastleWalls_Mat.mat";
    const string RockRampFbxPath = "Assets/07_Models/Level1Props/RockRamp/RockRamp.fbx";
    const string RockRampMatPath = "Assets/07_Models/Level1Props/RockRamp/RockRamp_Mat.mat";
    const string RockRampAlbedoPath = "Assets/07_Models/Level1Props/RockRamp/RockRamp_Albedo.png";
    const string RockRampNormalPath = "Assets/07_Models/Level1Props/RockRamp/RockRamp_Normal.png";
    const string FloorRockFbxPath = "Assets/07_Models/Level1Props/FloorRock/FloorRock.fbx";
    const string FloorRockMatPath = "Assets/07_Models/Level1Props/FloorRock/FloorRock_Mat.mat";
    const string FloorRockAlbedoPath = "Assets/07_Models/Level1Props/FloorRock/FloorRock_Albedo.png";
    const string Grass2TallFbxPath = "Assets/07_Models/Level1Props/Vegetation2/Grass2_Tall.fbx";
    const string Grass2FernFbxPath = "Assets/07_Models/Level1Props/Vegetation2/Grass2_Fern.fbx";
    const string Veg2MatPath = "Assets/07_Models/Level1Props/Vegetation2/Vegetation2_Mat.mat";
    const string Veg2AlbedoPath = "Assets/07_Models/Level1Props/Vegetation2/Vegetation2_Albedo.png";
    const string Veg2NormalPath = "Assets/07_Models/Level1Props/Vegetation2/Vegetation2_Normal.png";
    const string GrassPrefabPath = "Assets/02_Prefabs/Resources/LevelModels/Grass1.prefab";
    const string GrassClumpPath = "Assets/07_Models/NaturalezaModular/Prefabs/Vegetacion/GrassClump1.prefab";
    const string RoofFirePath = "Assets/02_Prefabs/Resources/VillageVFX/Fire_HouseRoof.prefab";
    const string SmallFirePath = "Assets/02_Prefabs/Resources/VillageVFX/Fire_HouseSmall.prefab";
    const string GrassFirePath = "Assets/02_Prefabs/Resources/VillageVFX/Fire_GrassPatch.prefab";

    static readonly string[] TargetScenes =
    {
        "Assets/00_Scenes/Pueblo_01_Blockout.unity",
        "Assets/00_Scenes/Pueblo_Online.unity"
    };

    static readonly string[] AllLabelCleanupScenes =
    {
        "Assets/00_Scenes/Pueblo_01_Blockout.unity",
        "Assets/00_Scenes/Pueblo_Online.unity",
        "Assets/00_Scenes/Supervivencia_02.unity",
        "Assets/00_Scenes/ShootEmUp_03.unity"
    };

    // Additional burning grass spots strictly in the background meadow (Z = +3.8..+5.2, never blocking Z = 0 road!)
    static readonly Vector3[] ExtraGrassFires =
    {
        new Vector3(5.5f,   0f, 4.4f),
        new Vector3(22.5f,  0f, 4.8f),
        new Vector3(44.0f,  0f, 4.2f),
        new Vector3(63.5f,  0f, 4.6f),
        new Vector3(114.0f, 0f, 4.3f),
        new Vector3(127.5f, 0f, 4.9f),
        new Vector3(145.5f, 0f, 4.1f),
        new Vector3(161.5f, 0f, 4.5f),
        new Vector3(203.0f, 0f, 4.4f),
        new Vector3(217.5f, 0f, 4.8f),
    };

    static VillageNightAndFortressSetup()
    {
        if (Application.isBatchMode) return;
        if (EditorPrefs.GetBool(AutoRunKey, false)) return;
        EditorApplication.update += WaitAndRunAutoSetup;
    }

    static void WaitAndRunAutoSetup()
    {
        if (EditorPrefs.GetBool(AutoRunKey, false))
        {
            EditorApplication.update -= WaitAndRunAutoSetup;
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= WaitAndRunAutoSetup;
        EditorPrefs.SetBool(AutoRunKey, true);
        ApplyAll();
    }

    [MenuItem("Battle in Kingdoms/Nivel 1/Aplicar noche, llamas, muros grises e interruptor")]
    public static void ApplyAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Sal de Play Mode antes de aplicar los cambios nocturnos y de fortaleza del Nivel 1.");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        EnsureMageVfxMaterials();

        var stoneWallFbx = AssetDatabase.LoadAssetAtPath<GameObject>(StoneWallFbxPath);
        var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(StoneWallMatPath);
        var grassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassPrefabPath);
        var grassClumpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassClumpPath);
        var roofFirePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoofFirePath);
        var smallFirePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmallFirePath);
        var grassFirePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassFirePath);
        var grassGroundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Village_Grass.mat")
                          ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/07_Models/Grass1/Grass1_Mat.mat");

        if (!stoneWallFbx || !stoneMat)
            Debug.LogWarning("CastleWall_Stone.fbx o CastleWalls_Mat.mat no encontrado en Assets/07_Models/GameplayProps/CastleWalls/");

        var ironMat = CreateOrLoadMat("Assets/03_Materials/Village_SwitchIron.mat", new Color(0.18f, 0.20f, 0.24f, 1f), 0.78f, 0.45f, false);
        var runeMat = CreateOrLoadMat("Assets/03_Materials/Village_SwitchRune.mat", new Color(0.22f, 0.78f, 1.0f, 1f), 0.1f, 0.85f, true);

        Vector3 wallNativeSize = stoneWallFbx ? MeasureLocalBounds(stoneWallFbx) : new Vector3(4f, 3f, 0.6f);

        string activeScene = EditorSceneManager.GetActiveScene().path;
        try
        {
            foreach (var scenePath in TargetScenes)
            {
                if (!File.Exists(scenePath))
                {
                    Debug.LogWarning("Escena no encontrada: " + scenePath);
                    continue;
                }
                ApplyToScene(scenePath, stoneWallFbx, stoneMat, wallNativeSize, ironMat, runeMat,
                    grassPrefab, grassClumpPrefab, grassGroundMat, roofFirePrefab, smallFirePrefab, grassFirePrefab);
            }

            // Also remove unnecessary floating world TextMesh labels & Level 2 colored item bases!
            foreach (var extraScene in AllLabelCleanupScenes)
            {
                if (TargetScenes.Contains(extraScene) || !File.Exists(extraScene)) continue;
                var sc = EditorSceneManager.OpenScene(extraScene, OpenSceneMode.Single);
                int cleaned = RemoveUnnecessaryWorldTextMeshes();
                int removedBases = 0;
                if (extraScene.Contains("ShootEmUp_03"))
                {
                    // Extend Level 3 starting floor seamlessly to the LEFT using the EXACT material & height of the existing ground!
                    var oldEdge = GameObject.Find("Extension bordes · Nivel 3");
                    if (oldEdge) UnityEngine.Object.DestroyImmediate(oldEdge);
                    var edgeRoot = new GameObject("Extension bordes · Nivel 3").transform;

                    MeshRenderer sampleTop = null, sampleSub = null;
                    foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (!mr || mr.transform.IsChildOf(edgeRoot)) continue;
                        var b = mr.bounds;
                        if (b.min.x < 12f && b.max.x > 0f && Mathf.Abs(b.center.z) < 2.5f && b.size.x >= 4f)
                        {
                            if (b.max.y > -0.3f && b.max.y < 0.6f && b.size.y < 1.0f && sampleTop == null) sampleTop = mr;
                            else if (b.center.y < -0.4f && b.size.y >= 1.0f && sampleSub == null) sampleSub = mr;
                        }
                    }

                    if (sampleTop)
                    {
                        var tb = sampleTop.bounds;
                        var leftTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        leftTop.name = "Suelo extension izq";
                        UnityEngine.Object.DestroyImmediate(leftTop.GetComponent<Collider>());
                        leftTop.transform.SetParent(edgeRoot, false);
                        leftTop.transform.position = new Vector3(tb.min.x - 12.0f, tb.center.y, tb.center.z);
                        leftTop.transform.localScale = new Vector3(24.5f, tb.size.y, tb.size.z);
                        leftTop.GetComponent<MeshRenderer>().sharedMaterial = sampleTop.sharedMaterial;
                    }
                    if (sampleSub)
                    {
                        var sb = sampleSub.bounds;
                        var leftSub = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        leftSub.name = "Subsuelo extension izq";
                        UnityEngine.Object.DestroyImmediate(leftSub.GetComponent<Collider>());
                        leftSub.transform.SetParent(edgeRoot, false);
                        leftSub.transform.position = new Vector3(sb.min.x - 12.0f, sb.center.y, sb.center.z);
                        leftSub.transform.localScale = new Vector3(24.5f, sb.size.y, sb.size.z);
                        leftSub.GetComponent<MeshRenderer>().sharedMaterial = sampleSub.sharedMaterial;
                    }
                    removedBases++;
                }
                if (extraScene.Contains("Supervivencia_02"))
                {
                    var allObjs = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var t in allObjs)
                    {
                        if (!t) continue;
                        if (t.name.Equals("Señal de suministro", StringComparison.OrdinalIgnoreCase) ||
                            t.name.Equals("Llama interior", StringComparison.OrdinalIgnoreCase))
                        {
                            UnityEngine.Object.DestroyImmediate(t.gameObject);
                            removedBases++;
                        }
                        else if (t.name.Equals("ItemArmor", StringComparison.OrdinalIgnoreCase))
                        {
                            t.localRotation = Quaternion.Euler(0f, 180f, 0f);
                            EditorUtility.SetDirty(t);
                            removedBases++;
                        }
                    }
                }
                if (cleaned > 0 || removedBases > 0)
                {
                    EditorSceneManager.MarkSceneDirty(sc);
                    EditorSceneManager.SaveScene(sc);
                    Debug.Log($"{Path.GetFileName(extraScene)}: {cleaned} etiquetas TextMesh y {removedBases} bases de colores eliminadas.");
                }
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(activeScene) && File.Exists(activeScene))
                EditorSceneManager.OpenScene(activeScene, OpenSceneMode.Single);
        }

        EditorPrefs.SetBool(AutoRunKey, true);
        AssetDatabase.SaveAssets();
        Debug.Log("VILLAGE_NIGHT_FORTRESS_PASS_V4: Copas de árboles restauradas arriba en sus troncos, bases de colores y textos quitados en Nivel 2, y modelos 3D de ítems sellados sin agujeros.");
    }

    static void ApplyToScene(
        string scenePath,
        GameObject stoneWallFbx,
        Material stoneMat,
        Vector3 wallNativeSize,
        Material ironMat,
        Material runeMat,
        GameObject grassPrefab,
        GameObject grassClumpPrefab,
        Material grassGroundMat,
        GameObject roofFirePrefab,
        GameObject smallFirePrefab,
        GameObject grassFirePrefab)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // 1. Balanced moonlit night lighting (clear & readable, NOT too dark!)
        ApplyBalancedNightLighting();

        // 1b. Raise 3-layer parallax properly above the horizon so pine trees stand tall behind the village (never sunk underground like bushes!)
        RaiseParallaxLayersToHorizon();

        // 2. Ensure continuous visible meadow ground + dark canyon/sub-ground walls + 100% Grass1 3D coverage (ZERO bare green planes!)
        int grassAdded = EnsureMeadowGroundAndExtraGrass(grassPrefab, grassClumpPrefab, grassGroundMat);

        // 3. Extra flames on houses & burning grass + warm flickering fire lights
        int extraFires = BuildNightFlamesAndLights(roofFirePrefab, smallFirePrefab, grassFirePrefab);

        // 4. Upright full-height grey stone cladding (CastleWall_Stone.fbx) matching exact world bounds -> ZERO invisible walls!
        int wallPanels = CladFortressAndPillars(stoneWallFbx, stoneMat, wallNativeSize, smallFirePrefab);

        // 5. 3D interactive runic gate switch + fortified rising portcullis gate
        BuildGateSwitchAndPortcullis(stoneMat, ironMat, runeMat);

        // 5b. Remove unnecessary raw Unity placeholder stalls/cubes + clad ALL ramps (including Fortaleza_entrada & Fortaleza_corredor!)
        //     with mossy Bridge rock ramps (zero z-fighting!) + dress untextured grey gameplay platforms with FloorRock.fbx!
        int placeholdersRemoved = CleanUnnecessaryPlaceholderProps();
        var (rampsPlaced, veg2Placed) = BuildRockRampsAndVegetation();
        int floorRocksPlaced = CladUntexturedPlatformsWithFloorRock();

        // 5c. Optimize overcrowded overlapping trees & disable shadows on foliage/background props for smooth FPS
        int treesThinned = OptimizeDenseTreesAndFoliage();
        int shadowsOptimized = OptimizeLevel1RenderShadows();

        // 5d. Relocate any melee enemies trapped in stepping-stone gaps/ramps onto wide flat walkable combat zones
        int enemiesMoved = RepositionTrappedEnemies();

        // 6. Remove all unnecessary floating TextMesh world labels in Level 1
        int removedLabels = RemoveUnnecessaryWorldTextMeshes();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"{Path.GetFileName(scenePath)}: noche luminosa, parallax alto, +{grassAdded} pasto/muros foso, +{extraFires} llamas, {wallPanels} muros grises, +{rampsPlaced} rocas subida 2D, +{veg2Placed} Grass2/helechos, -{treesThinned} arboles densos, {shadowsOptimized} sombras fondo opt, {enemiesMoved} enemigos reubicados, {removedLabels} textos quitados.");
    }

    static void ApplyBalancedNightLighting()
    {
        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Light dirLight = lights.FirstOrDefault(l => l.type == LightType.Directional);
        if (dirLight)
        {
            // Bright crisp moonlight: atmospheric night mood while keeping heroes, enemies, houses and terrain clearly lit!
            dirLight.color = new Color(0.80f, 0.87f, 1.0f, 1f);
            dirLight.intensity = 1.22f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.46f;
            dirLight.shadowBias = 0.05f;
            dirLight.shadowNormalBias = 0.4f;
            dirLight.transform.rotation = Quaternion.Euler(38f, -26f, 0f);
            EditorUtility.SetDirty(dirLight);
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.46f, 0.54f, 0.72f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.42f, 0.54f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.27f, 0.34f, 1f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.11f, 0.16f, 0.29f, 1f);
        RenderSettings.fogStartDistance = 48f;
        RenderSettings.fogEndDistance = 185f;
    }

    static void RaiseParallaxLayersToHorizon()
    {
        var backdrop = UnityEngine.Object.FindAnyObjectByType<VillageParallaxBackdrop>(FindObjectsInactive.Include);
        if (!backdrop || backdrop.layers == null) return;

        foreach (var layer in backdrop.layers)
        {
            if (layer == null) continue;
            if (layer.name.Contains("01_"))
            {
                layer.baseY = 11.5f;
                layer.height = 58f;
            }
            else if (layer.name.Contains("02_"))
            {
                layer.baseY = 10.5f;
                layer.height = 44f;
            }
            else if (layer.name.Contains("03_"))
            {
                layer.baseY = 8.8f;
                layer.height = 34f;
            }
        }
        backdrop.RebuildLayers();
        EditorUtility.SetDirty(backdrop);
    }

    static int RemoveUnnecessaryWorldTextMeshes()
    {
        int removed = 0;
        var labels = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var tm in labels)
        {
            if (!tm) continue;
            var go = tm.gameObject;
            // If this GameObject is ONLY a floating world label (only Transform + MeshRenderer + TextMesh), destroy it cleanly!
            var comps = go.GetComponents<Component>();
            bool standaloneLabel = comps.Length <= 3 && go.transform.childCount == 0
                && !go.GetComponent<Collider>() && !go.GetComponent<MonoBehaviour>();
            if (standaloneLabel)
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
            else
            {
                tm.text = "";
                var mr = go.GetComponent<MeshRenderer>();
                if (mr) mr.enabled = false;
                EditorUtility.SetDirty(tm);
            }
            removed++;
        }
        return removed;
    }

    static int EnsureMeadowGroundAndExtraGrass(GameObject grassPrefab, GameObject grassClumpPrefab, Material fallbackGrassMat)
    {
        var oldGround = GameObject.Find(ExtraGroundRootName);
        if (oldGround) UnityEngine.Object.DestroyImmediate(oldGround);
        var oldGrass = GameObject.Find(ExtraGrassRootName);
        if (oldGrass) UnityEngine.Object.DestroyImmediate(oldGrass);

        var groundRoot = new GameObject(ExtraGroundRootName).transform;
        var grassRoot = new GameObject(ExtraGrassRootName).transform;
        int added = 0;

        var earthWallMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Village_Dirt.mat")
                        ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/03_Materials/Village_Rock.mat")
                        ?? CreateOrLoadMat("Assets/03_Materials/Village_DarkEarthWall.mat", new Color(0.24f, 0.18f, 0.13f, 1f), 0f, 0.08f, false);
        var darkSoilMat = CreateOrLoadMat("Assets/03_Materials/Village_MeadowSoil.mat", new Color(0.16f, 0.25f, 0.11f, 1f), 0f, 0.08f, false);

        var allRenderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var existingMeadows = allRenderers.Where(r => r && r.gameObject.name == "Pradera de fondo").ToList();

        // 0. Seal ALL underground pit gaps (especially behind the poison river Arroyo X=70..100!) with solid dark rock/earth retaining walls
        //    so parallax trees & sky NEVER peek through underground below the road or river!
        {
            // Back canyon wall directly behind the poison river (Z = 4.9, Y = -5.5..+0.05)
            var riverWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            riverWall.name = "Muro roca · Fondo arroyo";
            UnityEngine.Object.DestroyImmediate(riverWall.GetComponent<Collider>());
            riverWall.transform.SetParent(groundRoot, false);
            riverWall.transform.position = new Vector3(85.0f, -2.75f, 5.15f);
            riverWall.transform.localScale = new Vector3(32.0f, 5.6f, 0.9f);
            riverWall.GetComponent<MeshRenderer>().sharedMaterial = earthWallMat;
            added++;

            // Continuous underground dark-earth backing skirt behind all pits/cliffs across the 240m level
            var subSkirt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            subSkirt.name = "Muro tierra · Subsuelo continuo";
            UnityEngine.Object.DestroyImmediate(subSkirt.GetComponent<Collider>());
            subSkirt.transform.SetParent(groundRoot, false);
            subSkirt.transform.position = new Vector3(120.0f, -5.2f, 5.35f);
            subSkirt.transform.localScale = new Vector3(296.0f, 9.2f, 0.7f);
            subSkirt.GetComponent<MeshRenderer>().sharedMaterial = earthWallMat;
            added++;

            // Seamless foreground road + subsoil extension past LEFT & RIGHT edges using the EXACT materials
            // of the scene's existing road ("Hierba") & earth ("Terreno" / "Suelo patio") — ZERO grey & ZERO height step!
            var refLeftTop = allRenderers.FirstOrDefault(r => r && r.gameObject.name == "Hierba" && r.bounds.min.x < 10f);
            var refLeftDirt = allRenderers.FirstOrDefault(r => r && r.gameObject.name == "Terreno" && r.bounds.min.x < 10f);
            var refRightTop = allRenderers.FirstOrDefault(r => r && r.gameObject.name == "Hierba patio") ?? refLeftTop;
            var refRightDirt = allRenderers.FirstOrDefault(r => r && r.gameObject.name == "Suelo patio") ?? refLeftDirt;

            if (refLeftTop)
            {
                var b = refLeftTop.bounds;
                var leftTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leftTop.name = "Extension borde izq · pasto";
                UnityEngine.Object.DestroyImmediate(leftTop.GetComponent<Collider>());
                leftTop.transform.SetParent(groundRoot, false);
                leftTop.transform.position = new Vector3(b.min.x - 12.0f, b.center.y, b.center.z);
                leftTop.transform.localScale = new Vector3(24.5f, b.size.y, b.size.z);
                leftTop.GetComponent<MeshRenderer>().sharedMaterial = refLeftTop.sharedMaterial;
                added++;
            }
            if (refLeftDirt)
            {
                var b = refLeftDirt.bounds;
                var leftDirt = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leftDirt.name = "Extension borde izq · tierra";
                UnityEngine.Object.DestroyImmediate(leftDirt.GetComponent<Collider>());
                leftDirt.transform.SetParent(groundRoot, false);
                leftDirt.transform.position = new Vector3(b.min.x - 12.0f, b.center.y, b.center.z);
                leftDirt.transform.localScale = new Vector3(24.5f, b.size.y, b.size.z);
                leftDirt.GetComponent<MeshRenderer>().sharedMaterial = refLeftDirt.sharedMaterial;
                added++;
            }
            if (refRightTop)
            {
                var b = refRightTop.bounds;
                var rightTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rightTop.name = "Extension borde der · pasto";
                UnityEngine.Object.DestroyImmediate(rightTop.GetComponent<Collider>());
                rightTop.transform.SetParent(groundRoot, false);
                rightTop.transform.position = new Vector3(b.max.x + 12.0f, b.center.y, b.center.z);
                rightTop.transform.localScale = new Vector3(24.5f, b.size.y, b.size.z);
                rightTop.GetComponent<MeshRenderer>().sharedMaterial = refRightTop.sharedMaterial;
                added++;
            }
            if (refRightDirt)
            {
                var b = refRightDirt.bounds;
                var rightDirt = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rightDirt.name = "Extension borde der · tierra";
                UnityEngine.Object.DestroyImmediate(rightDirt.GetComponent<Collider>());
                rightDirt.transform.SetParent(groundRoot, false);
                rightDirt.transform.position = new Vector3(b.max.x + 12.0f, b.center.y, b.center.z);
                rightDirt.transform.localScale = new Vector3(24.5f, b.size.y, b.size.z);
                rightDirt.GetComponent<MeshRenderer>().sharedMaterial = refRightDirt.sharedMaterial;
                added++;
            }

            // Hide ugly raw grey boundary wall pillars at the left/right edges (invisible collision stays intact!)
            foreach (var mr in allRenderers)
            {
                if (!mr) continue;
                var go = mr.gameObject;
                float x = go.transform.position.x;
                if ((x < 1.2f || x > 235.5f) && Mathf.Abs(go.transform.position.z) < 2.5f && mr.bounds.size.y > 3.5f)
                {
                    var mat = mr.sharedMaterial;
                    bool isGrey = !mat || mat.name == "Lit" || mat.name.Contains("Default")
                        || (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") == null);
                    if (isGrey)
                    {
                        mr.enabled = false;
                        EditorUtility.SetDirty(mr);
                    }
                }
            }
        }

        // 1. Expand every existing "Pradera de fondo" backward to Z = +17 (keeping dark forest soil backing so Grass1 blends seamlessly!)
        foreach (var mr in existingMeadows)
        {
            mr.enabled = true;
            mr.sharedMaterial = darkSoilMat;
            var tr = mr.transform;
            if (tr.localScale.z < 14.5f)
            {
                tr.position = new Vector3(tr.position.x, tr.position.y, 9.5f);
                tr.localScale = new Vector3(tr.localScale.x, tr.localScale.y, 15.0f);
                EditorUtility.SetDirty(tr);
            }
        }

        // 2. Fill EVERY missing background ground span across the entire level (-14 .. 255)
        //    AND carpet 100% of EVERY SINGLE ONE edge-to-edge with 3D Grass1 tiles (ZERO naked flat green rectangles!)
        var bgSpans = new (string label, float xMin, float xMax, float zMin, float zMax)[]
        {
            ("Pradera inicio",         -14f,   1f,  2.0f, 17.0f),
            ("Pradera detras arroyo",   70f, 100f,  5.2f, 17.0f), // Behind the poison river canyon wall!
            ("Pradera bosque fondo",   142f, 172f,  2.0f, 17.0f),
            ("Pradera detras fort",    166f, 200f,  4.2f, 17.0f),
            ("Pradera camino y torre", 192f, 255f,  2.0f, 17.0f),
        };

        Vector3 grassNative = grassPrefab ? MeasureLocalBounds(grassPrefab) : new Vector3(1f, 0.2f, 1f);
        float gw = Mathf.Max(0.2f, grassNative.x);
        float gd = Mathf.Max(0.2f, grassNative.z);

        foreach (var sp in bgSpans)
        {
            float cx = (sp.xMin + sp.xMax) * 0.5f;
            float cz = (sp.zMin + sp.zMax) * 0.5f;
            float w = sp.xMax - sp.xMin;
            float d = sp.zMax - sp.zMin;
            float topY = VillageTerrainProfile.Height(Mathf.Clamp(cx, 2f, 236f)) - 0.12f;

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = sp.label;
            UnityEngine.Object.DestroyImmediate(slab.GetComponent<Collider>());
            slab.transform.SetParent(groundRoot, false);
            slab.transform.position = new Vector3(cx, topY - 0.5f, cz);
            slab.transform.localScale = new Vector3(w, 1.0f, d);
            slab.GetComponent<MeshRenderer>().sharedMaterial = darkSoilMat;
            added++;

            // Tile 100% of this span edge-to-edge with 3D Grass1 models so ZERO flat green planes ever show!
            if (grassPrefab)
            {
                int cols = Mathf.Max(1, Mathf.RoundToInt(w / 2.6f));
                int rows = Mathf.Max(2, Mathf.RoundToInt(d / 2.5f));
                float cellW = w / cols;
                float cellD = d / rows;
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        float tx = sp.xMin + (c + 0.5f) * cellW;
                        float tz = sp.zMin + (r + 0.5f) * cellD;
                        int rotStep = (added * 3 + r * 2 + c) & 3;
                        bool swapped = (rotStep % 2) == 1;
                        var tile = (GameObject)PrefabUtility.InstantiatePrefab(grassPrefab, grassRoot);
                        tile.name = $"Pasto span · {added + 1:000}";
                        tile.transform.position = new Vector3(tx, topY + 0.01f, tz);
                        tile.transform.rotation = Quaternion.Euler(0f, rotStep * 90f, 0f);
                        tile.transform.localScale = new Vector3(
                            ((swapped ? cellD : cellW) / gw) * 1.06f,
                            1.65f,
                            ((swapped ? cellW : cellD) / gd) * 1.06f
                        );
                        added++;
                    }
                }
            }
        }

        // 3. FIRST repair any sunken Tree_Bark / Tree_CanopyCore / Tree_LeafCards sub-mesh overrides back to localPosition = (0,0,0)
        //    so canopies ALWAYS sit high on top of their trunks instead of sunk down like bushes!
        var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var treeSubMeshNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Tree_Bark", "Tree_CanopyCore", "Tree_LeafCards", "Mesh" };
        foreach (var t in allTransforms)
        {
            if (!t || !treeSubMeshNames.Contains(t.name)) continue;
            if (t.name == "Mesh" && (!t.parent || !(t.parent.name.StartsWith("Árbol", StringComparison.OrdinalIgnoreCase) || t.parent.name.StartsWith("Tree", StringComparison.OrdinalIgnoreCase))))
                continue;
            if (t.localPosition.sqrMagnitude > 0.0001f)
            {
                t.localPosition = Vector3.zero;
                EditorUtility.SetDirty(t);
            }
        }

        // Now audit ONLY top-level tree root objects (NEVER child mesh parts like Tree_CanopyCore / Tree_LeafCards!)
        var trees = allTransforms.Where(t =>
            t && t.gameObject.activeInHierarchy &&
            !treeSubMeshNames.Contains(t.name) &&
            (t.name.StartsWith("Árbol", StringComparison.OrdinalIgnoreCase)
             || t.name.StartsWith("Arbol", StringComparison.OrdinalIgnoreCase)
             || t.name.StartsWith("Tree", StringComparison.OrdinalIgnoreCase)) &&
            t.GetComponentsInChildren<Renderer>(false).Length > 0 &&
            !HasTreeAncestor(t))
            .ToList();

        foreach (var tree in trees)
        {
            var tb = ComputeBounds(tree.gameObject);
            if (tb.size.y < 1.5f) continue;

            if (tree.position.z > 15.0f)
                tree.position = new Vector3(tree.position.x, tree.position.y, 14.2f);

            float groundY = SampleVisibleMeadowOrGroundY(tree.position.x, tree.position.z);
            tb = ComputeBounds(tree.gameObject);
            float dy = (groundY - 0.14f) - tb.min.y;
            if (Mathf.Abs(dy) > 0.08f && Mathf.Abs(dy) < 6.0f)
            {
                tree.position += new Vector3(0f, dy, 0f);
                EditorUtility.SetDirty(tree);
            }
        }

        // 4. Populate lush 3D grass on ALL green house-yard floors ("Ground · casa ...") AND across the extended back meadow!
        var rng = new System.Random(4207);

        // 4A. Lush 3D grass blades & tufts across the green floors around every house yard ("Ground · casa ...")
        var houseGrounds = allRenderers
            .Where(r => r && r.enabled && (r.gameObject.name.IndexOf("Ground · casa", StringComparison.OrdinalIgnoreCase) >= 0
                                        || r.gameObject.name.IndexOf("Jardines", StringComparison.OrdinalIgnoreCase) >= 0))
            .ToList();

        foreach (var hg in houseGrounds)
        {
            Bounds hb = hg.bounds;
            float y = hb.max.y + 0.01f;
            float zStart = Mathf.Max(hb.min.z + 0.35f, 2.35f); // Strictly behind the Z=0 playable road!
            float zEnd = hb.max.z - 0.25f;
            if (zEnd <= zStart + 0.3f) continue;

            int cols = Mathf.Max(1, Mathf.RoundToInt(hb.size.x / 4.0f));
            int rows = Mathf.Max(1, Mathf.RoundToInt((zEnd - zStart) / 3.6f));
            float stepX = hb.size.x / cols;
            float stepZ = (zEnd - zStart) / rows;

            for (int rIdx = 0; rIdx < rows; rIdx++)
            {
                for (int cIdx = 0; cIdx < cols; cIdx++)
                {
                    float gx = hb.min.x + (cIdx + 0.5f) * stepX + (float)(rng.NextDouble() - 0.5) * 0.45f;
                    float gz = zStart + (rIdx + 0.5f) * stepZ + (float)(rng.NextDouble() - 0.5) * 0.35f;

                    if (grassPrefab)
                    {
                        var tile = (GameObject)PrefabUtility.InstantiatePrefab(grassPrefab, grassRoot);
                        tile.name = $"Pasto casa · {added + 1:000}";
                        tile.transform.position = new Vector3(gx, y, gz);
                        tile.transform.rotation = Quaternion.Euler(0f, ((rIdx + cIdx) & 3) * 90f, 0f);
                        tile.transform.localScale = new Vector3((stepX * 1.02f) / gw, 1.55f, (stepZ * 1.02f) / gd);
                        DisableFoliageShadows(tile);
                        added++;
                    }

                    if (grassClumpPrefab && rng.NextDouble() < 0.28)
                    {
                        var tuft = (GameObject)PrefabUtility.InstantiatePrefab(grassClumpPrefab, grassRoot);
                        tuft.name = $"Mata pasto · {added + 1:000}";
                        foreach (var col in tuft.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                        tuft.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                        float sc = 0.85f + (float)rng.NextDouble() * 0.40f;
                        tuft.transform.localScale = Vector3.one * sc;
                        var tb = ComputeBounds(tuft);
                        tuft.transform.position = new Vector3(gx, y, gz) - new Vector3(tb.center.x, tb.min.y + 0.03f, tb.center.z);
                        DisableFoliageShadows(tuft);
                        added++;
                    }
                }
            }
        }

        // 4B. Carpet the back strip efficiently (wider tiles, no shadows -> ~65% fewer draw calls!)
        if (grassPrefab)
        {
            for (float x = 3f; x <= 142f; x += 5.4f)
            {
                if (x >= 70f && x <= 100f) continue;
                float gz = 14.3f;
                float y = SampleVisibleMeadowOrGroundY(x, gz) + 0.01f;
                var tile = (GameObject)PrefabUtility.InstantiatePrefab(grassPrefab, grassRoot);
                tile.name = $"Pasto fondo · {added + 1:000}";
                tile.transform.position = new Vector3(x, y, gz);
                tile.transform.rotation = Quaternion.Euler(0f, (added & 3) * 90f, 0f);
                tile.transform.localScale = new Vector3(5.65f / gw, 1.65f, 5.2f / gd);
                DisableFoliageShadows(tile);
                added++;

                if (grassClumpPrefab && rng.NextDouble() < 0.30)
                {
                    float tz = 2.8f + (float)rng.NextDouble() * 1.8f;
                    float ty = SampleVisibleMeadowOrGroundY(x, tz);
                    var tuft = (GameObject)PrefabUtility.InstantiatePrefab(grassClumpPrefab, grassRoot);
                    tuft.name = $"Mata borde · {added + 1:000}";
                    foreach (var col in tuft.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                    tuft.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                    tuft.transform.localScale = Vector3.one * (0.78f + (float)rng.NextDouble() * 0.38f);
                    var tb = ComputeBounds(tuft);
                    tuft.transform.position = new Vector3(x, ty, tz) - new Vector3(tb.center.x, tb.min.y + 0.03f, tb.center.z);
                    DisableFoliageShadows(tuft);
                    added++;
                }
            }
        }

        return added;
    }

    static int BuildNightFlamesAndLights(GameObject roofFirePrefab, GameObject smallFirePrefab, GameObject grassFirePrefab)
    {
        var old = GameObject.Find(NightVfxRootName);
        if (old) UnityEngine.Object.DestroyImmediate(old);

        var root = new GameObject(NightVfxRootName).transform;
        int count = 0;

        var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var houses = allTransforms
            .Where(t => t && t.name.StartsWith("Casa", StringComparison.OrdinalIgnoreCase)
                     && !t.name.Contains("entramado")
                     && t.GetComponentsInChildren<Renderer>(false).Length > 0)
            .OrderBy(t => t.position.x)
            .ToList();

        var topHouses = new List<Transform>();
        foreach (var h in houses)
        {
            if (h.parent && h.parent.name.StartsWith("Casa", StringComparison.OrdinalIgnoreCase)) continue;
            if (topHouses.Any(prev => Vector3.Distance(prev.position, h.position) < 2.2f)) continue;
            topHouses.Add(h);
        }

        for (int i = 0; i < topHouses.Count; i++)
        {
            var house = topHouses[i];
            var b = ComputeBounds(house.gameObject);
            if (b.size.y < 1.5f) continue;

            if (roofFirePrefab)
            {
                float side = (i % 2 == 0) ? -0.32f : 0.32f;
                var rf = (GameObject)PrefabUtility.InstantiatePrefab(roofFirePrefab, root);
                rf.name = $"Llama tejado noche · {house.name}";
                rf.transform.position = new Vector3(
                    b.center.x + b.extents.x * side,
                    Mathf.Lerp(b.min.y, b.max.y, 0.70f),
                    b.min.z + b.extents.z * 0.25f
                );
                rf.transform.localScale = Vector3.one * (0.85f + (i % 3) * 0.14f);
                count++;
            }

            if (smallFirePrefab)
            {
                float side2 = (i % 2 == 0) ? 0.42f : -0.38f;
                var sf = (GameObject)PrefabUtility.InstantiatePrefab(smallFirePrefab, root);
                sf.name = $"Llama ventana noche · {house.name}";
                sf.transform.position = new Vector3(
                    b.center.x + b.extents.x * side2,
                    Mathf.Lerp(b.min.y, b.max.y, 0.28f),
                    b.min.z - 0.08f
                );
                sf.transform.localScale = Vector3.one * 0.9f;
                count++;
            }

            // Place flickering PointLights on every 2nd house (with wider range) to cut URP additional-light GPU cost by 50%+!
            if (i % 2 == 0)
            {
                CreateFireLight(
                    root,
                    $"Luz fuego · {house.name}",
                    new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.48f), b.min.z - 1.4f),
                    range: 16.5f,
                    intensity: 3.1f,
                    amplitude: 0.65f
                );
                count++;
            }
        }

        if (grassFirePrefab)
        {
            for (int i = 0; i < ExtraGrassFires.Length; i++)
            {
                var loc = ExtraGrassFires[i];
                float y = SampleVisibleMeadowOrGroundY(loc.x, loc.z);
                var patch = (GameObject)PrefabUtility.InstantiatePrefab(grassFirePrefab, root);
                patch.name = $"Pasto en llamas · {i + 1:00}";
                patch.transform.position = new Vector3(loc.x, y, loc.z);
                patch.transform.rotation = Quaternion.Euler(0f, (i * 53f + 22f) % 360f, 0f);
                patch.transform.localScale = Vector3.one * (0.95f + (i % 3) * 0.16f);
                count++;

                if (i == 2 || i == 7)
                {
                    CreateFireLight(
                        root,
                        $"Luz pasto · {i + 1:00}",
                        new Vector3(loc.x, y + 1.15f, loc.z - 0.8f),
                        range: 11f,
                        intensity: 1.9f,
                        amplitude: 0.45f
                    );
                    count++;
                }
            }
        }

        return count;
    }

    static int CladFortressAndPillars(GameObject stoneWallFbx, Material stoneMat, Vector3 nativeSize, GameObject smallFirePrefab)
    {
        var old = GameObject.Find(StoneWallsRootName);
        if (old) UnityEngine.Object.DestroyImmediate(old);

        var root = new GameObject(StoneWallsRootName).transform;
        int panels = 0;

        // A. Fortaleza del Bosque (X = 167..193): clad Muro interior, Terraces, Vaults, Pillars & upgrade Torches!
        var fortress = GameObject.Find("Fortaleza del Bosque");
        if (fortress)
        {
            foreach (Transform child in fortress.GetComponentsInChildren<Transform>(true))
            {
                if (!child || child == fortress.transform) continue;
                var mr = child.GetComponent<MeshRenderer>();
                if (!mr) continue;

                if (child.name == "Muro interior")
                {
                    var wb = GetWorldBounds(child.gameObject);
                    if (stoneWallFbx)
                    {
                        mr.enabled = false;
                        panels += PlaceUprightWallBounds(root, stoneWallFbx, stoneMat, nativeSize, wb, "Muro gris · Fortaleza");
                    }
                    else if (stoneMat) { mr.enabled = true; mr.sharedMaterial = stoneMat; }
                }
                else if (child.name.StartsWith("Terraza de piedra"))
                {
                    // Always keep solid terrace core visible with CastleWalls_Mat + add crisp 3D front face!
                    mr.enabled = true;
                    if (stoneMat) mr.sharedMaterial = stoneMat;
                    var wb = GetWorldBounds(child.gameObject);
                    if (stoneWallFbx && wb.size.y >= 1.2f)
                    {
                        var frontBounds = new Bounds(
                            new Vector3(wb.center.x, wb.center.y, wb.min.z + 0.18f),
                            new Vector3(wb.size.x, wb.size.y, 0.42f));
                        panels += PlaceUprightWallBounds(root, stoneWallFbx, stoneMat, nativeSize, frontBounds, "Frente terraza · Piedra");
                    }
                }
                else if (child.name == "Pilar del arco" || child.name == "Bóveda sólida" || child.name == "Frente entre bóvedas")
                {
                    mr.enabled = true;
                    if (stoneMat) mr.sharedMaterial = stoneMat;
                }
                else if (child.name == "Llama de la antorcha")
                {
                    mr.enabled = false;
                    if (smallFirePrefab)
                    {
                        var flame = (GameObject)PrefabUtility.InstantiatePrefab(smallFirePrefab, root);
                        flame.name = "Llama antorcha fortaleza";
                        flame.transform.position = child.position - Vector3.up * 0.22f;
                        flame.transform.localScale = Vector3.one * 0.52f;
                    }
                    CreateFireLight(root, "Luz antorcha fortaleza", child.position + new Vector3(0f, 0.25f, -0.75f), 11f, 2.8f, 0.5f);
                }
            }
        }

        // B. Other fortress sections ("Fortaleza · cuerpo de guardia") — NOTE: Fortaleza_entrada & Fortaleza_corredor are sloped ramps clad with RockRamp (bridge.glb)!
        foreach (string fname in new[] { "Fortaleza · cuerpo de guardia" })
        {
            var fObj = GameObject.Find(fname);
            if (!fObj) continue;
            foreach (var mr in fObj.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr || !mr.gameObject.activeInHierarchy) continue;
                var wb = GetWorldBounds(mr.gameObject);
                // NEVER hide a solid collider wall unless our upright 3D stone panels fill 100% of its world bounds!
                if (stoneMat) mr.sharedMaterial = stoneMat;
                if (stoneWallFbx && wb.size.y >= 2.2f && wb.size.x >= 2.0f && wb.center.z >= 0.8f)
                {
                    mr.enabled = true; // Keep solid grey masonry core behind 3D stone panels -> ZERO invisible holes!
                    panels += PlaceUprightWallBounds(root, stoneWallFbx, stoneMat, nativeSize, wb, $"Muro gris · {fname}");
                }
                else
                {
                    mr.enabled = true;
                }
            }
        }

        // C. Seal Pillars ("Base del sello elevado" & "Base del sello elevado (1)"):
        //    Use EXACT world collider bounds + 100% upright CastleWall_Stone panels + visible stone core -> ZERO invisible walls & NEVER upside down!
        foreach (string pillarName in new[] { "Base del sello elevado", "Base del sello elevado (1)" })
        {
            var pillar = GameObject.Find(pillarName);
            if (!pillar) continue;
            var mr = pillar.GetComponent<MeshRenderer>();
            if (mr)
            {
                mr.enabled = true; // Keep solid grey stone pillar core 100% visible (ZERO invisible collider!)
                if (stoneMat) mr.sharedMaterial = stoneMat;
                EditorUtility.SetDirty(mr);
            }
            if (stoneWallFbx)
            {
                var wb = GetWorldBounds(pillar);
                // Clad the full upright bounds cleanly (100% vertical from wb.min.y to wb.max.y, NEVER rotated/flipped!)
                var cladBounds = new Bounds(wb.center, new Vector3(wb.size.x + 0.08f, wb.size.y, wb.size.z + 0.08f));
                panels += PlaceUprightWallBounds(root, stoneWallFbx, stoneMat, nativeSize, cladBounds, $"Piedra · {pillarName}");
            }
        }

        return panels;
    }

    /// <summary>
    /// Places upright (never flipped/sideways) CastleWall_Stone panels filling 100% of a world-space AABB
    /// from bounds.min.y to bounds.max.y and bounds.min.x to bounds.max.x.
    /// </summary>
    static int PlaceUprightWallBounds(
        Transform parent,
        GameObject fbx,
        Material stoneMat,
        Vector3 nativeSize,
        Bounds wb,
        string label)
    {
        float width = Mathf.Max(0.2f, wb.size.x);
        float height = Mathf.Max(0.2f, wb.size.y);
        float depth = Mathf.Max(0.32f, wb.size.z);

        int tilesX = Mathf.Max(1, Mathf.RoundToInt(width / 4.8f));
        float spanW = width / tilesX;
        int placed = 0;

        for (int i = 0; i < tilesX; i++)
        {
            float cx = wb.min.x + spanW * (i + 0.5f);
            Vector3 bottomCenter = new Vector3(cx, wb.min.y, wb.center.z);

            var panel = (GameObject)PrefabUtility.InstantiatePrefab(fbx, parent);
            panel.name = tilesX > 1 ? $"{label} ({i + 1})" : label;

            foreach (var col in panel.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);

            // Reset transform first, scale cleanly in local space, keep 100% upright facing camera (yaw = 180 or 0)
            panel.transform.position = Vector3.zero;
            panel.transform.rotation = Quaternion.identity;
            panel.transform.localScale = new Vector3(
                (spanW * 1.02f) / Mathf.Max(0.01f, nativeSize.x),
                (height * 1.01f) / Mathf.Max(0.01f, nativeSize.y),
                depth / Mathf.Max(0.01f, nativeSize.z)
            );
            panel.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var b = ComputeBounds(panel);
            panel.transform.position += bottomCenter - new Vector3(b.center.x, b.min.y, b.center.z);

            if (stoneMat)
            {
                foreach (var r in panel.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = stoneMat;
            }
            placed++;
        }
        return placed;
    }

    static Bounds GetWorldBounds(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col && col.enabled) return col.bounds;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr)
        {
            bool was = mr.enabled;
            mr.enabled = true;
            var b = mr.bounds;
            mr.enabled = was;
            return b;
        }
        return new Bounds(go.transform.position, go.transform.lossyScale);
    }

    static void BuildGateSwitchAndPortcullis(Material stoneMat, Material ironMat, Material runeMat)
    {
        var game = UnityEngine.Object.FindAnyObjectByType<VillageGame>();
        if (!game) return;

        if (game.liftSeal)
        {
            var seal = game.liftSeal;
            var oldVis = seal.Find(SwitchVisualName);
            if (oldVis) UnityEngine.Object.DestroyImmediate(oldVis.gameObject);

            var sealMr = seal.GetComponent<MeshRenderer>();
            if (sealMr) sealMr.enabled = false;

            var holder = new GameObject(SwitchVisualName).transform;
            holder.SetParent(seal, false);
            var ps = seal.lossyScale;
            holder.localScale = new Vector3(
                Mathf.Abs(ps.x) > 0.001f ? 1f / ps.x : 1f,
                Mathf.Abs(ps.y) > 0.001f ? 1f / ps.y : 1f,
                Mathf.Abs(ps.z) > 0.001f ? 1f / ps.z : 1f
            );
            holder.localPosition = Vector3.zero;

            MakePart(holder, "Base piedra interruptor", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(2.55f, 0.22f, 2.45f), Quaternion.identity, stoneMat);
            MakePart(holder, "Marco hierro interruptor", PrimitiveType.Cube, new Vector3(0f, 0.14f, 0f), new Vector3(2.22f, 0.09f, 2.12f), Quaternion.identity, ironMat);

            foreach (float sx in new[] { -1.06f, 1.06f })
            {
                MakePart(holder, "Poste guia", PrimitiveType.Cylinder, new Vector3(sx, 0.34f, 0.75f), new Vector3(0.18f, 0.34f, 0.18f), Quaternion.identity, ironMat);
                MakePart(holder, "Remate poste", PrimitiveType.Sphere, new Vector3(sx, 0.68f, 0.75f), Vector3.one * 0.24f, Quaternion.identity, ironMat);
                foreach (float sz in new[] { -0.98f, 0.98f })
                    MakePart(holder, "Anclaje esquina", PrimitiveType.Cube, new Vector3(sx, 0.16f, sz), new Vector3(0.26f, 0.18f, 0.26f), Quaternion.identity, ironMat);
            }

            var movingPlate = new GameObject("Placa movil interruptor").transform;
            movingPlate.SetParent(holder, false);
            movingPlate.localPosition = new Vector3(0f, 0.24f, 0f);

            MakePart(movingPlate, "Placa hierro", PrimitiveType.Cube, Vector3.zero, new Vector3(1.78f, 0.16f, 1.66f), Quaternion.identity, ironMat);
            var glowList = new List<Renderer>();
            glowList.Add(MakePart(movingPlate, "Runa central", PrimitiveType.Cube, new Vector3(0f, 0.095f, 0f), new Vector3(1.25f, 0.04f, 1.15f), Quaternion.identity, runeMat));
            glowList.Add(MakePart(movingPlate, "Runa barra X", PrimitiveType.Cube, new Vector3(0f, 0.11f, 0f), new Vector3(1.52f, 0.035f, 0.24f), Quaternion.identity, runeMat));
            glowList.Add(MakePart(movingPlate, "Runa barra Z", PrimitiveType.Cube, new Vector3(0f, 0.11f, 0f), new Vector3(0.24f, 0.035f, 1.42f), Quaternion.identity, runeMat));
            MakePart(movingPlate, "Piston izquierdo", PrimitiveType.Cylinder, new Vector3(-0.62f, -0.14f, 0f), new Vector3(0.14f, 0.16f, 0.14f), Quaternion.identity, ironMat);
            MakePart(movingPlate, "Piston derecho", PrimitiveType.Cylinder, new Vector3(0.62f, -0.14f, 0f), new Vector3(0.14f, 0.16f, 0.14f), Quaternion.identity, ironMat);

            // Remove the floating green sphere ("Cristal del molino") near the gate switch platform
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t && t.name.Equals("Cristal del molino", StringComparison.OrdinalIgnoreCase))
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
            }

            var lightGo = new GameObject("Luz runica interruptor");
            lightGo.transform.SetParent(holder, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.72f, 0.25f);
            var rl = lightGo.AddComponent<Light>();
            rl.type = LightType.Point;
            rl.color = new Color(0.22f, 0.78f, 1.0f, 1f);
            rl.range = 4.8f;
            rl.intensity = 1.25f;

            var sw = seal.GetComponent<VillageGateSwitch>() ?? seal.gameObject.AddComponent<VillageGateSwitch>();
            sw.movingPlate = movingPlate;
            sw.runeCrystal = null;
            sw.glowRenderers = glowList.ToArray();
            sw.runeLight = rl;
            sw.linkedGate = game.gate;
            sw.pressDepth = 0.14f;
            sw.gateRaiseHeight = 5.8f;
            EditorUtility.SetDirty(sw);
        }

        if (game.gate)
        {
            var gate = game.gate;
            var oldGateVis = gate.Find(GateVisualName);
            if (oldGateVis) UnityEngine.Object.DestroyImmediate(oldGateVis.gameObject);

            var gateMr = gate.GetComponent<MeshRenderer>();
            if (gateMr) gateMr.enabled = false;

            var holder = new GameObject(GateVisualName).transform;
            holder.SetParent(gate, false);
            var gs = gate.lossyScale;
            holder.localScale = new Vector3(
                Mathf.Abs(gs.x) > 0.001f ? 1f / gs.x : 1f,
                Mathf.Abs(gs.y) > 0.001f ? 1f / gs.y : 1f,
                Mathf.Abs(gs.z) > 0.001f ? 1f / gs.z : 1f
            );
            holder.localPosition = Vector3.zero;

            float gw = Mathf.Max(0.55f, Mathf.Abs(gs.x));
            float gh = Mathf.Max(3.6f, Mathf.Abs(gs.y));
            float gd = Mathf.Max(2.2f, Mathf.Abs(gs.z));

            MakePart(holder, "Viga superior reja", PrimitiveType.Cube, new Vector3(0f, gh * 0.44f, 0f), new Vector3(gw + 0.18f, 0.42f, gd + 0.12f), Quaternion.identity, stoneMat);
            MakePart(holder, "Viga central reja", PrimitiveType.Cube, Vector3.zero, new Vector3(gw + 0.12f, 0.24f, gd + 0.06f), Quaternion.identity, ironMat);
            MakePart(holder, "Viga inferior reja", PrimitiveType.Cube, new Vector3(0f, -gh * 0.42f, 0f), new Vector3(gw + 0.12f, 0.24f, gd + 0.06f), Quaternion.identity, ironMat);
            for (int i = -2; i <= 2; i++)
            {
                float zOff = i * (gd * 0.2f);
                MakePart(holder, $"Barrote reja {i + 3}", PrimitiveType.Cylinder, new Vector3(0f, 0f, zOff), new Vector3(0.14f, gh * 0.48f, 0.14f), Quaternion.identity, ironMat);
            }
            MakePart(holder, "Sello cerradura reja", PrimitiveType.Cube, new Vector3(-gw * 0.55f, 0f, 0f), new Vector3(0.16f, 0.65f, 0.65f), Quaternion.Euler(45f, 0f, 0f), runeMat);
            EditorUtility.SetDirty(gate);
        }
    }

    static Renderer MakePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        var r = go.GetComponent<Renderer>();
        if (mat) r.sharedMaterial = mat;
        return r;
    }

    static void CreateFireLight(Transform parent, string name, Vector3 position, float range, float intensity, float amplitude)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1.0f, 0.52f, 0.16f, 1f);
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;

        var flicker = go.AddComponent<VillageFireLightFlicker>();
        flicker.targetLight = l;
        flicker.baseIntensity = intensity;
        flicker.flickerAmplitude = amplitude;
        flicker.flickerSpeed = 6.2f;
    }

    static Material CreateOrLoadMat(string path, Color color, float metallic, float smoothness, bool emissive)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader && mat.shader != shader)
        {
            mat.shader = shader;
        }
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 1.15f);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Vector3 MeasureLocalBounds(GameObject fbx)
    {
        var temp = UnityEngine.Object.Instantiate(fbx);
        try
        {
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            temp.transform.localScale = Vector3.one;
            var b = ComputeBounds(temp);
            return new Vector3(
                Mathf.Max(0.1f, b.size.x),
                Mathf.Max(0.1f, b.size.y),
                Mathf.Max(0.1f, b.size.z)
            );
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    static Bounds ComputeBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static float SampleVisibleMeadowOrGroundY(float x, float z)
    {
        float bestY = float.NegativeInfinity;
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r || !r.enabled) continue;
            string n = r.gameObject.name;
            if (!n.Contains("Pradera") && !n.Contains("Ground") && !n.Contains("Hierba")) continue;
            var b = r.bounds;
            if (x >= b.min.x - 0.5f && x <= b.max.x + 0.5f && z >= b.min.z - 0.5f && z <= b.max.z + 0.5f && b.max.y > bestY)
                bestY = b.max.y;
        }
        if (!float.IsNegativeInfinity(bestY)) return bestY;
        if (Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var hit, 25f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return VillageTerrainProfile.Height(Mathf.Clamp(x, 2f, 236f));
    }

    static int CleanUnnecessaryPlaceholderProps()
    {
        int removed = 0;
        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var t in all)
        {
            if (!t) continue;
            string n = t.name;
            // Remove raw Unity primitive market stalls & awnings (Image 1)
            if (n.Equals("Puesto de mercado", StringComparison.OrdinalIgnoreCase)
                || n.Equals("Toldo", StringComparison.OrdinalIgnoreCase)
                || n.Equals("Soporte toldo", StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Object.DestroyImmediate(t.gameObject);
                removed++;
                continue;
            }

            // Also hide any raw untextured grey Unity Cube sitting as a decorative placeholder block near the village floor
            var mf = t.GetComponent<MeshFilter>();
            var mr = t.GetComponent<MeshRenderer>();
            if (mf && mr && mf.sharedMesh && mf.sharedMesh.name == "Cube"
                && !t.GetComponent<VillageChest>() && !t.GetComponent<VillageZone>()
                && !t.GetComponentInParent<VillageHero>() && !t.GetComponentInParent<VillageEnemy>())
            {
                var mat = mr.sharedMaterial;
                bool isDefaultGrey = mat && (mat.name == "Lit" || mat.name.Contains("Default"))
                    && (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") == null);
                string ln = n.ToLowerInvariant();
                bool isGameplayFloor = ln.Contains("suelo") || ln.Contains("plataforma") || ln.Contains("muro") || ln.Contains("muralla") || ln.Contains("patio") || ln.Contains("galeria") || ln.Contains("galería") || ln.Contains("rampa") || ln.Contains("puerta") || ln.Contains("colision");
                if (isDefaultGrey && !isGameplayFloor && t.position.y >= -0.5f && t.position.y <= 3.5f && Mathf.Abs(t.position.z) <= 3.5f)
                {
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                    removed++;
                }
            }
        }
        return removed;
    }

    static (int ramps, int veg2) BuildRockRampsAndVegetation()
    {
        int rampsPlaced = 0;
        int veg2Placed = 0;

        var oldRamps = GameObject.Find(RockRampsRootName);
        if (oldRamps) UnityEngine.Object.DestroyImmediate(oldRamps);
        var oldVeg = GameObject.Find(ExtraVeg2RootName);
        if (oldVeg) UnityEngine.Object.DestroyImmediate(oldVeg);

        var rampFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RockRampFbxPath);
        var tallFbx = AssetDatabase.LoadAssetAtPath<GameObject>(Grass2TallFbxPath);
        var fernFbx = AssetDatabase.LoadAssetAtPath<GameObject>(Grass2FernFbxPath);

        Material rampMat = CreateOrUpdatePbrTexturedMat(RockRampMatPath, RockRampAlbedoPath, RockRampNormalPath, 0.0f, 0.22f);
        Material veg2Mat = CreateOrUpdatePbrTexturedMat(Veg2MatPath, Veg2AlbedoPath, Veg2NormalPath, 0.0f, 0.18f);

        // ---------------------------------------------------------------------
        // A. SCULPTED MOSSY ROCK RAMPS ("bridge.glb") FOR LEVEL 1 CLIMBS
        // ---------------------------------------------------------------------
        if (rampFbx)
        {
            var rampsRoot = new GameObject(RockRampsRootName).transform;
            Vector3 nativeSize = MeasureLocalBounds(rampFbx);
            bool highOnPositiveX = DetectRampHighOnPositiveX(rampFbx);

            // 1. Clad ALL Level 1 walkable climbing ramps (including named ramps, Fortaleza_entrada, Fortaleza_corredor & any tilted slope!) with bridge.glb!
            var cladded = new HashSet<GameObject>();
            var allRenders = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var mr in allRenders)
            {
                if (!mr) continue;
                var go = mr.gameObject;
                if (!go.activeInHierarchy) continue;
                if (cladded.Contains(go)) continue;
                if (go.transform.IsChildOf(rampsRoot)) continue;
                if (go.GetComponentInParent<VillageHero>() || go.GetComponentInParent<VillageEnemy>() || go.GetComponentInParent<VillageChest>())
                    continue;

                string ln = go.name.ToLowerInvariant();
                float zRot = Mathf.Repeat(go.transform.eulerAngles.z, 360f);
                bool tiltedSlope = (zRot >= 8f && zRot <= 55f) || (zRot >= 305f && zRot <= 352f);
                bool isFortressSlope = ln == "fortaleza_entrada" || ln == "fortaleza_corredor";
                bool namedRamp = ln.Contains("rampa") || ln.Contains("pendiente") || isFortressSlope;

                if (!namedRamp && !tiltedSlope) continue;
                // Exclude tilted roof decorative beams / trees far behind the playable plane
                if (!namedRamp && Mathf.Abs(go.transform.position.z) > 2.2f) continue;

                var wb = GetWorldBounds(go);
                if (wb.size.x < 1.2f || wb.size.y < 0.35f || wb.size.x > 20f) continue;

                cladded.Add(go);
                mr.enabled = false;
                EditorUtility.SetDirty(mr);

                if (ln == "fortaleza_corredor")
                {
                    // Exact bridge from Umbral del corredor (X=180.0, top Y=3.10) to Sala alta (X=184.0, top Y=4.60)
                    // Overlapping both stone platforms cleanly with ZERO gap and flush height!
                    PlaceRockRamp(rampsRoot, rampFbx, rampMat, nativeSize, highOnPositiveX,
                        "Roca subida · Fortaleza_corredor",
                        new Vector3(182.0f, 2.75f, -0.06f),
                        new Vector3(5.8f, 1.88f, 2.95f),
                        ascendPositiveX: true,
                        addWalkableCollider: false);
                    // Solid stone base underneath the ramp so there is no brown void below
                    var stoneUnderMat = AssetDatabase.LoadAssetAtPath<Material>(StoneWallMatPath) ?? rampMat;
                    var underBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    underBase.name = "Base piedra · Fortaleza_corredor";
                    UnityEngine.Object.DestroyImmediate(underBase.GetComponent<Collider>());
                    underBase.transform.SetParent(rampsRoot, false);
                    underBase.transform.position = new Vector3(182.0f, 1.45f, 0.0f);
                    underBase.transform.localScale = new Vector3(5.0f, 2.95f, 2.85f);
                    underBase.GetComponent<MeshRenderer>().sharedMaterial = stoneUnderMat;
                }
                else if (ln == "fortaleza_entrada")
                {
                    // Exact bridge from ground (X=165.5, Y=0) to Sala baja (X=170.0, top Y=1.605)
                    PlaceRockRamp(rampsRoot, rampFbx, rampMat, nativeSize, highOnPositiveX,
                        "Roca subida · Fortaleza_entrada",
                        new Vector3(168.0f, -0.05f, -0.06f),
                        new Vector3(5.6f, 1.68f, 2.95f),
                        ascendPositiveX: true,
                        addWalkableCollider: false);
                }
                else
                {
                    bool ascendPosX = !tiltedSlope || (zRot >= 8f && zRot <= 55f);
                    PlaceRockRamp(rampsRoot, rampFbx, rampMat, nativeSize, highOnPositiveX,
                        $"Roca subida · {go.name}",
                        new Vector3(wb.center.x, wb.min.y + 0.04f, wb.center.z - 0.08f),
                        new Vector3(wb.size.x * 1.05f, wb.size.y * 1.04f, Mathf.Max(wb.size.z, 2.75f)),
                        ascendPositiveX: ascendPosX,
                        addWalkableCollider: false);
                }
                rampsPlaced++;
            }

            // Push continuous brown subsoil wall slightly back so it NEVER z-fights with ramps or fortress stone bases!
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!t || !t.name.Contains("Muro tierra")) continue;
                Vector3 p = t.position;
                if (p.z < 0.35f)
                {
                    t.position = new Vector3(p.x, p.y - 0.08f, 0.42f);
                    EditorUtility.SetDirty(t);
                }
            }

            // 2. ONLY place the functional mossy bridge ramp flush against "Galería baja del Molino" (X=122.0, top Y=1.40).
            //    Removed decorative ramps at X=21.8 and X=45.2 because they overlapped chests!
            var walkableRamps = new (float x, float len, float height, float depth, bool ascendPosX, bool collider, string tag)[]
            {
                (119.65f, 4.8f, 1.32f, 2.55f, true, true, "Subida galeria molino"),
            };

            foreach (var r in walkableRamps)
            {
                float gy = SampleVisibleMeadowOrGroundY(r.x, 0f);
                PlaceRockRamp(rampsRoot, rampFbx, rampMat, nativeSize, highOnPositiveX,
                    $"Roca subida · {r.tag}",
                    new Vector3(r.x, gy - 0.04f, 0f),
                    new Vector3(r.len, r.height, r.depth),
                    r.ascendPosX,
                    addWalkableCollider: r.collider);
                rampsPlaced++;
            }
        }

        // ---------------------------------------------------------------------
        // B. LUSH VEGETATION ("Grasse2GLB.glb" -> Grass2_Tall & Grass2_Fern)
        //    Auto-detect flat dirt-pad axis so blades ALWAYS grow straight UP (+Y)!
        // ---------------------------------------------------------------------
        if (tallFbx || fernFbx)
        {
            var vegRoot = new GameObject(ExtraVeg2RootName).transform;
            var rng = new System.Random(20261128);
            Quaternion tallUpright = tallFbx ? DetectClumpUprightRotation(tallFbx, "Grass2_Tall") : Quaternion.identity;
            Quaternion fernUpright = fernFbx ? DetectClumpUprightRotation(fernFbx, "Grass2_Fern") : Quaternion.identity;

            // 1. Optimized roadside & meadow bands across the 240m village (flat dirt base down, blades UP, zero shadows!)
            for (float x = 3.5f; x <= 235.0f; x += 6.2f)
            {
                if (x >= 78.0f && x <= 92.0f) continue;

                float jx = x + (float)(rng.NextDouble() * 1.4 - 0.7);
                float jz = 2.15f + (float)(rng.NextDouble() * 1.45);
                bool useFern = rng.NextDouble() < 0.50;
                PlaceVeg2Clump(vegRoot, useFern ? (fernFbx ?? tallFbx) : (tallFbx ?? fernFbx), veg2Mat,
                    useFern ? fernUpright : tallUpright,
                    jx, jz, (float)(0.85 + rng.NextDouble() * 0.35), (float)(rng.NextDouble() * 360.0),
                    useFern ? "Helecho borde" : "Pasto alto borde");
                veg2Placed++;

                if (rng.NextDouble() < 0.55)
                {
                    float mx = x + (float)(rng.NextDouble() * 2.0 - 1.0);
                    float mz = 5.0f + (float)(rng.NextDouble() * 4.8);
                    bool fernDeep = rng.NextDouble() < 0.58;
                    PlaceVeg2Clump(vegRoot, fernDeep ? (fernFbx ?? tallFbx) : (tallFbx ?? fernFbx), veg2Mat,
                        fernDeep ? fernUpright : tallUpright,
                        mx, mz, (float)(0.95 + rng.NextDouble() * 0.42), (float)(rng.NextDouble() * 360.0),
                        fernDeep ? "Helecho pradera" : "Pasto alto pradera");
                    veg2Placed++;
                }
            }
        }

        return (rampsPlaced, veg2Placed);
    }

    /// <summary>
    /// Dresses untextured grey gameplay platforms ("Muralla del camino real", "Patio de combate",
    /// and any other untextured grey Cube platforms) with FloorRock.fbx while keeping their BoxColliders intact!
    /// </summary>
    static int CladUntexturedPlatformsWithFloorRock()
    {
        var oldRoot = GameObject.Find(FloorRockPlatformsRootName);
        if (oldRoot) UnityEngine.Object.DestroyImmediate(oldRoot);

        var floorRockFbx = AssetDatabase.LoadAssetAtPath<GameObject>(FloorRockFbxPath);
        if (!floorRockFbx) return 0;

        Material floorRockMat = CreateOrUpdatePbrTexturedMat(FloorRockMatPath, FloorRockAlbedoPath, "", 0.0f, 0.20f);
        var root = new GameObject(FloorRockPlatformsRootName).transform;
        // FloorRock.fbx exports with its flat underside (1349 coplanar verts) along -Z:
        // DetectClumpUprightRotation automatically points the flat underside straight DOWN (-Y)
        // and the mossy platform top straight UP (+Y), showing the sculpted rocky cliff wall to the 2D camera!
        Quaternion uprightRot = DetectClumpUprightRotation(floorRockFbx, "FloorRock");
        int placed = 0;

        var allRenders = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var mr in allRenders)
        {
            if (!mr || !mr.gameObject.activeInHierarchy) continue;
            var go = mr.gameObject;
            if (go.transform.IsChildOf(root)) continue;
            if (go.GetComponentInParent<VillageHero>() || go.GetComponentInParent<VillageEnemy>() || go.GetComponentInParent<VillageChest>())
                continue;

            string ln = go.name.ToLowerInvariant();
            bool explicitTarget = ln == "muralla del camino real" || ln == "patio de combate";

            var mf = go.GetComponent<MeshFilter>();
            var mat = mr.sharedMaterial;
            bool isUntexturedGreyCube = mf && mf.sharedMesh && mf.sharedMesh.name == "Cube"
                && mat && (mat.name == "Lit" || mat.name.Contains("Default"))
                && (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") == null)
                && (ln.Contains("plataforma") || ln.Contains("muralla") || ln.Contains("patio") || ln.Contains("terraza"));

            if (!explicitTarget && !isUntexturedGreyCube) continue;

            var wb = GetWorldBounds(go);
            if (wb.size.x < 1.5f || wb.size.y < 0.4f || Mathf.Abs(wb.center.z) > 2.5f) continue;

            // Keep solid BoxCollider intact for gameplay; hide only the bare grey box visual!
            mr.enabled = false;
            EditorUtility.SetDirty(mr);

            // Tile FloorRock cleanly across wide platforms (~5.2m per rock cliff module) so texture detail stays crisp
            int tilesX = Mathf.Max(1, Mathf.RoundToInt(wb.size.x / 5.2f));
            float spanW = wb.size.x / tilesX;
            for (int i = 0; i < tilesX; i++)
            {
                float cx = wb.min.x + spanW * (i + 0.5f);
                var holder = new GameObject(tilesX > 1 ? $"FloorRock · {go.name} ({i + 1})" : $"FloorRock · {go.name}");
                holder.transform.SetParent(root, false);
                holder.transform.position = Vector3.zero;
                holder.transform.rotation = Quaternion.identity;
                holder.transform.localScale = Vector3.one;

                var seg = (GameObject)PrefabUtility.InstantiatePrefab(floorRockFbx, holder.transform);
                seg.name = "Malla FloorRock";
                foreach (var col in seg.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(col);

                // Apply upright rotation FIRST (flat bottom DOWN, mossy top UP, cliff wall facing 2D camera!)
                float yaw = (i & 1) == 1 ? 180f : 0f;
                seg.transform.localPosition = Vector3.zero;
                seg.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * uprightRot;
                seg.transform.localScale = Vector3.one;

                // Measure oriented bounds, then scale holder cleanly to exact platform world bounds!
                var oriented = ComputeBounds(holder);
                holder.transform.localScale = new Vector3(
                    (spanW * 1.05f) / Mathf.Max(0.01f, oriented.size.x),
                    (wb.size.y * 1.02f) / Mathf.Max(0.01f, oriented.size.y),
                    (Mathf.Max(wb.size.z, 2.85f) * 1.04f) / Mathf.Max(0.01f, oriented.size.z)
                );

                var b = ComputeBounds(holder);
                Vector3 targetTopCenter = new Vector3(cx, wb.max.y + 0.02f, wb.center.z);
                holder.transform.position += targetTopCenter - new Vector3(b.center.x, b.max.y, b.center.z);

                if (floorRockMat)
                {
                    foreach (var r in seg.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterial = floorRockMat;
                }
                placed++;
            }
        }
        return placed;
    }

    static void DisableFoliageShadows(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!r) continue;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    static int OptimizeDenseTreesAndFoliage()
    {
        var trees = new List<Transform>();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t || HasTreeAncestor(t)) continue;
            if (!t.name.StartsWith("Árbol", StringComparison.OrdinalIgnoreCase) &&
                !t.name.StartsWith("Arbol", StringComparison.OrdinalIgnoreCase) &&
                !t.name.StartsWith("Tree", StringComparison.OrdinalIgnoreCase) &&
                !t.name.StartsWith("Pino", StringComparison.OrdinalIgnoreCase))
                continue;
            if (t.position.x < -5f || t.position.x > 250f) continue;
            trees.Add(t);
        }

        // Sort deterministically by X so thinning is always clean & reproducible
        trees.Sort((a, b) => a.position.x.CompareTo(b.position.x));
        var keptByBand = new List<Vector3>();
        int hidden = 0;

        foreach (var t in trees)
        {
            t.gameObject.SetActive(true);
            // Disable shadows on background tree canopies (big GPU win on integrated Intel graphics!)
            if (t.position.z > 3.0f)
            {
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Thin overcrowded trees especially in the dense mid-forest/river/mill zone (X = 50..155)
            float minSpacingX = (t.position.x >= 50f && t.position.x <= 155f) ? 7.2f : 5.4f;
            bool tooClose = false;
            for (int i = 0; i < keptByBand.Count; i++)
            {
                var p = keptByBand[i];
                if (Mathf.Abs(p.x - t.position.x) < minSpacingX && Mathf.Abs(p.z - t.position.z) < 5.0f)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
            {
                t.gameObject.SetActive(false);
                EditorUtility.SetDirty(t.gameObject);
                hidden++;
            }
            else
            {
                keptByBand.Add(t.position);
            }
        }
        return hidden;
    }

    static int OptimizeLevel1RenderShadows()
    {
        int optimized = 0;
        var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var r in renderers)
        {
            if (!r) continue;
            if (r.GetComponentInParent<VillageHero>() || r.GetComponentInParent<VillageEnemy>()) continue;
            Vector3 p = r.bounds.center;
            string n = r.gameObject.name;
            bool isBackground = p.z > 1.85f || n.StartsWith("Pasto") || n.StartsWith("Mata") || n.StartsWith("Helecho")
                || n.StartsWith("Pradera") || n.StartsWith("Muro roca") || n.StartsWith("Muro tierra");
            if (isBackground && r.shadowCastingMode != ShadowCastingMode.Off)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (p.z > 5.0f) r.receiveShadows = false;
                EditorUtility.SetDirty(r);
                optimized++;
            }
        }
        return optimized;
    }

    static int RepositionTrappedEnemies()
    {
        // Relocate Level 1 melee patrols that were stuck in narrow stepping-stone gaps, sloped terraplenes,
        // tiny 1.9m platforms, or cliff edges onto wide, flat, unobstructed walkable combat lanes!
        var rules = new (float matchX, float matchTol, float newX, float probeTopY, string note)[]
        {
            ( 29.60f, 1.2f,  35.50f,  2.2f, "calle aldea (libre de huecos entre plataformas 27-31)"),
            ( 45.00f, 1.0f,  39.60f,  2.2f, "calle abierta antes de rampa de roca"),
            ( 65.00f, 1.0f,  62.20f,  2.2f, "camino plano antes del arroyo (fuera de piedra diminuta)"),
            ( 96.00f, 1.2f, 103.50f,  2.2f, "plaza amplia tras el arroyo (no cae del puente alto)"),
            (152.00f, 1.2f, 125.00f,  2.2f, "patio amplio del molino (fuera de hueco bajo plataforma 153)"),
            (164.00f, 1.0f, 172.20f,  3.5f, "Sala baja amplia de la fortaleza (fuera de piedra diminuta 165)"),
            (181.00f, 1.0f, 187.80f,  6.5f, "Sala alta amplia de la fortaleza (fuera del borde)"),
            (221.00f, 1.2f, 229.50f,  4.2f, "Patio de combate plano (fuera de la pendiente Patio_rampa)"),
        };

        var enemies = UnityEngine.Object.FindObjectsByType<VillageEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Physics.SyncTransforms();
        int moved = 0;

        foreach (var e in enemies)
        {
            if (!e || e.ranged || e.whip || e.daggerThrower) continue;
            float ex = e.transform.position.x;

            foreach (var rule in rules)
            {
                if (Mathf.Abs(ex - rule.matchX) > rule.matchTol) continue;

                float floorY = FindSolidFlatFloorY(rule.newX, rule.probeTopY, e.transform);
                Vector3 newPos = new Vector3(rule.newX, floorY + 1.04f, 0f);
                e.transform.position = newPos;
                e.originX = rule.newX;
                EditorUtility.SetDirty(e);
                EditorUtility.SetDirty(e.transform);
                Debug.Log($"RELOCATED_ENEMY: '{e.name}' X={ex:F2} -> ({newPos.x:F2}, {newPos.y:F2}) [{rule.note}]");
                moved++;
                break;
            }
        }
        return moved;
    }

    static float FindSolidFlatFloorY(float x, float probeTopY, Transform ignoreRoot)
    {
        var hits = Physics.RaycastAll(new Vector3(x, probeTopY, 0f), Vector3.down, probeTopY + 3.0f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.NegativeInfinity;
        foreach (var h in hits)
        {
            if (!h.collider || h.collider.isTrigger) continue;
            if (ignoreRoot && h.collider.transform.IsChildOf(ignoreRoot)) continue;
            if (h.collider.GetComponentInParent<VillageHero>() || h.collider.GetComponentInParent<VillageEnemy>()) continue;
            if (h.normal.y < 0.70f) continue;
            if (h.point.y > bestY) bestY = h.point.y;
        }
        if (!float.IsNegativeInfinity(bestY)) return bestY;
        return VillageTerrainProfile.Height(Mathf.Clamp(x, 2f, 236f));
    }

    static bool DetectRampHighOnPositiveX(GameObject rampFbx)
    {
        var temp = (GameObject)PrefabUtility.InstantiatePrefab(rampFbx);
        try
        {
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            temp.transform.localScale = Vector3.one;
            float negMaxY = float.NegativeInfinity, posMaxY = float.NegativeInfinity;
            var b = ComputeBounds(temp);
            float midX = b.center.x;
            foreach (var mf in temp.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf || !mf.sharedMesh) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = m.MultiplyPoint3x4(v);
                    if (w.x < midX - b.extents.x * 0.35f && w.y > negMaxY) negMaxY = w.y;
                    if (w.x > midX + b.extents.x * 0.35f && w.y > posMaxY) posMaxY = w.y;
                }
            }
            return posMaxY >= negMaxY;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    static void PlaceRockRamp(
        Transform parent,
        GameObject rampFbx,
        Material mat,
        Vector3 nativeSize,
        bool highOnPositiveX,
        string label,
        Vector3 bottomCenter,
        Vector3 targetSize,
        bool ascendPositiveX,
        bool addWalkableCollider)
    {
        // Outer scale/position holder + inner 2D-axis alignment pivot so the long mossy slope
        // ALWAYS lies strictly along world X (visible broadside in 2D side-view, matching bridge.glb!)
        var holder = new GameObject(label);
        holder.transform.SetParent(parent, false);
        holder.transform.position = Vector3.zero;
        holder.transform.rotation = Quaternion.identity;

        var align = new GameObject("Alineacion 2D");
        align.transform.SetParent(holder.transform, false);
        align.transform.localPosition = Vector3.zero;
        align.transform.localRotation = Quaternion.identity;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(rampFbx, align.transform);
        go.name = "Malla Rampa";
        foreach (var col in go.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(col);

        // Step 1: Ensure the LONG sloped axis of the rock ramp runs along X (not Z into the screen!)
        var rawBounds = ComputeBounds(align);
        if (rawBounds.size.z > rawBounds.size.x)
            align.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        // Step 2: Detect which end (-X vs +X) is higher AFTER aligning long axis along X
        var alignedBounds = ComputeBounds(align);
        float negMaxY = float.NegativeInfinity, posMaxY = float.NegativeInfinity;
        float midX = alignedBounds.center.x;
        foreach (var mf in align.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf || !mf.sharedMesh) continue;
            var m = mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices)
            {
                var w = m.MultiplyPoint3x4(v);
                if (w.x < midX - alignedBounds.extents.x * 0.35f && w.y > negMaxY) negMaxY = w.y;
                if (w.x > midX + alignedBounds.extents.x * 0.35f && w.y > posMaxY) posMaxY = w.y;
            }
        }
        bool actualHighOnPosX = posMaxY >= negMaxY;
        if (ascendPositiveX != actualHighOnPosX)
            align.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * align.transform.localRotation;

        // Step 3: Scale cleanly to exact targetSize (X = ramp length, Y = climb height, Z = lane depth)
        alignedBounds = ComputeBounds(align);
        holder.transform.localScale = new Vector3(
            targetSize.x / Mathf.Max(0.01f, alignedBounds.size.x),
            targetSize.y / Mathf.Max(0.01f, alignedBounds.size.y),
            targetSize.z / Mathf.Max(0.01f, alignedBounds.size.z)
        );

        var b = ComputeBounds(holder);
        holder.transform.position += bottomCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        Debug.Log($"ROCK_RAMP_2D_OK: {label} raw={rawBounds.size} aligned={alignedBounds.size} final={b.size} ascendPosX={ascendPositiveX}");

        if (mat)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        if (addWalkableCollider)
        {
            // Clean tilted walkable ramp surface collider sitting flush from ground to platform top (ZERO bump/wall!)
            var slopeCol = new GameObject("Colision Rampa");
            slopeCol.transform.SetParent(parent, false);
            float hyp = Mathf.Sqrt(targetSize.x * targetSize.x + targetSize.y * targetSize.y);
            float angDeg = Mathf.Atan2(targetSize.y, targetSize.x) * Mathf.Rad2Deg * (ascendPositiveX ? 1f : -1f);
            slopeCol.transform.position = bottomCenter + new Vector3(0f, targetSize.y * 0.42f, 0f);
            slopeCol.transform.rotation = Quaternion.Euler(0f, 0f, angDeg);
            var box = slopeCol.AddComponent<BoxCollider>();
            box.size = new Vector3(hyp * 0.98f, 0.14f, targetSize.z);
        }
    }

    static Quaternion DetectClumpUprightRotation(GameObject fbx, string label)
    {
        var temp = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        try
        {
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            temp.transform.localScale = Vector3.one;

            var b = ComputeBounds(temp);
            int[] counts = new int[6]; // 0:-X, 1:+X, 2:-Y, 3:+Y, 4:-Z, 5:+Z
            Vector3[] dirs = { Vector3.left, Vector3.right, Vector3.down, Vector3.up, Vector3.back, Vector3.forward };

            foreach (var mf in temp.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf || !mf.sharedMesh) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    Vector3 w = m.MultiplyPoint3x4(v);
                    if (w.x < b.min.x + b.size.x * 0.08f) counts[0]++;
                    if (w.x > b.max.x - b.size.x * 0.08f) counts[1]++;
                    if (w.y < b.min.y + b.size.y * 0.08f) counts[2]++;
                    if (w.y > b.max.y - b.size.y * 0.08f) counts[3]++;
                    if (w.z < b.min.z + b.size.z * 0.08f) counts[4]++;
                    if (w.z > b.max.z - b.size.z * 0.08f) counts[5]++;
                }
            }

            // The flat dirt pad ALWAYS has the highest extreme-plane vertex density! Point that face straight DOWN!
            int bestIdx = 2;
            int bestCount = -1;
            for (int i = 0; i < 6; i++)
            {
                if (counts[i] > bestCount) { bestCount = counts[i]; bestIdx = i; }
            }

            Vector3 flatDir = dirs[bestIdx];
            Quaternion rot = Quaternion.FromToRotation(flatDir, Vector3.down);
            Debug.Log($"VEG2_UPRIGHT_OK: {label} flatDir={flatDir} (verts={bestCount}) rotEuler={rot.eulerAngles}");
            return rot;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    static void PlaceVeg2Clump(
        Transform parent,
        GameObject fbx,
        Material mat,
        Quaternion uprightRot,
        float x,
        float z,
        float scale,
        float yawDeg,
        string label)
    {
        if (!fbx) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx, parent);
        go.name = label;
        foreach (var col in go.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(col);

        float gy = SampleVisibleMeadowOrGroundY(x, z);
        go.transform.position = new Vector3(x, gy, z);
        go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f) * uprightRot;
        go.transform.localScale = Vector3.one * scale;

        var b = ComputeBounds(go);
        // Embed flat dirt base 0.06m cleanly into the meadow so ONLY upright grass/ferns emerge naturally!
        go.transform.position += new Vector3(0f, (gy - 0.06f) - b.min.y, 0f);

        if (mat)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }
        DisableFoliageShadows(go);
    }

    static Material CreateOrUpdatePbrTexturedMat(string matPath, string albedoPath, string normalPath, float metallic, float smoothness)
    {
        // Ensure normal texture is properly configured as NormalMap
        if (!string.IsNullOrEmpty(normalPath))
        {
            var normImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (normImporter && normImporter.textureType != TextureImporterType.NormalMap)
            {
                normImporter.textureType = TextureImporterType.NormalMap;
                normImporter.SaveAndReimport();
            }
        }

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (shader && mat.shader != shader)
        {
            mat.shader = shader;
        }

        var albedo = !string.IsNullOrEmpty(albedoPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath) : null;
        var normal = !string.IsNullOrEmpty(normalPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) : null;
        if (albedo)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
        }
        if (normal && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normal);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.85f);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureMageVfxMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/VFX")) AssetDatabase.CreateFolder("Assets/Resources", "VFX");

        EnsureShaderMat("Assets/Resources/VFX/MageArcane.mat", "BattleInKingdoms/Mage Arcane");
        var spark = EnsureShaderMat("Assets/Resources/VFX/ArcaneSpark.mat", "BattleInKingdoms/Mage Spark");
        if (spark && spark.HasProperty("_Ice")) { spark.SetFloat("_Ice", 0.35f); EditorUtility.SetDirty(spark); }
        EnsureShaderMat("Assets/Resources/VFX/MageProtectionShield.mat", "BattleInKingdoms/Mage Protection Shield");

        // Pre-built Resources/VFX materials for Level 1 arrows, daggers, trails, sparks & portal (ZERO magenta in standalone builds!)
        EnsureGlowMat("Assets/Resources/VFX/ArrowShaft.mat",   new Color(1.0f, 0.82f, 0.42f, 1f), 1.25f);
        EnsureGlowMat("Assets/Resources/VFX/ArrowTip.mat",     new Color(1.0f, 0.98f, 0.82f, 1f), 1.55f);
        EnsureGlowMat("Assets/Resources/VFX/ArrowFeather.mat", new Color(1.0f, 0.28f, 0.20f, 1f), 1.35f);
        EnsureGlowMat("Assets/Resources/VFX/ArrowTrail.mat",   Color.white, 1.35f);
        EnsureGlowMat("Assets/Resources/VFX/DaggerBlade.mat",  new Color(0.84f, 0.96f, 1.0f, 1f), 1.45f);
        EnsureGlowMat("Assets/Resources/VFX/DaggerGuard.mat",  new Color(1.0f, 0.80f, 0.24f, 1f), 1.30f);
        EnsureGlowMat("Assets/Resources/VFX/DaggerGrip.mat",   new Color(0.32f, 0.16f, 0.10f, 1f), 1.05f);
        EnsureGlowMat("Assets/Resources/VFX/DaggerTrail.mat",  Color.white, 1.35f);
        EnsureGlowMat("Assets/Resources/VFX/ShieldSpark.mat",  new Color(1.0f, 0.92f, 0.52f, 1f), 1.60f);
        EnsureGlowMat("Assets/Resources/VFX/PortalBeacon.mat", new Color(0.22f, 1.0f, 0.68f, 1f), 1.35f);

        // Pre-built Level 1 Fantasy HUD elemental orb shader materials (Fire, Ice, Protection!)
        EnsureHudOrbMat("Assets/Resources/VFX/HudOrb_Fire.mat", 0f);
        EnsureHudOrbMat("Assets/Resources/VFX/HudOrb_Ice.mat", 1f);
        EnsureHudOrbMat("Assets/Resources/VFX/HudOrb_Protection.mat", 2f);

        // Also lock both custom shaders in GraphicsSettings.m_AlwaysIncludedShaders natively via Unity SerializedObject
        EnsureAlwaysIncludedShader("BattleInKingdoms/Projectile Glow");
        EnsureAlwaysIncludedShader("BattleInKingdoms/HUD Enchant Orb");
    }

    static void EnsureGlowMat(string matPath, Color color, float glow)
    {
        var mat = EnsureShaderMat(matPath, "BattleInKingdoms/Projectile Glow");
        if (!mat) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Glow")) mat.SetFloat("_Glow", glow);
        EditorUtility.SetDirty(mat);
    }

    static void EnsureHudOrbMat(string matPath, float elementIndex)
    {
        var mat = EnsureShaderMat(matPath, "BattleInKingdoms/HUD Enchant Orb");
        if (!mat) return;
        if (mat.HasProperty("_Element")) mat.SetFloat("_Element", elementIndex);
        if (mat.HasProperty("_Charge")) mat.SetFloat("_Charge", 1f);
        EditorUtility.SetDirty(mat);
    }

    static void EnsureAlwaysIncludedShader(string shaderName)
    {
        var sh = Shader.Find(shaderName);
        if (!sh) return;
        var gsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gsAssets == null || gsAssets.Length == 0) return;
        var so = new SerializedObject(gsAssets[0]);
        var prop = so.FindProperty("m_AlwaysIncludedShaders");
        if (prop == null) return;
        for (int i = 0; i < prop.arraySize; i++)
            if (prop.GetArrayElementAtIndex(i).objectReferenceValue == sh) return;
        prop.InsertArrayElementAtIndex(prop.arraySize);
        prop.GetArrayElementAtIndex(prop.arraySize - 1).objectReferenceValue = sh;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Material EnsureShaderMat(string matPath, string shaderName)
    {
        var sh = Shader.Find(shaderName);
        if (!sh) return null;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (mat.shader != sh)
        {
            mat.shader = sh;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static bool HasTreeAncestor(Transform t)
    {
        for (var p = t.parent; p != null; p = p.parent)
        {
            if (p.name.StartsWith("Árbol", StringComparison.OrdinalIgnoreCase)
                || p.name.StartsWith("Arbol", StringComparison.OrdinalIgnoreCase)
                || p.name.StartsWith("Tree", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
