#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Evade;
using Manager;
using MapEditor;
using TMPro;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>
/// Procedural Unity Editor scene builder for the 4x expanded pure-indoor Evade map:
/// Abandoned Mega-Mall (216m x 176m, Assets/Scenes/EvadeMall.unity).
/// Builds the sealed multi-zone indoor architecture (Central Atrium, Food Court,
/// Department Store, Starlight Cinema, Arcade &amp; Kids Play Zone, Indoor Parking Garage,
/// Back-of-House Loading Dock &amp; Service Tunnels, and Main Concourses with 3-exit stores),
/// distinct zone materials/lights, wall signage, anti-cheese clips, overhead grapple pods,
/// 32 player spawns, 28 chaser spawns, batched visual meshes, and NavMesh bake.
/// </summary>
public static partial class EvadeMallSceneBuilder
{
    public static double LastNavMeshBakeSeconds { get; private set; }
    public static string LastNavMeshBakeMethod { get; private set; } = "None";
    public static string LastNavMeshBakeSummary { get; private set; } = string.Empty;
    public static bool LastNavMeshFallbackTriggered { get; private set; }
    public static List<string> LastSnappedSpawns { get; private set; } = new List<string>();

    private const float NavMeshCellSize = 0.25f;
    private const int NavMeshTileSize = 256;
    private const float NavMeshMinRegionArea = 2.0f;
    private const float MaxWalkableSlabSpan = 64f;
    private const string NavMeshAssetPath = "Assets/Scenes/EvadeMall/NavMesh.asset";
    private const string MallVolumeProfilePath = "Assets/Materials/EvadeMall/EvadeMallPostProcessProfile.asset";
    private static UnityEngine.AI.NavMeshDataInstance _fallbackNavMeshInstance;

    public const float NavMeshFloor0MaxY = 6.2f;
    public const float NavMeshFloor1MaxY = 13.2f;

    private const int LayerDefault = 0;
    private const int LayerGround = 3;
    private const int LayerGrapple = 10;

    private const int NavAreaWalkable = 0;
    private const int NavAreaNotWalkable = 1;

    private const string CanvasPrefabPath = "Assets/Prefab/Canvas.prefab";
    private const string BoxPrefabPath = "Assets/Prefab/UI/Box.prefab";
    private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";
    private const string SignFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/Roboto/Roboto-Bold SDF.asset";

    private sealed class MallPalette
    {
        public Material TileFloorGround;
        public Material TileFloorUpper;
        public Material FoodCourtFloor;
        public Material DeptStoreFloor;
        public Material CinemaCarpet;
        public Material ArcadeCarpet;
        public Material GarageConcrete;
        public Material GarageAsphalt;
        public Material ServiceFloor;

        public Material WallPlaster;
        public Material DeptWall;
        public Material CinemaWall;
        public Material ArcadeWall;
        public Material ServiceWall;
        public Material DarkTrim;
        public Material PillarConcrete;
        public Material CeilingAcoustic;
        public Material SkylightGlass;
        public Material EscalatorTread;
        public Material EscalatorTrim;
        public Material BrushedSteel;
        public Material RailingGlass;
        public Material PlanterBase;
        public Material PlanterFoliage;
        public Material StoreGrateMetal;

        public Material FoodCourtTable;
        public Material DeptAccentBurgundy;
        public Material CinemaSeatRed;
        public Material CinemaScreenGlow;
        public Material PlayDeckCyan;
        public Material PlayDeckYellow;
        public Material PlayDeckMagenta;
        public Material PlayDeckLime;
        public Material GarageYellowStripe;
        public Material LoadingDockDoor;
        public Material PalletWood;

        public Material GrappleBeam;
        public Material GrapplePodEmissive;
        public Material LightFixtureEmissive;
        public Material EmergencyAmberEmissive;
        public Material SignBackingDark;

        // Reference-driven architectural accent materials (batched into minimal draw calls)
        public Material FountainStone;
        public Material ConcoursePinkSteel;
        public Material VendorRedTrim;
        public Material FoodCourtMuralWarm;
        public Material PuddleDarkGloss;
        public Material CarBodyMuted;
        public Material WarehouseRackOrange;
        public Material WarehouseRackBlue;
        public Material ExitSignRedEmissive;
        public Material WhiteLinePaint;
        public Material PlaySlideBlue;
        public Material PipeIndustrial;
    }

    [MenuItem("Tools/Evade/Build Abandoned Mega-Mall Scene")]
    public static void BuildAndBakeScene()
    {
        EnsureFolderExists("Assets/Scenes");
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(EvadeMallLayout.MaterialsFolderPath);

        MallPalette palette = CreateOrLoadPalette();
        TMP_FontAsset signFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SignFontPath);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ConfigureIndoorAtmosphere();

        List<GameObject> dynamicLights = new List<GameObject>();

        // 1. Standard Banana Shooter map root with MapBound, LightManager, and EvadeChaserSpawnPoints
        GameObject mapRoot = new GameObject("Map");
        GameObject layoutVersionMarker = new GameObject($"EvadeMall_LayoutVersion_{EvadeMallLayout.LayoutVersion}");
        layoutVersionMarker.transform.SetParent(mapRoot.transform, false);

        MapBound mapBound = mapRoot.AddComponent<MapBound>();
        mapBound.center = new Vector3(0f, 13.5f, 0f);
        mapBound.size = new Vector3(EvadeMallLayout.TotalWidthX + 16f, 35f, EvadeMallLayout.TotalDepthZ + 16f);
        mapBound.spawnPos = new List<Transform>();
        mapBound.hills = new List<Transform>();

        LightManager lightManager = mapRoot.AddComponent<LightManager>();
        lightManager.maxDistance = 140f;
        lightManager.lights = dynamicLights;

        EvadeChaserSpawnPoints chaserSpawnPoints = mapRoot.AddComponent<EvadeChaserSpawnPoints>();
        chaserSpawnPoints.chaserSpawns = new List<Transform>();

        GameObject geometryRoot = new GameObject("Geometry");
        geometryRoot.transform.SetParent(mapRoot.transform, false);

        GameObject propsRoot = new GameObject("Props");
        propsRoot.transform.SetParent(mapRoot.transform, false);

        GameObject grappleRoot = new GameObject("GrappleAnchors");
        grappleRoot.transform.SetParent(mapRoot.transform, false);

        GameObject signageRoot = new GameObject("Signage");
        signageRoot.transform.SetParent(mapRoot.transform, false);

        GameObject lightsRoot = new GameObject("Lights");
        lightsRoot.transform.SetParent(mapRoot.transform, false);

        GameObject spawnsRoot = new GameObject("Spawns");
        spawnsRoot.transform.SetParent(mapRoot.transform, false);

        // 2. Airtight sealed shell (216m x 176m floor, upper floor slabs, perimeter walls, per-zone ceilings + risers)
        BuildSealedShell(geometryRoot.transform, palette);

        // 3. Central Atrium hub (railings, columns, planters)
        BuildCentralAtrium(geometryRoot.transform, propsRoot.transform, palette);

        // 4. All navigable ramps (Atrium escalators, Dept Store escalators, Cinema slopes, Arcade play ramps, Garage spiral, BOH ramps)
        BuildAllNavigableRamps(geometryRoot.transform, palette);

        // 5. Themed Zones (each distinct look, materials, lighting tint, loop exits, anti-cheese clips)
        BuildFoodCourtZone(geometryRoot.transform, propsRoot.transform, palette);
        BuildDepartmentStoreZone(geometryRoot.transform, propsRoot.transform, palette);
        BuildCinemaZone(geometryRoot.transform, propsRoot.transform, palette);
        BuildArcadePlayZone(geometryRoot.transform, propsRoot.transform, palette);
        BuildParkingGarageZone(geometryRoot.transform, propsRoot.transform, palette);
        BuildBackOfHouseZone(geometryRoot.transform, propsRoot.transform, palette);

        // 6. Main concourses (terrazzo borders, painted columns, freestanding kiosks) & 12 interconnected 3-exit storefronts
        BuildConcourseDetails(geometryRoot.transform, propsRoot.transform, palette);
        BuildStorefronts(geometryRoot.transform, propsRoot.transform, palette);

        // 6b. 400m x 300m 3-floor expansion structure wrapping the 216x176 core + Batch 1 & Batch 2 themed wings
        BuildExpansionStructure(geometryRoot.transform, palette);
        BuildWingsBatch1Zones(geometryRoot.transform, propsRoot.transform, palette);
        BuildWingsBatch2Zones(geometryRoot.transform, propsRoot.transform, palette);

        // 6c. Procedural surface textures + Atrium, Core Concourse, and Ring Concourse content pass
        ApplyProceduralSurfaceTextures(palette);
        BuildConcourseAndAtriumContentPass(geometryRoot.transform, propsRoot.transform, signageRoot.transform, palette, signFont);

        // 7. Overhead steel trusses & Layer-10 grapple pods across tall vaulted spaces (core + expansion courts)
        BuildOverheadGrappleRig(grappleRoot.transform, palette);
        BuildExpansionGrapplePods(grappleRoot.transform, palette);

        // 8. Wall & archway signage naming every themed zone
        BuildZoneSignage(signageRoot.transform, palette, signFont);
        BuildWingsBatch1Signage(signageRoot.transform, palette, signFont);
        BuildWingsBatch2Signage(signageRoot.transform, palette, signFont);

        // 9. Modest low-end-PC-friendly zone-tinted lighting
        BuildZoneLighting(lightsRoot.transform, palette, dynamicLights);
        BuildExpansionLighting(lightsRoot.transform, palette, dynamicLights);

        // 10. Combine purely visual (non-collider) decorative meshes by material to cut draw calls
        CombineVisualMeshesByMaterial(geometryRoot.transform);
        CombineVisualMeshesByMaterial(propsRoot.transform);
        CombineVisualMeshesByMaterial(lightsRoot.transform);

        // 10b. Project world-meter UVs onto textured architectural surfaces & merged visual batches
        ApplyWorldSpaceBoxUVs(geometryRoot.transform);
        ApplyWorldSpaceBoxUVs(propsRoot.transform);

        // 11. 32 Player spawns, 28 Chaser spawns, and 4 KOTH hill anchors
        BuildSpawnPoints(spawnsRoot.transform, mapBound, chaserSpawnPoints);

        // 12. Required Banana Shooter UI prefabs, EventSystem, and Post-Process Volume
        BuildStandardSceneSystems();

        // 13. Save scene, configure & bake NavMesh for 0.7m nextbot agents (with coverage audit + BuildNavMeshData fallback), then re-save
        EditorSceneManager.SaveScene(scene, EvadeMallLayout.SceneAssetPath);
        Physics.SyncTransforms();
        ConfigureSceneNavMeshSettings();
        Stopwatch navWatch = Stopwatch.StartNew();
        BakeAndVerifyNavMesh(mapRoot.transform, mapBound, chaserSpawnPoints);
        navWatch.Stop();
        LastNavMeshBakeSeconds = navWatch.Elapsed.TotalSeconds;
        EditorSceneManager.SaveScene(scene, EvadeMallLayout.SceneAssetPath);

        // 14. Register EvadeMall in EditorBuildSettings if not already present
        EnsureSceneRegisteredInBuildSettings(EvadeMallLayout.SceneAssetPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[EvadeMallSceneBuilder] Built and baked Abandoned Mega-Mall ({EvadeMallLayout.TotalWidthX:0}m x {EvadeMallLayout.TotalDepthZ:0}m, v{EvadeMallLayout.LayoutVersion}, NavMesh {LastNavMeshBakeSeconds:F2}s) at {EvadeMallLayout.SceneAssetPath}");
    }

    public static void EnsureSceneBuiltAndRegistered(bool forceRebuild = false)
    {
        string fullScenePath = Path.GetFullPath(EvadeMallLayout.SceneAssetPath);
        string fullNavMeshPath = Path.GetFullPath("Assets/Scenes/EvadeMall/NavMesh.asset");
        bool isStaleVersion = File.Exists(fullScenePath)
            && !EvadeMallLayout.IsSceneVersionCurrent(File.ReadAllText(fullScenePath), EvadeMallLayout.LayoutVersion);
        if (forceRebuild || isStaleVersion || !File.Exists(fullScenePath) || !File.Exists(fullNavMeshPath))
        {
            BuildAndBakeScene();
        }
        else
        {
            EnsureSceneRegisteredInBuildSettings(EvadeMallLayout.SceneAssetPath);
        }
    }

    private static void ConfigureIndoorAtmosphere()
    {
        // Project runs in Linear color space with unbaked URP lighting.
        // Bold flat ambient (~0.68 linear) gives clean, even readability across all floors, walls,
        // and ceilings (targeting ~28-42% mean luminance) while soft zone point lights add color mood.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        Color flatAmbient = new Color(0.84f, 0.85f, 0.88f);
        RenderSettings.ambientLight = flatAmbient;
        RenderSettings.ambientSkyColor = flatAmbient;
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.38f, 0.40f, 0.45f);
        RenderSettings.fogDensity = 0.0018f;
    }

    private static void BuildSealedShell(Transform parent, MallPalette palette)
    {
        GameObject shell = new GameObject("SealedShell");
        shell.transform.SetParent(parent, false);

        float w = EvadeMallLayout.TotalWidthX;
        float d = EvadeMallLayout.TotalDepthZ;
        float hw = EvadeMallLayout.HalfWidthX;
        float hd = EvadeMallLayout.HalfDepthZ;

        // 1. Subdivided Ground Floor walkable slab grid (top flush at y = 0.0).
        // Splitting the 400m x 300m floor into 40m x 37.5m tiles avoids giant stretched triangles
        // during NavMesh voxelization and prevents URP Forward's 8-lights-per-object cap from
        // dropping local zone point lights across the mall.
        const int groundTilesX = 10;
        const int groundTilesZ = 8;
        float tileW = w / groundTilesX;
        float tileD = d / groundTilesZ;
        for (int ix = 0; ix < groundTilesX; ix++)
        {
            float cx = -hw + (ix + 0.5f) * tileW;
            for (int iz = 0; iz < groundTilesZ; iz++)
            {
                float cz = -hd + (iz + 0.5f) * tileD;
                CreateBox(
                    $"GroundFloor_Main_{ix:00}_{iz:00}",
                    shell.transform,
                    new Vector3(cx, -0.5f, cz),
                    new Vector3(tileW, 1.0f, tileD),
                    palette.TileFloorGround,
                    LayerGround,
                    NavAreaWalkable);
            }
        }

        // Distinct zone floor inlays on Ground Floor (visual only, flush at y = 0.01, zero snag)
        CreateVisualBox("FloorTint_Atrium", shell.transform, new Vector3(0f, 0.01f, 0f), new Vector3(44f, 0.02f, 36f), palette.TileFloorUpper);
        CreateVisualBox("FloorTint_FoodCourt", shell.transform, new Vector3(0f, 0.01f, -53f), new Vector3(68f, 0.02f, 50f), palette.FoodCourtFloor);
        CreateVisualBox("FloorTint_DeptStore", shell.transform, new Vector3(-65f, 0.01f, 46f), new Vector3(62f, 0.02f, 64f), palette.DeptStoreFloor);
        CreateVisualBox("FloorTint_Cinema", shell.transform, new Vector3(65f, 0.01f, 46f), new Vector3(62f, 0.02f, 64f), palette.CinemaCarpet);
        CreateVisualBox("FloorTint_Arcade", shell.transform, new Vector3(-65f, 0.01f, -46f), new Vector3(62f, 0.02f, 64f), palette.ArcadeCarpet);
        CreateVisualBox("FloorTint_Garage", shell.transform, new Vector3(65f, 0.01f, -46f), new Vector3(62f, 0.02f, 64f), palette.GarageAsphalt);
        float cw = EvadeMallLayout.CoreTotalWidthX;
        float chw = EvadeMallLayout.CoreHalfWidthX;
        float chd = EvadeMallLayout.CoreHalfDepthZ;

        CreateVisualBox("FloorTint_BOH_N", shell.transform, new Vector3(0f, 0.01f, 83f), new Vector3(cw, 0.02f, 10f), palette.ServiceFloor);
        CreateVisualBox("FloorTint_BOH_S", shell.transform, new Vector3(0f, 0.01f, -83f), new Vector3(cw, 0.02f, 10f), palette.ServiceFloor);
        CreateVisualBox("FloorTint_BOH_W", shell.transform, new Vector3(-102f, 0.01f, 0f), new Vector3(12f, 0.02f, 156f), palette.ServiceFloor);
        CreateVisualBox("FloorTint_BOH_E", shell.transform, new Vector3(102f, 0.01f, 0f), new Vector3(12f, 0.02f, 156f), palette.ServiceFloor);

        // 2. Upper Floor (y = 7.0) slabs cleanly partitioned around every open atrium, escalator well, theater, play void, and garage helix
        const float slabT = 0.6f;
        float upperY = EvadeMallLayout.UpperFloorY - slabT * 0.5f;

        // Back-of-House Perimeter Upper Slabs (with clean cutouts for the 2 BOH service ramps)
        CreateUpperSlab("UF_BOH_North", shell.transform, -chw, chw, 78f, chd, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_South", shell.transform, -chw, chw, -chd, -78f, upperY, slabT, palette.ServiceFloor);
        // West BOH cutout around ramp x:[-104.8..-99.2], z:[-38..-20]
        CreateUpperSlab("UF_BOH_West_N", shell.transform, -chw, -96f, -20f, 78f, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_West_S", shell.transform, -chw, -96f, -78f, -38f, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_West_LipW", shell.transform, -chw, -104.8f, -38f, -20f, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_West_LipE", shell.transform, -99.2f, -96f, -38f, -20f, upperY, slabT, palette.ServiceFloor);
        // East BOH cutout around ramp x:[99.2..104.8], z:[20..38]
        CreateUpperSlab("UF_BOH_East_N", shell.transform, 96f, chw, 38f, 78f, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_East_S", shell.transform, 96f, chw, -78f, 20f, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_East_LipW", shell.transform, 96f, 99.2f, 20f, 38f, upperY, slabT, palette.ServiceFloor);
        CreateUpperSlab("UF_BOH_East_LipE", shell.transform, 104.8f, chw, 20f, 38f, upperY, slabT, palette.ServiceFloor);

        // Central Atrium Mezzanine around 48x40 void (x:[-24..24], z:[-20..20])
        CreateUpperSlab("UF_Atrium_N", shell.transform, -34f, 34f, 20f, 28f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_Atrium_S", shell.transform, -34f, 34f, -28f, -20f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_Atrium_W", shell.transform, -34f, -24f, -20f, 20f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_Atrium_E", shell.transform, 24f, 34f, -20f, 20f, upperY, slabT, palette.TileFloorUpper);

        // North Retail Wing Upper (flanking balconies + 3 wide bridges over central skylight)
        CreateUpperSlab("UF_NorthWing_W", shell.transform, -34f, -8f, 28f, 78f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_NorthWing_E", shell.transform, 8f, 34f, 28f, 78f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_NorthWing_BridgeS", shell.transform, -8f, 8f, 28f, 34f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_NorthWing_BridgeMid", shell.transform, -8f, 8f, 48f, 56f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_NorthWing_BridgeN", shell.transform, -8f, 8f, 72f, 78f, upperY, slabT, palette.TileFloorUpper);

        // Food Court Upper Perimeter Balcony around open double-height dining hall ([-24..24] x [-70..-28])
        CreateUpperSlab("UF_FoodCourt_W", shell.transform, -34f, -24f, -78f, -28f, upperY, slabT, palette.FoodCourtFloor);
        CreateUpperSlab("UF_FoodCourt_E", shell.transform, 24f, 34f, -78f, -28f, upperY, slabT, palette.FoodCourtFloor);
        CreateUpperSlab("UF_FoodCourt_S", shell.transform, -24f, 24f, -78f, -70f, upperY, slabT, palette.FoodCourtFloor);

        // West & East Grand Concourses Upper Walkways + 3 Skybridges each
        CreateUpperSlab("UF_WestConc_N", shell.transform, -96f, -34f, 7f, 14f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_WestConc_S", shell.transform, -96f, -34f, -14f, -7f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_WestConc_BridgeW", shell.transform, -96f, -88f, -7f, 7f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_WestConc_BridgeM", shell.transform, -62f, -54f, -7f, 7f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_WestConc_BridgeE", shell.transform, -40f, -34f, -7f, 7f, upperY, slabT, palette.TileFloorUpper);

        CreateUpperSlab("UF_EastConc_N", shell.transform, 34f, 96f, 7f, 14f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_EastConc_S", shell.transform, 34f, 96f, -14f, -7f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_EastConc_BridgeW", shell.transform, 34f, 40f, -7f, 7f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_EastConc_BridgeM", shell.transform, 54f, 62f, -7f, 7f, upperY, slabT, palette.TileFloorUpper);
        CreateUpperSlab("UF_EastConc_BridgeE", shell.transform, 88f, 96f, -7f, 7f, upperY, slabT, palette.TileFloorUpper);

        // NW Department Store Upper Floor (carved around central escalator well [-74..-56] x [39..53])
        CreateUpperSlab("UF_DeptStore_N", shell.transform, -96f, -34f, 53f, 78f, upperY, slabT, palette.DeptStoreFloor);
        CreateUpperSlab("UF_DeptStore_S", shell.transform, -96f, -34f, 14f, 39f, upperY, slabT, palette.DeptStoreFloor);
        CreateUpperSlab("UF_DeptStore_W", shell.transform, -96f, -74f, 39f, 53f, upperY, slabT, palette.DeptStoreFloor);
        CreateUpperSlab("UF_DeptStore_E", shell.transform, -56f, -34f, 39f, 53f, upperY, slabT, palette.DeptStoreFloor);

        // NE Cinema Upper Lobby (carved around Lobby Escalator [37.8..44.2] x [36..54]; East half is 3 sloped theaters)
        CreateUpperSlab("UF_CinemaLobby_S", shell.transform, 34f, 52f, 14f, 36f, upperY, slabT, palette.CinemaCarpet);
        CreateUpperSlab("UF_CinemaLobby_N", shell.transform, 34f, 52f, 54f, 78f, upperY, slabT, palette.CinemaCarpet);
        CreateUpperSlab("UF_CinemaLobby_W", shell.transform, 34f, 37.8f, 36f, 54f, upperY, slabT, palette.CinemaCarpet);
        CreateUpperSlab("UF_CinemaLobby_E", shell.transform, 44.2f, 52f, 36f, 54f, upperY, slabT, palette.CinemaCarpet);

        // SW Arcade Upper Perimeter Catwalk (around open play hall [-88..-42] x [-70..-22])
        CreateUpperSlab("UF_Arcade_N", shell.transform, -96f, -34f, -22f, -14f, upperY, slabT, palette.ArcadeCarpet);
        CreateUpperSlab("UF_Arcade_S", shell.transform, -96f, -34f, -78f, -70f, upperY, slabT, palette.ArcadeCarpet);
        CreateUpperSlab("UF_Arcade_W", shell.transform, -96f, -88f, -70f, -22f, upperY, slabT, palette.ArcadeCarpet);
        CreateUpperSlab("UF_Arcade_E", shell.transform, -42f, -34f, -70f, -22f, upperY, slabT, palette.ArcadeCarpet);

        // SE Parking Garage Upper Deck 2A (West half x:[34..59]; Deck 1B & 2B built in BuildParkingGarageZone)
        CreateUpperSlab("UF_Garage_Deck2A", shell.transform, 34f, 59f, -78f, -14f, upperY, slabT, palette.GarageConcrete);

        // 3. Airtight Exterior Perimeter Walls for full 400x300 footprint (full height 0 -> 24.5m above 23.5m vaults)
        const float outerWallT = 1.6f;
        const float outerWallH = 25.0f;
        float outerWallCenterY = outerWallH * 0.5f - 0.5f;
        CreateBox("OuterWall_North", shell.transform, new Vector3(0f, outerWallCenterY, hd + outerWallT * 0.5f), new Vector3(w + outerWallT * 2f, outerWallH, outerWallT), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);
        CreateBox("OuterWall_South", shell.transform, new Vector3(0f, outerWallCenterY, -(hd + outerWallT * 0.5f)), new Vector3(w + outerWallT * 2f, outerWallH, outerWallT), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);
        CreateBox("OuterWall_West", shell.transform, new Vector3(-(hw + outerWallT * 0.5f), outerWallCenterY, 0f), new Vector3(outerWallT, outerWallH, d), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);
        CreateBox("OuterWall_East", shell.transform, new Vector3(hw + outerWallT * 0.5f, outerWallCenterY, 0f), new Vector3(outerWallT, outerWallH, d), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);

        // 3b. Perforated core boundary walls (216x176 -> ring concourse passages on L1/L2, sealed clerestory on L3)
        BuildCoreOuterWallsWithPassages(shell.transform, palette);

        // 4. Airtight Per-Zone Sealed Ceilings + Vertical Clerestory Riser Walls matching GetInteriorCeilingY(x, z)
        BuildPerZoneCeilingsAndRisers(shell.transform, palette);
    }

    private static void BuildPerZoneCeilingsAndRisers(Transform shell, MallPalette palette)
    {
        const float ceilT = 0.8f;

        // Standard 14.0m ceilings: BOH perimeter strips + Dept Store + Cinema + Atrium/FoodCourt/Concourse perimeter strips
        BuildCeilingSlab("Ceil_BOH_N", shell, -109f, 109f, 78f, 89f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_BOH_S", shell, -109f, 109f, -89f, -78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_BOH_W", shell, -109f, -96f, -78f, 78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_BOH_E", shell, 96f, 109f, -78f, 78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);

        BuildCeilingSlab("Ceil_DeptStore", shell, -96f, -34f, 14f, 78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_Cinema", shell, 34f, 96f, 14f, 78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CinemaWall);

        // Storefront strips flanking North Concourse skylight
        BuildCeilingSlab("Ceil_NorthStores_W", shell, -34f, -14f, 28f, 78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_NorthStores_E", shell, 14f, 34f, 28f, 78f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);

        // Perimeter strips flanking West & East Concourse skylights (z: [10..14] and [-14..-10])
        BuildCeilingSlab("Ceil_WestConcEdge_N", shell, -96f, -34f, 10f, 14f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_WestConcEdge_S", shell, -96f, -34f, -14f, -10f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_EastConcEdge_N", shell, 34f, 96f, 10f, 14f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_EastConcEdge_S", shell, 34f, 96f, -14f, -10f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);

        // Atrium perimeter balcony ceiling (around [-24..24] x [-20..20]) & Food Court balcony ceiling
        BuildCeilingSlab("Ceil_AtriumEdge_N", shell, -34f, 34f, 20f, 28f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_AtriumEdge_S", shell, -34f, 34f, -28f, -20f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_AtriumEdge_W", shell, -34f, -24f, -20f, 20f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_AtriumEdge_E", shell, 24f, 34f, -20f, 20f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);

        BuildCeilingSlab("Ceil_FoodCourtEdge_W", shell, -34f, -24f, -78f, -28f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_FoodCourtEdge_E", shell, 24f, 34f, -78f, -28f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);
        BuildCeilingSlab("Ceil_FoodCourtEdge_S", shell, -24f, 24f, -78f, -70f, EvadeMallLayout.StandardCeilingY, ceilT, palette.CeilingAcoustic);

        // Elevated Sealed Vaults + Clerestory Risers down to 14.0m (zero skybox gaps!)
        BuildVaultedRoofWithRisers("Vault_Atrium", shell, EvadeMallLayout.AtriumOpening, EvadeMallLayout.StandardCeilingY, EvadeMallLayout.AtriumCeilingY, palette.SkylightGlass, palette.WallPlaster, palette.DarkTrim, addMullions: true);
        BuildVaultedRoofWithRisers("Vault_FoodCourt", shell, EvadeMallLayout.FoodCourtVaultBounds, EvadeMallLayout.StandardCeilingY, EvadeMallLayout.FoodCourtVaultCeilingY, palette.SkylightGlass, palette.WallPlaster, palette.DarkTrim, addMullions: true);
        BuildVaultedRoofWithRisers("Vault_NorthConcourse", shell, EvadeMallLayout.NorthConcourseVaultBounds, EvadeMallLayout.StandardCeilingY, EvadeMallLayout.ConcourseVaultCeilingY, palette.SkylightGlass, palette.WallPlaster, palette.DarkTrim, addMullions: true);
        BuildVaultedRoofWithRisers("Vault_WestConcourse", shell, EvadeMallLayout.WestConcourseVaultBounds, EvadeMallLayout.StandardCeilingY, EvadeMallLayout.ConcourseVaultCeilingY, palette.SkylightGlass, palette.WallPlaster, palette.DarkTrim, addMullions: true);
        BuildVaultedRoofWithRisers("Vault_EastConcourse", shell, EvadeMallLayout.EastConcourseVaultBounds, EvadeMallLayout.StandardCeilingY, EvadeMallLayout.ConcourseVaultCeilingY, palette.SkylightGlass, palette.WallPlaster, palette.DarkTrim, addMullions: true);
        BuildVaultedRoofWithRisers("Vault_Arcade", shell, new EvadeMallRect(-96f, -34f, -78f, -14f), EvadeMallLayout.StandardCeilingY, EvadeMallLayout.ArcadeCeilingY, palette.ArcadeWall, palette.ArcadeWall, palette.DarkTrim, addMullions: false);
        BuildVaultedRoofWithRisers("Vault_Garage", shell, new EvadeMallRect(34f, 96f, -78f, -14f), EvadeMallLayout.StandardCeilingY, EvadeMallLayout.ParkingGarageCeilingY, palette.GarageConcrete, palette.GarageConcrete, palette.DarkTrim, addMullions: false);
    }

    private static void BuildVaultedRoofWithRisers(
        string prefix,
        Transform parent,
        EvadeMallRect bounds,
        float baseY,
        float topY,
        Material roofMat,
        Material riserMat,
        Material trimMat,
        bool addMullions)
    {
        const float thick = 0.8f;
        BuildCeilingSlab(prefix + "_Roof", parent, bounds.MinX - 0.6f, bounds.MaxX + 0.6f, bounds.MinZ - 0.6f, bounds.MaxZ + 0.6f, topY, thick, roofMat);

        float riserH = (topY - baseY) + 0.6f;
        if (riserH > 0.1f)
        {
            float riserY = baseY + riserH * 0.5f - 0.2f;
            CreateBox(prefix + "_RiserN", parent, new Vector3(bounds.CenterX, riserY, bounds.MaxZ + 0.35f), new Vector3(bounds.SizeX + 1.4f, riserH, 0.7f), riserMat, LayerDefault, NavAreaNotWalkable);
            CreateBox(prefix + "_RiserS", parent, new Vector3(bounds.CenterX, riserY, bounds.MinZ - 0.35f), new Vector3(bounds.SizeX + 1.4f, riserH, 0.7f), riserMat, LayerDefault, NavAreaNotWalkable);
            CreateBox(prefix + "_RiserW", parent, new Vector3(bounds.MinX - 0.35f, riserY, bounds.CenterZ), new Vector3(0.7f, riserH, bounds.SizeZ + 1.4f), riserMat, LayerDefault, NavAreaNotWalkable);
            CreateBox(prefix + "_RiserE", parent, new Vector3(bounds.MaxX + 0.35f, riserY, bounds.CenterZ), new Vector3(0.7f, riserH, bounds.SizeZ + 1.4f), riserMat, LayerDefault, NavAreaNotWalkable);
        }

        if (addMullions)
        {
            float stepX = Math.Max(10f, bounds.SizeX / 4f);
            for (float mx = bounds.MinX + stepX; mx < bounds.MaxX - 1f; mx += stepX)
            {
                CreateVisualBox($"{prefix}_MullionX_{mx:0}", parent, new Vector3(mx, topY - 0.15f, bounds.CenterZ), new Vector3(0.4f, 0.32f, bounds.SizeZ), trimMat);
            }

            float stepZ = Math.Max(10f, bounds.SizeZ / 4f);
            for (float mz = bounds.MinZ + stepZ; mz < bounds.MaxZ - 1f; mz += stepZ)
            {
                CreateVisualBox($"{prefix}_MullionZ_{mz:0}", parent, new Vector3(bounds.CenterX, topY - 0.15f, mz), new Vector3(bounds.SizeX, 0.32f, 0.4f), trimMat);
            }
        }
    }

    private static void BuildCentralAtrium(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject root = new GameObject("CentralAtrium");
        root.transform.SetParent(geometryParent, false);

        float ax = EvadeMallLayout.AtriumHalfX;
        float az = EvadeMallLayout.AtriumHalfZ;
        float y = EvadeMallLayout.UpperFloorY;
        float rh = EvadeMallLayout.RailingHeight;
        float gapHalf = EvadeMallLayout.RailingGapWidth * 0.5f;

        // North & South rim railings with 8m drop-off gap at center
        BuildRailingSegment(root.transform, "AtriumRail_NW", new Vector3(-14f, y, az + 0.15f), 20f, 0.18f, rh, palette);
        BuildRailingSegment(root.transform, "AtriumRail_NE", new Vector3(14f, y, az + 0.15f), 20f, 0.18f, rh, palette);
        BuildRailingSegment(root.transform, "AtriumRail_SW", new Vector3(-14f, y, -(az + 0.15f)), 20f, 0.18f, rh, palette);
        BuildRailingSegment(root.transform, "AtriumRail_SE", new Vector3(14f, y, -(az + 0.15f)), 20f, 0.18f, rh, palette);

        // West & East rim railings leaving escalator landings and 8m center gap open
        BuildRailingSegment(root.transform, "AtriumRail_WN", new Vector3(-(ax + 0.15f), y, 8.5f), 0.18f, 9f, rh, palette);
        BuildRailingSegment(root.transform, "AtriumRail_WS", new Vector3(-(ax + 0.15f), y, -8.5f), 0.18f, 9f, rh, palette);
        BuildRailingSegment(root.transform, "AtriumRail_EN", new Vector3(ax + 0.15f, y, 8.5f), 0.18f, 9f, rh, palette);
        BuildRailingSegment(root.transform, "AtriumRail_ES", new Vector3(ax + 0.15f, y, -8.5f), 0.18f, 9f, rh, palette);

        // Full-height structural atrium columns (0 -> 14m, zero standable ledges)
        Vector2[] cols =
        {
            new Vector2(-ax - 0.6f, az + 0.6f),
            new Vector2(ax + 0.6f, az + 0.6f),
            new Vector2(-ax - 0.6f, -(az + 0.6f)),
            new Vector2(ax + 0.6f, -(az + 0.6f)),
            new Vector2(-gapHalf - 0.4f, az + 0.6f),
            new Vector2(gapHalf + 0.4f, az + 0.6f),
            new Vector2(-gapHalf - 0.4f, -(az + 0.6f)),
            new Vector2(gapHalf + 0.4f, -(az + 0.6f)),
        };

        for (int i = 0; i < cols.Length; i++)
        {
            CreateBox(
                $"AtriumColumn_{i:00}",
                root.transform,
                new Vector3(cols[i].x, EvadeMallLayout.StandardCeilingY * 0.5f, cols[i].y),
                new Vector3(1.1f, EvadeMallLayout.StandardCeilingY, 1.1f),
                palette.PillarConcrete,
                LayerDefault,
                NavAreaNotWalkable);
            // Branching stepped column capitals inspired by Randall Park & Rolling Acres atriums
            CreateVisualBox($"AtriumColCapMid_{i:00}", root.transform, new Vector3(cols[i].x, EvadeMallLayout.UpperFloorY - 0.55f, cols[i].y), new Vector3(2.2f, 0.55f, 2.2f), palette.FountainStone);
            CreateVisualBox($"AtriumColCapTop_{i:00}", root.transform, new Vector3(cols[i].x, EvadeMallLayout.StandardCeilingY - 0.75f, cols[i].y), new Vector3(2.6f, 0.75f, 2.6f), palette.FountainStone);
        }

        // Radial skylight diagonal ribs & suspended square pendant frames (Northridge Mall atrium references)
        CreateVisualBox("AtriumSkylightHub", propsParent, new Vector3(0f, EvadeMallLayout.AtriumCeilingY - 0.28f, 0f), new Vector3(5.4f, 0.45f, 5.4f), palette.DarkTrim);
        float[] frameXs = { -11f, 0f, 11f };
        float[] frameZs = { -9f, 9f };
        for (int fx = 0; fx < frameXs.Length; fx++)
        {
            for (int fz = 0; fz < frameZs.Length; fz++)
            {
                float px = frameXs[fx];
                float pz = frameZs[fz];
                float py = EvadeMallLayout.AtriumCeilingY - 2.3f;
                CreateVisualBox($"AtriumPendant_N_{fx}_{fz}", propsParent, new Vector3(px, py, pz + 1.8f), new Vector3(3.8f, 0.16f, 0.16f), palette.LightFixtureEmissive);
                CreateVisualBox($"AtriumPendant_S_{fx}_{fz}", propsParent, new Vector3(px, py, pz - 1.8f), new Vector3(3.8f, 0.16f, 0.16f), palette.LightFixtureEmissive);
                CreateVisualBox($"AtriumPendant_W_{fx}_{fz}", propsParent, new Vector3(px - 1.8f, py, pz), new Vector3(0.16f, 0.16f, 3.6f), palette.LightFixtureEmissive);
                CreateVisualBox($"AtriumPendant_E_{fx}_{fz}", propsParent, new Vector3(px + 1.8f, py, pz), new Vector3(0.16f, 0.16f, 3.6f), palette.LightFixtureEmissive);
            }
        }

        // Centerpiece Dry Tiered Circular/Octagonal Fountain Landmark (Northridge, Hickory Hollow & Silver Mall references)
        EvadeMallRect ftn = EvadeMallLayout.AtriumFountainBounds;
        GameObject fountain = new GameObject("AtriumDryFountain");
        fountain.transform.SetParent(propsParent, false);
        CreateVisualBox("AtriumTerrazzoRing", fountain.transform, new Vector3(0f, 0.015f, 0f), new Vector3(ftn.SizeX + 4.4f, 0.02f, ftn.SizeZ + 4.4f), palette.FountainStone);
        CreateBox("FountainOuterBasin", fountain.transform, new Vector3(0f, 0.42f, 0f), new Vector3(ftn.SizeX, 0.84f, ftn.SizeZ), palette.FountainStone, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox("FountainDryPool", fountain.transform, new Vector3(0f, 0.85f, 0f), new Vector3(ftn.SizeX - 0.9f, 0.06f, ftn.SizeZ - 0.9f), palette.PuddleDarkGloss);
        CreateVisualBox("FountainTier1", fountain.transform, new Vector3(0f, 1.35f, 0f), new Vector3(2.8f, 0.95f, 2.8f), palette.FountainStone);
        CreateVisualBox("FountainTier2", fountain.transform, new Vector3(0f, 2.15f, 0f), new Vector3(1.5f, 0.70f, 1.5f), palette.WallPlaster);
        CreateVisualBox("FountainSpire", fountain.transform, new Vector3(0f, 2.85f, 0f), new Vector3(0.65f, 0.75f, 0.65f), palette.BrushedSteel);
        CreateInvisibleBlocker("FountainAntiStand", root.transform, new Vector3(0f, 4.1f, 0f), new Vector3(ftn.SizeX, 6.5f, ftn.SizeZ));

        // Subtle standing rainwater puddles beneath damaged skylight (visual-only, flush, zero snag)
        CreateVisualBox("AtriumPuddle_W", fountain.transform, new Vector3(-8.2f, 0.016f, 2.5f), new Vector3(3.4f, 0.01f, 2.1f), palette.PuddleDarkGloss);
        CreateVisualBox("AtriumPuddle_E", fountain.transform, new Vector3(7.6f, 0.016f, -3.2f), new Vector3(2.8f, 0.01f, 3.1f), palette.PuddleDarkGloss);

        // 4 Quadrant Atrium planter islands (spaced >= 12.4m apart and >= 9.7m from central fountain)
        GameObject planters = new GameObject("AtriumPlanters");
        planters.transform.SetParent(propsParent, false);
        for (int i = 0; i < EvadeMallLayout.AtriumPlanterIslands.Length; i++)
        {
            EvadeMallRect rect = EvadeMallLayout.AtriumPlanterIslands[i];
            CreateBox($"AtriumPlanter_{i:00}", planters.transform, new Vector3(rect.CenterX, 0.525f, rect.CenterZ), new Vector3(rect.SizeX, 1.05f, rect.SizeZ), palette.PlanterBase, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"AtriumPlanterCoping_{i:00}", planters.transform, new Vector3(rect.CenterX, 1.07f, rect.CenterZ), new Vector3(rect.SizeX + 0.16f, 0.08f, rect.SizeZ + 0.16f), palette.FountainStone);
            CreateVisualBox($"AtriumFoliage_{i:00}", planters.transform, new Vector3(rect.CenterX, 1.42f, rect.CenterZ), new Vector3(rect.SizeX * 0.72f, 0.65f, rect.SizeZ * 0.72f), palette.PlanterFoliage);
        }
    }

    private static void BuildAllNavigableRamps(Transform parent, MallPalette palette)
    {
        GameObject rampsRoot = new GameObject("NavigableRamps");
        rampsRoot.transform.SetParent(parent, false);

        for (int i = 0; i < EvadeMallLayout.AllRamps.Length; i++)
        {
            BuildRampFromDef(rampsRoot.transform, EvadeMallLayout.AllRamps[i], palette);
        }
    }

    private static void BuildRampFromDef(Transform parent, in EvadeMallRampDef ramp, MallPalette palette)
    {
        Vector3 start = new Vector3(ramp.StartX, ramp.BottomY, ramp.StartZ);
        Vector3 end = new Vector3(ramp.EndX, ramp.TopY, ramp.EndZ);
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length < 0.1f)
        {
            return;
        }

        Vector3 forward = delta / length;
        Vector3 horizForward = new Vector3(delta.x, 0f, delta.z).normalized;
        Vector3 sideRight = Vector3.Cross(Vector3.up, horizForward).normalized;
        Vector3 upNormal = Vector3.Cross(sideRight, forward).normalized;
        if (upNormal.y < 0f)
        {
            upNormal = -upNormal;
        }

        const float thickness = 0.55f;
        Vector3 midTop = (start + end) * 0.5f;
        Vector3 center = midTop - upNormal * (thickness * 0.5f);
        Quaternion rot = Quaternion.LookRotation(forward, upNormal);

        Material treadMat = ramp.ZoneId == EvadeMallZoneId.Cinema
            ? palette.CinemaCarpet
            : ramp.ZoneId == EvadeMallZoneId.ParkingGarage
                ? palette.GarageConcrete
                : ramp.ZoneId == EvadeMallZoneId.ArcadePlayZone
                    ? palette.PlayDeckYellow
                    : palette.EscalatorTread;

        GameObject rampGo = CreateBox(
            ramp.Name,
            parent,
            center,
            new Vector3(ramp.Width, thickness, length + 0.6f),
            treadMat,
            LayerGround,
            NavAreaWalkable);
        rampGo.transform.rotation = rot;

        // Add balustrades & safety trim on escalators and steep connectors (skip full-width cinema floors)
        if (ramp.ZoneId != EvadeMallZoneId.Cinema || ramp.Width <= 8f)
        {
            float halfW = ramp.Width * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 railCenter = midTop + sideRight * (side * (halfW + 0.14f)) + upNormal * 0.48f;
                GameObject rail = CreateBox(
                    $"{ramp.Name}_Rail_{(side > 0 ? "R" : "L")}",
                    parent,
                    railCenter,
                    new Vector3(0.24f, 0.96f, length + 0.3f),
                    ramp.ZoneId == EvadeMallZoneId.ParkingGarage ? palette.GarageConcrete : palette.BrushedSteel,
                    LayerDefault,
                    NavAreaNotWalkable);
                rail.transform.rotation = rot;

                Vector3 trimCenter = midTop + sideRight * (side * (halfW - 0.12f)) + upNormal * 0.02f;
                GameObject trim = CreateVisualBox(
                    $"{ramp.Name}_Trim_{(side > 0 ? "R" : "L")}",
                    parent,
                    trimCenter,
                    new Vector3(0.18f, 0.04f, length),
                    palette.EscalatorTrim);
                trim.transform.rotation = rot;
            }
        }
    }

    private static void BuildFoodCourtZone(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject geom = new GameObject("Zone_FoodCourt");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_FoodCourt");
        props.transform.SetParent(propsParent, false);

        float yU = EvadeMallLayout.UpperFloorY;
        float rh = EvadeMallLayout.RailingHeight;

        // Upper Food Court Balcony railings overlooking open dining floor (with wide 8m drop-off gaps)
        BuildRailingSegment(geom.transform, "FC_Rail_WN", new Vector3(-24.15f, yU, -36f), 0.18f, 16f, rh, palette);
        BuildRailingSegment(geom.transform, "FC_Rail_WS", new Vector3(-24.15f, yU, -62f), 0.18f, 16f, rh, palette);
        BuildRailingSegment(geom.transform, "FC_Rail_EN", new Vector3(24.15f, yU, -36f), 0.18f, 16f, rh, palette);
        BuildRailingSegment(geom.transform, "FC_Rail_ES", new Vector3(24.15f, yU, -62f), 0.18f, 16f, rh, palette);
        BuildRailingSegment(geom.transform, "FC_Rail_SW", new Vector3(-14f, yU, -70.15f), 20f, 0.18f, rh, palette);
        BuildRailingSegment(geom.transform, "FC_Rail_SE", new Vector3(14f, yU, -70.15f), 20f, 0.18f, rh, palette);

        // Open Food Court dining table clusters (spaced >= 8.5m edge-to-edge for open chases & knockback)
        for (int i = 0; i < EvadeMallLayout.FoodCourtIslands.Length; i++)
        {
            EvadeMallRect r = EvadeMallLayout.FoodCourtIslands[i];
            CreateBox($"FC_TableBase_{i:00}", props.transform, new Vector3(r.CenterX, 0.45f, r.CenterZ), new Vector3(r.SizeX, 0.9f, r.SizeZ), palette.FoodCourtTable, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"FC_TableTop_{i:00}", props.transform, new Vector3(r.CenterX, 0.95f, r.CenterZ), new Vector3(r.SizeX + 0.2f, 0.1f, r.SizeZ + 0.2f), palette.WallPlaster);
            // Stylized seat bench curbs tucked flush under table overhang (visual only, zero snag)
            CreateVisualBox($"FC_SeatBenchN_{i:00}", props.transform, new Vector3(r.CenterX, 0.28f, r.MaxZ - 0.15f), new Vector3(r.SizeX - 0.4f, 0.52f, 0.28f), palette.DarkTrim);
            CreateVisualBox($"FC_SeatBenchS_{i:00}", props.transform, new Vector3(r.CenterX, 0.28f, r.MinZ + 0.15f), new Vector3(r.SizeX - 0.4f, 0.52f, 0.28f), palette.DarkTrim);
        }

        // Vendor stalls flanking West (x = -34), East (x = +34), and South (z = -78) with wide 8-10m pass-through portals
        BuildWallAlongZWithDoor(geom.transform, "FC_WestBoundary_GF", -34f, -78f, -28f, 0f, 6.5f, 0.6f, 8.0f, 6.0f, palette.WallPlaster, palette.EscalatorTrim);
        BuildWallAlongZWithDoor(geom.transform, "FC_WestBoundary_UF", -34f, -78f, -28f, yU, 7.0f, 0.6f, 8.0f, 6.0f, palette.WallPlaster, palette.EscalatorTrim);
        BuildWallAlongZWithDoor(geom.transform, "FC_EastBoundary_GF", 34f, -78f, -28f, 0f, 6.5f, 0.6f, 8.0f, 6.0f, palette.WallPlaster, palette.EscalatorTrim);
        BuildWallAlongZWithDoor(geom.transform, "FC_EastBoundary_UF", 34f, -78f, -28f, yU, 7.0f, 0.6f, 8.0f, 6.0f, palette.WallPlaster, palette.EscalatorTrim);
        BuildWallAlongXWithDoor(geom.transform, "FC_SouthBoundary_GF", -78f, -34f, 34f, 0f, 6.5f, 0.6f, 10.0f, 6.0f, palette.ServiceWall, palette.EscalatorTrim);
        BuildWallAlongXWithDoor(geom.transform, "FC_SouthBoundary_UF", -78f, -34f, 34f, yU, 7.0f, 0.6f, 10.0f, 6.0f, palette.ServiceWall, palette.EscalatorTrim);

        // Color-coded White & Red Food Court vendor bays with curved glass display cases, pendant lights & menu boards (White Flint & Northridge references)
        Material[] stallAccents = { palette.VendorRedTrim, palette.PlayDeckCyan, palette.EscalatorTrim, palette.VendorRedTrim };
        float[] vendorZs = { -35f, -68f };
        for (int i = 0; i < vendorZs.Length; i++)
        {
            float vz = vendorZs[i];
            CreateBox($"FC_VendorCounterW_{i:00}", props.transform, new Vector3(-31.8f, 0.55f, vz), new Vector3(2.2f, 1.1f, 8.5f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"FC_VendorTrimW_{i:00}", props.transform, new Vector3(-30.68f, 1.08f, vz), new Vector3(0.14f, 0.14f, 8.6f), palette.VendorRedTrim);
            CreateVisualBox($"FC_VendorCaseW_{i:00}", props.transform, new Vector3(-30.85f, 1.42f, vz), new Vector3(0.65f, 0.62f, 3.6f), palette.RailingGlass);
            CreateVisualBox($"FC_VendorFasciaW_{i:00}", props.transform, new Vector3(-33.1f, 5.4f, vz), new Vector3(0.45f, 0.95f, 9.0f), stallAccents[i * 2]);
            CreateVisualBox($"FC_MenuBoardW_{i:00}", props.transform, new Vector3(-33.4f, 4.2f, vz), new Vector3(0.2f, 1.2f, 8.2f), palette.LightFixtureEmissive);
            CreateVisualBox($"FC_PendantW_A_{i:00}", props.transform, new Vector3(-31.2f, 3.3f, vz - 2.0f), new Vector3(0.65f, 0.24f, 0.65f), palette.VendorRedTrim);
            CreateVisualBox($"FC_PendantW_B_{i:00}", props.transform, new Vector3(-31.2f, 3.3f, vz + 2.0f), new Vector3(0.65f, 0.24f, 0.65f), palette.VendorRedTrim);

            CreateBox($"FC_VendorCounterE_{i:00}", props.transform, new Vector3(31.8f, 0.55f, vz), new Vector3(2.2f, 1.1f, 8.5f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"FC_VendorTrimE_{i:00}", props.transform, new Vector3(30.68f, 1.08f, vz), new Vector3(0.14f, 0.14f, 8.6f), palette.VendorRedTrim);
            CreateVisualBox($"FC_VendorCaseE_{i:00}", props.transform, new Vector3(30.85f, 1.42f, vz), new Vector3(0.65f, 0.62f, 3.6f), palette.RailingGlass);
            CreateVisualBox($"FC_VendorFasciaE_{i:00}", props.transform, new Vector3(33.1f, 5.4f, vz), new Vector3(0.45f, 0.95f, 9.0f), stallAccents[i * 2 + 1]);
            CreateVisualBox($"FC_MenuBoardE_{i:00}", props.transform, new Vector3(33.4f, 4.2f, vz), new Vector3(0.2f, 1.2f, 8.2f), palette.LightFixtureEmissive);
            CreateVisualBox($"FC_PendantE_A_{i:00}", props.transform, new Vector3(31.2f, 3.3f, vz - 2.0f), new Vector3(0.65f, 0.24f, 0.65f), palette.VendorRedTrim);
            CreateVisualBox($"FC_PendantE_B_{i:00}", props.transform, new Vector3(31.2f, 3.3f, vz + 2.0f), new Vector3(0.65f, 0.24f, 0.65f), palette.VendorRedTrim);
        }

        // Owings Mills barrel-vault arched steel roof ribs + White Flint pastel neon ceiling coves
        float[] vaultZs = { -34f, -42f, -50f, -58f, -66f };
        for (int v = 0; v < vaultZs.Length; v++)
        {
            float vz = vaultZs[v];
            CreateVisualBox($"FC_BarrelRibL_{v:00}", props.transform, new Vector3(-16f, 14.55f, vz), new Vector3(14f, 0.34f, 0.34f), palette.WallPlaster).transform.rotation = Quaternion.Euler(0f, 0f, 10f);
            CreateVisualBox($"FC_BarrelRibC_{v:00}", props.transform, new Vector3(0f, 15.25f, vz), new Vector3(20f, 0.34f, 0.34f), palette.WallPlaster);
            CreateVisualBox($"FC_BarrelRibR_{v:00}", props.transform, new Vector3(16f, 14.55f, vz), new Vector3(14f, 0.34f, 0.34f), palette.WallPlaster).transform.rotation = Quaternion.Euler(0f, 0f, -10f);
        }
        CreateVisualBox("FC_NeonCoveW", props.transform, new Vector3(-23.6f, 13.85f, -49f), new Vector3(0.22f, 0.22f, 40f), palette.PlayDeckCyan);
        CreateVisualBox("FC_NeonCoveE", props.transform, new Vector3(23.6f, 13.85f, -49f), new Vector3(0.22f, 0.22f, 40f), palette.PlayDeckMagenta);

        // White Flint mural-backed fixed dark benches with bright yellow trim along South Food Court wall (clear of 10m center portal)
        float[] muralXs = { -17f, 17f };
        for (int m = 0; m < muralXs.Length; m++)
        {
            float mx = muralXs[m];
            CreateVisualBox($"FC_MuralBackdrop_{m:00}", props.transform, new Vector3(mx, 3.2f, -77.55f), new Vector3(16f, 3.2f, 0.14f), palette.FoodCourtMuralWarm);
            CreateVisualBox($"FC_MuralBenchBase_{m:00}", props.transform, new Vector3(mx, 0.42f, -76.95f), new Vector3(14f, 0.84f, 0.95f), palette.DarkTrim);
            CreateVisualBox($"FC_MuralBenchTrim_{m:00}", props.transform, new Vector3(mx, 0.92f, -76.92f), new Vector3(14.1f, 0.12f, 0.98f), palette.EscalatorTrim);
        }

        // Cylindrical perimeter balcony columns (White Flint & Hickory Hollow references)
        float[] fcColZs = { -35f, -49f, -63f };
        for (int c = 0; c < fcColZs.Length; c++)
        {
            CreateVisualCylinder($"FC_ColumnW_{c:00}", props.transform, new Vector3(-24.4f, 7.0f, fcColZs[c]), new Vector3(0.75f, 7.0f, 0.75f), palette.WallPlaster);
            CreateVisualCylinder($"FC_ColumnE_{c:00}", props.transform, new Vector3(24.4f, 7.0f, fcColZs[c]), new Vector3(0.75f, 7.0f, 0.75f), palette.WallPlaster);
        }
    }

    private static void BuildDepartmentStoreZone(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject geom = new GameObject("Zone_DepartmentStore");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_DepartmentStore");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float wh = f == 0 ? 6.5f : 7.0f;

            // South wall facing West Concourse: main 10m portal at x = -52 (+ 6m West Jewelry Gallery rear door at x = -78 on Upper)
            if (f == 1)
            {
                BuildWallAlongXWithTwoDoors(geom.transform, $"Dept_SouthWall_F{f}", 14f, -96f, -34f, -78f, 6.0f, -52f, 10f, fy, wh, 0.6f, 6.0f, palette.DeptWall, palette.DeptAccentBurgundy);
            }
            else
            {
                BuildWallAlongXWithDoorAt(geom.transform, $"Dept_SouthWall_F{f}", 14f, -96f, -34f, -52f, fy, wh, 0.6f, 10f, 6.0f, palette.DeptWall, palette.DeptAccentBurgundy);
            }

            // Atrium transition archway along x = -34, z:[14..28] (6.5m portal into Central Atrium)
            BuildWallAlongZWithDoorAt(geom.transform, $"Dept_AtriumWall_F{f}", -34f, 14f, 28f, 21f, fy, wh, 0.6f, 6.5f, 6.0f, palette.DeptWall, palette.DeptAccentBurgundy);
            // West wall into West BOH (6.5m wide service doorway at z = 46)
            BuildWallAlongZWithDoorAt(geom.transform, $"Dept_WestWall_F{f}", -96f, 14f, 78f, 46f, fy, wh, 0.6f, 6.5f, 6.0f, palette.ServiceWall, palette.DarkTrim);
            // North wall into North BOH (6.5m wide service doorway at x = -65)
            BuildWallAlongXWithDoorAt(geom.transform, $"Dept_NorthWall_F{f}", 78f, -96f, -34f, -65f, fy, wh, 0.6f, 6.5f, 6.0f, palette.ServiceWall, palette.DarkTrim);

            // Contrasting central tile aisle running South->North through sales floor (Sears central aisle reference)
            CreateVisualBox($"DeptCentralAisle_F{f}", props.transform, new Vector3(-65f, fy + 0.02f, 46f), new Vector3(8.5f, 0.02f, 60f), palette.TileFloorUpper);

            // Regular ~10m Sears/JCPenney structural white column grid with decorative capitals & fluorescent light rows
            float[] deptColXs = { -84f, -74.8f, -55.2f, -46f };
            float[] deptColZs = { 28f, 56f, 70f };
            for (int ix = 0; ix < deptColXs.Length; ix++)
            {
                for (int iz = 0; iz < deptColZs.Length; iz++)
                {
                    float cx = deptColXs[ix];
                    float cz = deptColZs[iz];
                    CreateBox($"DeptCol_F{f}_{ix}_{iz}", geom.transform, new Vector3(cx, fy + wh * 0.5f, cz), new Vector3(0.85f, wh, 0.85f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
                    CreateVisualBox($"DeptColCap_F{f}_{ix}_{iz}", props.transform, new Vector3(cx, fy + wh - 0.35f, cz), new Vector3(1.25f, 0.32f, 1.25f), palette.DeptAccentBurgundy);
                }

                // Overhead repeating acoustic ceiling fluorescent panel strips (Sears Lincoln Park reference)
                CreateVisualBox($"DeptFluorRow_F{f}_{ix}", props.transform, new Vector3(deptColXs[ix], fy + wh - 0.12f, 46f), new Vector3(0.55f, 0.08f, 54f), palette.LightFixtureEmissive);
            }

            // Open-ended fitting-room cubicle strips along West interior wall (Dixie Square JCPenney reference, zero dead-ends)
            for (int s = 0; s < EvadeMallLayout.DeptStoreFittingRoomStrips.Length; s++)
            {
                EvadeMallRect strip = EvadeMallLayout.DeptStoreFittingRoomStrips[s];
                CreateBox($"DeptFittingWall_F{f}_{s}", geom.transform, new Vector3(strip.MaxX, fy + 1.35f, strip.CenterZ), new Vector3(0.28f, 2.7f, strip.SizeZ), palette.DeptWall, LayerDefault, NavAreaNotWalkable);
                CreateInvisibleBlocker($"DeptFittingClip_F{f}_{s}", geom.transform, new Vector3(strip.CenterX, fy + 2.7f + (wh - 2.7f) * 0.5f, strip.CenterZ), new Vector3(strip.SizeX, wh - 2.7f, strip.SizeZ));
                for (int stall = 0; stall < 3; stall++)
                {
                    float pz = strip.MinZ + 2.0f + stall * 2.0f;
                    CreateVisualBox($"DeptFittingDiv_F{f}_{s}_{stall}", props.transform, new Vector3(strip.CenterX, fy + 1.25f, pz), new Vector3(strip.SizeX - 0.2f, 2.5f, 0.12f), palette.WallPlaster);
                }
            }

            // Structured clothing rack & display aisle rows with circular rack rings + anti-stand ceiling clip
            for (int i = 0; i < EvadeMallLayout.DeptStoreRackIslands.Length; i++)
            {
                EvadeMallRect r = EvadeMallLayout.DeptStoreRackIslands[i];
                CreateBox($"DeptRack_F{f}_{i:00}", props.transform, new Vector3(r.CenterX, fy + 1.05f, r.CenterZ), new Vector3(r.SizeX, 2.1f, r.SizeZ), palette.DeptAccentBurgundy, LayerDefault, NavAreaNotWalkable);
                CreateVisualBox($"DeptRackTrim_F{f}_{i:00}", props.transform, new Vector3(r.CenterX, fy + 2.12f, r.CenterZ), new Vector3(r.SizeX + 0.08f, 0.08f, r.SizeZ + 0.08f), palette.BrushedSteel);
                CreateVisualCylinder($"DeptRackRingL_F{f}_{i:00}", props.transform, new Vector3(r.MinX + 1.4f, fy + 1.35f, r.CenterZ), new Vector3(1.15f, 0.04f, 1.15f), palette.BrushedSteel);
                CreateVisualCylinder($"DeptRackRingR_F{f}_{i:00}", props.transform, new Vector3(r.MaxX - 1.4f, fy + 1.35f, r.CenterZ), new Vector3(1.15f, 0.04f, 1.15f), palette.BrushedSteel);
                // Anti-stand clip from rack top up to ceiling so players cannot cheese-camp on clothing racks
                float clipH = wh - 2.1f;
                CreateInvisibleBlocker($"DeptRackClip_F{f}_{i:00}", geom.transform, new Vector3(r.CenterX, fy + 2.1f + clipH * 0.5f, r.CenterZ), new Vector3(r.SizeX, clipH, r.SizeZ));
            }
        }

        // Standing water puddle near collapsed ceiling tile patch on ground floor (Dixie Square reference, visual-only)
        CreateVisualBox("DeptPuddle_GF", props.transform, new Vector3(-65f, 0.025f, 34f), new Vector3(4.2f, 0.01f, 3.0f), palette.PuddleDarkGloss);

        // Upper escalator well railings (North & South sides; West & East open for escalator landings)
        float yU = EvadeMallLayout.UpperFloorY;
        BuildRailingSegment(geom.transform, "DeptEscRail_N", new Vector3(-65f, yU, 53.15f), 18f, 0.18f, EvadeMallLayout.RailingHeight, palette);
        BuildRailingSegment(geom.transform, "DeptEscRail_S", new Vector3(-65f, yU, 38.85f), 18f, 0.18f, EvadeMallLayout.RailingHeight, palette);
    }

    private static void BuildCinemaZone(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject geom = new GameObject("Zone_Cinema");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_Cinema");
        props.transform.SetParent(propsParent, false);

        // Outer Cinema Lobby boundaries (South -> East Concourse, North -> North BOH) on both floors
        // On Ground Floor, also open 6m front emergency exits at x = 90 from Theater 1 (South) and Theater 3 (North)!
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float wh = f == 0 ? 7.0f : 7.0f;
            if (f == 0)
            {
                BuildWallAlongXWithTwoDoors(geom.transform, $"Cinema_SouthWall_F{f}", 14f, 34f, 96f, 43f, 10f, 90f, 6.0f, fy, wh, 0.6f, 6.0f, palette.CinemaWall, palette.CinemaSeatRed);
                BuildWallAlongXWithTwoDoors(geom.transform, $"Cinema_NorthWall_F{f}", 78f, 34f, 96f, 43f, 6.5f, 90f, 6.0f, fy, wh, 0.6f, 6.0f, palette.ServiceWall, palette.CinemaSeatRed);
            }
            else
            {
                BuildWallAlongXWithDoorAt(geom.transform, $"Cinema_SouthWall_F{f}", 14f, 34f, 96f, 43f, fy, wh, 0.6f, 10f, 6.0f, palette.CinemaWall, palette.CinemaSeatRed);
                BuildWallAlongXWithDoorAt(geom.transform, $"Cinema_NorthWall_F{f}", 78f, 34f, 96f, 43f, fy, wh, 0.6f, 6.5f, 6.0f, palette.ServiceWall, palette.CinemaSeatRed);
            }

            // Atrium transition archway along x = +34, z:[14..28] (6.5m portal into Central Atrium)
            BuildWallAlongZWithDoorAt(geom.transform, $"Cinema_AtriumWall_F{f}", 34f, 14f, 28f, 21f, fy, f == 0 ? 6.5f : 7.0f, 0.6f, 6.5f, 6.0f, palette.CinemaWall, palette.CinemaSeatRed);
        }

        // East Wall behind the 3 movie screens (x = 96): Ground Floor emergency exits into East BOH for ALL 3 theaters!
        BuildWallAlongZWithDoorAt(geom.transform, "Cinema_T1_EastExit", 96f, 14f, 35f, 24.5f, 0f, 14.0f, 0.6f, 6.0f, 6.0f, palette.CinemaWall, palette.DarkTrim);
        BuildWallAlongZWithDoorAt(geom.transform, "Cinema_T2_EastExit", 96f, 35f, 57f, 46.0f, 0f, 14.0f, 0.6f, 6.0f, 6.0f, palette.CinemaWall, palette.DarkTrim);
        BuildWallAlongZWithDoorAt(geom.transform, "Cinema_T3_EastExit", 96f, 57f, 78f, 67.5f, 0f, 14.0f, 0.6f, 6.0f, 6.0f, palette.CinemaWall, palette.DarkTrim);

        // Acoustic divider walls between Theater 1 <-> Theater 2 (z = 35) and Theater 2 <-> Theater 3 (z = 57)
        // Each has a wide 5.5m cross-aisle doorway at the front (x = 90, y = 0) so players can loop theater-to-theater!
        BuildWallAlongXWithDoorAt(geom.transform, "Cinema_Div_1_2", 35f, 52f, 96f, 90f, 0f, 14.0f, 0.5f, 5.5f, 6.0f, palette.CinemaWall, palette.DarkTrim);
        BuildWallAlongXWithDoorAt(geom.transform, "Cinema_Div_2_3", 57f, 52f, 96f, 90f, 0f, 14.0f, 0.5f, 5.5f, 6.0f, palette.CinemaWall, palette.DarkTrim);

        // Wall separating Upper Cinema Lobby (x = 52) from Theater 1, 2, 3 upper rear entries (6.5m wide portals at y = 7!)
        BuildWallAlongZWithDoorAt(geom.transform, "Cinema_T1_RearEntry", 52f, 14f, 35f, 24.5f, 7.0f, 7.0f, 0.5f, 6.5f, 6.0f, palette.CinemaWall, palette.CinemaSeatRed);
        BuildWallAlongZWithDoorAt(geom.transform, "Cinema_T2_RearEntry", 52f, 35f, 57f, 46.0f, 7.0f, 7.0f, 0.5f, 6.5f, 6.0f, palette.CinemaWall, palette.CinemaSeatRed);
        BuildWallAlongZWithDoorAt(geom.transform, "Cinema_T3_RearEntry", 52f, 57f, 78f, 67.5f, 7.0f, 7.0f, 0.5f, 6.5f, 6.0f, palette.CinemaWall, palette.CinemaSeatRed);

        // Solid wall closing off the dead under-rake void below y = 7 at x = 52 so nobody gets trapped under the ramp slope
        CreateBox("Cinema_UnderRakeSeal", geom.transform, new Vector3(52f, 3.2f, 46f), new Vector3(0.6f, 6.4f, 64f), palette.CinemaWall, LayerDefault, NavAreaNotWalkable);

        // Checkerboard Lobby Tile Inlay & Framed Movie Poster Lightboxes (Randall Park Cinema & Abandoned Multiplex references)
        for (int tx = 0; tx < 4; tx++)
        {
            for (int tz = 0; tz < 10; tz++)
            {
                if (((tx + tz) & 1) == 0)
                {
                    CreateVisualBox($"CinemaCheckTile_{tx}_{tz}", props.transform, new Vector3(37.5f + tx * 3.6f, 0.02f, 20f + tz * 5.6f), new Vector3(3.4f, 0.015f, 5.2f), palette.WallPlaster);
                }
            }
        }
        float[] posterZs = { 21f, 29f, 61f, 70f };
        for (int p = 0; p < posterZs.Length; p++)
        {
            CreateVisualBox($"CinemaPosterFrame_GF_{p}", props.transform, new Vector3(51.6f, 2.7f, posterZs[p]), new Vector3(0.14f, 2.1f, 1.55f), palette.EscalatorTrim);
            CreateVisualBox($"CinemaPosterGlow_GF_{p}", props.transform, new Vector3(51.52f, 2.7f, posterZs[p]), new Vector3(0.06f, 1.85f, 1.3f), palette.CinemaScreenGlow);
            CreateVisualBox($"CinemaPosterFrame_UF_{p}", props.transform, new Vector3(34.45f, 9.7f, posterZs[p]), new Vector3(0.14f, 2.1f, 1.55f), palette.EscalatorTrim);
            CreateVisualBox($"CinemaPosterGlow_UF_{p}", props.transform, new Vector3(34.53f, 9.7f, posterZs[p]), new Vector3(0.06f, 1.85f, 1.3f), palette.CinemaScreenGlow);
        }

        // Ground Lobby Art-Deco Circular/Octagonal Concession Kiosk (Randall Park Cinema reference, >= 6m loop all around + anti-stand clip!)
        CreateBox("Cinema_ConcessionBase", props.transform, new Vector3(44f, 0.58f, 64f), new Vector3(3.2f, 1.16f, 8.6f), palette.VendorRedTrim, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox("Cinema_ConcessionSkirtCheck", props.transform, new Vector3(44f, 0.42f, 64f), new Vector3(3.28f, 0.42f, 8.68f), palette.WallPlaster);
        CreateVisualBox("Cinema_ConcessionGlass", props.transform, new Vector3(44f, 1.48f, 64f), new Vector3(3.15f, 0.65f, 6.2f), palette.RailingGlass);
        CreateVisualBox("Cinema_ConcessionPostN", props.transform, new Vector3(44f, 2.3f, 68.1f), new Vector3(0.42f, 3.4f, 0.42f), palette.BrushedSteel);
        CreateVisualBox("Cinema_ConcessionPostS", props.transform, new Vector3(44f, 2.3f, 59.9f), new Vector3(0.42f, 3.4f, 0.42f), palette.BrushedSteel);
        CreateVisualBox("Cinema_ConcessionCanopy", props.transform, new Vector3(44f, 3.85f, 64f), new Vector3(3.8f, 0.68f, 9.4f), palette.CinemaSeatRed);
        CreateVisualBox("Cinema_ConcessionMarqueeBand", props.transform, new Vector3(44f, 4.25f, 64f), new Vector3(3.92f, 0.24f, 9.52f), palette.EscalatorTrim);
        CreateInvisibleBlocker("Cinema_ConcessionClip", geom.transform, new Vector3(44f, 5.2f, 64f), new Vector3(3.8f, 2.5f, 9.4f));

        // Inside each of the 3 Dark Theaters: Glowing Movie Screen, Exposed Roof Beams, Projection Booth Window, Red EXIT Sign & Seat Banks
        for (int t = 0; t < EvadeMallLayout.CinemaTheaters.Length; t++)
        {
            EvadeMallRect th = EvadeMallLayout.CinemaTheaters[t];
            float cz = th.CenterZ;

            // Tall glowing movie screen mounted high on East wall above the 6m emergency exit door
            CreateVisualBox($"Cinema_Screen_{t + 1}", props.transform, new Vector3(95.3f, 9.6f, cz), new Vector3(0.25f, 5.4f, th.SizeZ - 4.5f), palette.CinemaScreenGlow);
            // Red glowing EXIT sign above the East emergency exit door (Abandoned Multiplex Auditorium reference)
            CreateVisualBox($"Cinema_ExitSign_{t + 1}", props.transform, new Vector3(95.35f, 6.45f, cz), new Vector3(0.18f, 0.42f, 1.35f), palette.ExitSignRedEmissive);
            // Rear projection booth viewport & projector housing high on x = 52 wall (Abandoned Cinema Projector reference)
            CreateVisualBox($"Cinema_ProjWindow_{t + 1}", props.transform, new Vector3(52.4f, 12.1f, cz), new Vector3(0.18f, 0.95f, 2.8f), palette.CinemaScreenGlow);
            CreateVisualBox($"Cinema_ProjFrame_{t + 1}", props.transform, new Vector3(52.35f, 12.1f, cz), new Vector3(0.22f, 1.15f, 3.1f), palette.DarkTrim);
            // Exposed dark auditorium roof trusses (Randall Park Theater Auditorium reference)
            for (int bx = 0; bx < 4; bx++)
            {
                CreateVisualBox($"Cinema_Beam_T{t + 1}_{bx}", props.transform, new Vector3(60f + bx * 9.5f, 13.45f, cz), new Vector3(0.35f, 0.45f, th.SizeZ - 1.0f), palette.DarkTrim);
            }

            // 5 stepped seating-row blocks on Left and Right of the 5.5m central sloped aisle (x = 58..82)
            // Plus recessed amber guide strips along the edges of the central sloped aisle (visual only, flush)
            for (int row = 0; row < 5; row++)
            {
                float rx = 58f + row * 5.8f;
                float floorYAtRow = Mathf.Lerp(7.0f, 0.0f, (rx - 52f) / (86f - 52f));
                for (int side = -1; side <= 1; side += 2)
                {
                    float rz = cz + side * 5.3f;
                    CreateBox(
                        $"CinemaSeatBank_T{t + 1}_R{row}_{(side > 0 ? "N" : "S")}",
                        props.transform,
                        new Vector3(rx, floorYAtRow + 0.55f, rz),
                        new Vector3(1.1f, 1.1f, 4.2f),
                        palette.CinemaSeatRed,
                        LayerDefault,
                        NavAreaNotWalkable);
                    CreateVisualBox(
                        $"CinemaAisleGlow_T{t + 1}_R{row}_{(side > 0 ? "N" : "S")}",
                        props.transform,
                        new Vector3(rx, floorYAtRow + 0.04f, cz + side * 2.85f),
                        new Vector3(2.4f, 0.06f, 0.14f),
                        palette.EmergencyAmberEmissive);
                }
            }
        }
    }

    private static void BuildArcadePlayZone(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject geom = new GameObject("Zone_ArcadePlayZone");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_ArcadePlayZone");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float wh = f == 0 ? 6.5f : 7.0f;
            if (f == 0)
            {
                BuildWallAlongXWithTwoDoors(geom.transform, $"Arcade_NorthWall_F{f}", -14f, -96f, -34f, -78f, 6.0f, -52f, 10f, fy, wh, 0.6f, 6.0f, palette.ArcadeWall, palette.PlayDeckMagenta);
            }
            else
            {
                BuildWallAlongXWithDoorAt(geom.transform, $"Arcade_NorthWall_F{f}", -14f, -96f, -34f, -52f, fy, wh, 0.6f, 10f, 6.0f, palette.ArcadeWall, palette.PlayDeckMagenta);
            }

            BuildWallAlongZWithDoorAt(geom.transform, $"Arcade_WestWall_F{f}", -96f, -78f, -14f, -46f, fy, wh, 0.6f, 6.5f, 6.0f, palette.ServiceWall, palette.PlayDeckCyan);
            BuildWallAlongXWithDoorAt(geom.transform, $"Arcade_SouthWall_F{f}", -78f, -96f, -34f, -65f, fy, wh, 0.6f, 6.5f, 6.0f, palette.ServiceWall, palette.PlayDeckCyan);
        }

        // Sculpted upright & double Arcade Cabinet Banks on Ground Floor (Abandoned Arcade Cabinet Rows & Double Cabinets references)
        Material[] screenColors = { palette.PlayDeckCyan, palette.PlayDeckMagenta, palette.PlayDeckLime, palette.PlayDeckYellow };
        for (int i = 0; i < EvadeMallLayout.ArcadeCabinetBanks.Length; i++)
        {
            EvadeMallRect b = EvadeMallLayout.ArcadeCabinetBanks[i];
            Material screenMat = screenColors[i % screenColors.Length];
            CreateBox($"ArcadeBank_{i:00}", props.transform, new Vector3(b.CenterX, 1.05f, b.CenterZ), new Vector3(b.SizeX, 2.1f, b.SizeZ), palette.DarkTrim, LayerDefault, NavAreaNotWalkable);
            // Glowing backlit top marquee strip, angled CRT screen band, and protruding joystick control deck lip
            CreateVisualBox($"ArcadeMarquee_{i:00}", props.transform, new Vector3(b.CenterX, 1.98f, b.CenterZ), new Vector3(b.SizeX + 0.08f, 0.24f, b.SizeZ + 0.10f), screenMat);
            CreateVisualBox($"ArcadeScreen_{i:00}", props.transform, new Vector3(b.CenterX, 1.42f, b.CenterZ), new Vector3(b.SizeX + 0.06f, 0.62f, b.SizeZ + 0.06f), screenMat);
            CreateVisualBox($"ArcadeControlDeck_{i:00}", props.transform, new Vector3(b.CenterX, 0.96f, b.CenterZ), new Vector3(b.SizeX + 0.22f, 0.14f, b.SizeZ + 0.22f), palette.BrushedSteel);
            CreateInvisibleBlocker($"ArcadeBankClip_{i:00}", geom.transform, new Vector3(b.CenterX, 4.25f, b.CenterZ), new Vector3(b.SizeX, 4.3f, b.SizeZ));
        }

        // Checkered Blue/Green Padded Foam Floor under Kids Play Zone (Indoor Playground Padded Structure reference)
        for (int px = 0; px < 6; px++)
        {
            for (int pz = 0; pz < 6; pz++)
            {
                Material foamMat = ((px + pz) & 1) == 0 ? palette.PlaySlideBlue : palette.PlayDeckLime;
                CreateVisualBox($"PlayFoam_{px}_{pz}", props.transform, new Vector3(-76.5f + px * 4.6f, 0.02f, -57.5f + pz * 4.6f), new Vector3(4.4f, 0.015f, 4.4f), foamMat);
            }
        }

        // Centerpiece Climbable Multi-Level Kids Play Structure (Jungle & Indoor Playground references)
        // Mid Play Deck at y = 3.5m (16m x 16m, x:[-73..-57], z:[-54..-38]) reached by 2 opposite 4.5m ramps
        CreateBox("PlayStructure_MidDeck", geom.transform, new Vector3(-65f, EvadeMallLayout.MidSubLevelY - 0.25f, -46f), new Vector3(16f, 0.5f, 16f), palette.PlayDeckCyan, LayerGround, NavAreaWalkable);

        // Two Upper Play Bridges (y = 7.0m) linking the top of the North/South Mid->Upper ramps seamlessly to the Upper Catwalk!
        CreateBox("PlayStructure_BridgeN", geom.transform, new Vector3(-65f, EvadeMallLayout.UpperFloorY - 0.25f, -25.25f), new Vector3(7.5f, 0.5f, 6.8f), palette.PlayDeckMagenta, LayerGround, NavAreaWalkable);
        CreateBox("PlayStructure_BridgeS", geom.transform, new Vector3(-65f, EvadeMallLayout.UpperFloorY - 0.25f, -66.75f), new Vector3(7.5f, 0.5f, 6.8f), palette.PlayDeckLime, LayerGround, NavAreaWalkable);

        // Colorful Tubular Cage Framing + Overhead Crawl-Tube Visuals + Decorative Dual Blue Slides beside the ramps
        CreateVisualBox("PlayTubeTop_N", props.transform, new Vector3(-65f, 9.6f, -38.5f), new Vector3(15.2f, 1.35f, 1.35f), palette.PlayDeckYellow);
        CreateVisualBox("PlayTubeTop_S", props.transform, new Vector3(-65f, 9.6f, -53.5f), new Vector3(15.2f, 1.35f, 1.35f), palette.PlaySlideBlue);
        CreateVisualBox("PlayTubeTop_W", props.transform, new Vector3(-72.5f, 9.6f, -46f), new Vector3(1.35f, 1.35f, 15.2f), palette.PlayDeckMagenta);
        CreateVisualBox("PlayTubeTop_E", props.transform, new Vector3(-57.5f, 9.6f, -46f), new Vector3(1.35f, 1.35f, 15.2f), palette.PlayDeckLime);
        CreateVisualBox("PlayMidFrame_NW", props.transform, new Vector3(-69.5f, 5.45f, -38.5f), new Vector3(6.2f, 0.22f, 0.22f), palette.PlayDeckLime);
        CreateVisualBox("PlayMidFrame_NE", props.transform, new Vector3(-60.5f, 5.45f, -38.5f), new Vector3(6.2f, 0.22f, 0.22f), palette.PlayDeckLime);
        CreateVisualBox("PlayMidFrame_SW", props.transform, new Vector3(-69.5f, 5.45f, -53.5f), new Vector3(6.2f, 0.22f, 0.22f), palette.PlaySlideBlue);
        CreateVisualBox("PlayMidFrame_SE", props.transform, new Vector3(-60.5f, 5.45f, -53.5f), new Vector3(6.2f, 0.22f, 0.22f), palette.PlaySlideBlue);

        // Dual Open Blue Slide chutes flanking the West & East mid-ramps (visual-only, zero snag)
        GameObject slideW = CreateVisualBox("PlayBlueSlide_W", props.transform, new Vector3(-77.5f, 1.75f, -42.5f), new Vector3(9.6f, 0.35f, 1.3f), palette.PlaySlideBlue);
        slideW.transform.rotation = Quaternion.Euler(0f, 0f, 20.2f);
        GameObject slideE = CreateVisualBox("PlayBlueSlide_E", props.transform, new Vector3(-52.5f, 1.75f, -49.5f), new Vector3(9.6f, 0.35f, 1.3f), palette.PlaySlideBlue);
        slideE.transform.rotation = Quaternion.Euler(0f, 0f, -20.2f);

        // Abandoned arcade puddles & exposed dark ceiling pipes
        CreateVisualBox("ArcadePuddle_0", props.transform, new Vector3(-84f, 0.022f, -36f), new Vector3(3.2f, 0.01f, 2.4f), palette.PuddleDarkGloss);
        CreateVisualBox("ArcadeCeilingPipe_W", props.transform, new Vector3(-82f, 14.2f, -46f), new Vector3(0.35f, 0.35f, 56f), palette.PipeIndustrial);
        CreateVisualBox("ArcadeCeilingPipe_E", props.transform, new Vector3(-48f, 14.2f, -46f), new Vector3(0.35f, 0.35f, 56f), palette.PipeIndustrial);

        // 4 Brightly Colored Play-Structure Corner Support Posts (full height 0 -> 15.0m, zero standable ledges!)
        Vector2[] playPosts =
        {
            new Vector2(-72.5f, -38.5f),
            new Vector2(-57.5f, -38.5f),
            new Vector2(-72.5f, -53.5f),
            new Vector2(-57.5f, -53.5f),
        };
        for (int i = 0; i < playPosts.Length; i++)
        {
            CreateBox($"PlayStructure_Post_{i:00}", geom.transform, new Vector3(playPosts[i].x, EvadeMallLayout.ArcadeCeilingY * 0.5f, playPosts[i].y), new Vector3(0.85f, EvadeMallLayout.ArcadeCeilingY, 0.85f), screenColors[i % screenColors.Length], LayerDefault, NavAreaNotWalkable);
        }

        // Upper Arcade Catwalk railings with wide drop-off gaps overlooking the play arena
        float yU = EvadeMallLayout.UpperFloorY;
        float rh = EvadeMallLayout.RailingHeight;
        BuildRailingSegment(geom.transform, "ArcadeCatRail_NW", new Vector3(-79f, yU, -22.15f), 18f, 0.18f, rh, palette);
        BuildRailingSegment(geom.transform, "ArcadeCatRail_NE", new Vector3(-51f, yU, -22.15f), 18f, 0.18f, rh, palette);
        BuildRailingSegment(geom.transform, "ArcadeCatRail_SW", new Vector3(-79f, yU, -69.85f), 18f, 0.18f, rh, palette);
        BuildRailingSegment(geom.transform, "ArcadeCatRail_SE", new Vector3(-51f, yU, -69.85f), 18f, 0.18f, rh, palette);
        BuildRailingSegment(geom.transform, "ArcadeCatRail_W", new Vector3(-87.85f, yU, -46f), 0.18f, 34f, rh, palette);
        BuildRailingSegment(geom.transform, "ArcadeCatRail_E", new Vector3(-42.15f, yU, -46f), 0.18f, 34f, rh, palette);
    }

    private static void BuildParkingGarageZone(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject geom = new GameObject("Zone_ParkingGarage");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_ParkingGarage");
        props.transform.SetParent(propsParent, false);

        // Staggered Concrete East Decks: Deck 1B (y = 3.5m) & Deck 2B (y = 10.5m) — >= 6.0m clear headroom everywhere!
        const float slabT = 0.6f;
        CreateUpperSlab("Garage_Deck1B", geom.transform, 71f, 96f, -78f, -14f, EvadeMallLayout.MidSubLevelY - slabT * 0.5f, slabT, palette.GarageConcrete);
        CreateUpperSlab("Garage_Deck2B", geom.transform, 71f, 96f, -78f, -14f, EvadeMallLayout.GarageTopDeckY - slabT * 0.5f, slabT, palette.GarageConcrete);

        // Outer Garage Boundaries (North -> East Concourse, South -> South BOH) on Ground & Upper (West half x:[34..59])
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float wh = f == 0 ? 7.0f : 9.5f;
            BuildWallAlongXWithDoorAt(geom.transform, $"Garage_NorthWall_F{f}", -14f, 34f, 96f, 46f, fy, wh, 0.6f, 10f, 6.0f, palette.GarageConcrete, palette.GarageYellowStripe);
            BuildWallAlongXWithDoorAt(geom.transform, $"Garage_SouthWall_F{f}", -78f, 34f, 96f, 46f, fy, wh, 0.6f, 8f, 6.0f, palette.GarageConcrete, palette.GarageYellowStripe);
        }

        // Solid concrete East dividing wall between staggered East garage decks (y = 3.5, 10.5) and East BOH (y = 0, 7)
        CreateBox("Garage_EastDividerWall", geom.transform, new Vector3(96f, EvadeMallLayout.ParkingGarageCeilingY * 0.5f, -46f), new Vector3(0.6f, EvadeMallLayout.ParkingGarageCeilingY, 64f), palette.GarageConcrete, LayerDefault, NavAreaNotWalkable);

        // Brutalist Concrete Structural Columns on wide 16m grid (full height 0 -> 16.5m, with safety yellow base collars)
        float[] colXs = { 46f, 58.2f, 71.8f, 84f };
        float[] colZs = { -27f, -46f, -65f };
        for (int ix = 0; ix < colXs.Length; ix++)
        {
            for (int iz = 0; iz < colZs.Length; iz++)
            {
                float cx = colXs[ix];
                float cz = colZs[iz];
                CreateBox($"GaragePillar_{ix}_{iz}", geom.transform, new Vector3(cx, EvadeMallLayout.ParkingGarageCeilingY * 0.5f, cz), new Vector3(1.15f, EvadeMallLayout.ParkingGarageCeilingY, 1.15f), palette.PillarConcrete, LayerDefault, NavAreaNotWalkable);
                // Red & yellow painted safety column bases (Indoor Parking Marked Stalls & NN Mall Parking references)
                float bandY = cx < 65f ? 0.95f : 4.45f;
                CreateVisualBox($"GarageRedBaseLow_{ix}_{iz}", props.transform, new Vector3(cx, bandY - 0.35f, cz), new Vector3(1.20f, 0.95f, 1.20f), palette.VendorRedTrim);
                CreateVisualBox($"GarageStripeLow_{ix}_{iz}", props.transform, new Vector3(cx, bandY + 0.32f, cz), new Vector3(1.22f, 0.36f, 1.22f), palette.GarageYellowStripe);
                CreateVisualBox($"GarageRedBaseHigh_{ix}_{iz}", props.transform, new Vector3(cx, bandY + 6.65f, cz), new Vector3(1.20f, 0.95f, 1.20f), palette.VendorRedTrim);
                CreateVisualBox($"GarageStripeHigh_{ix}_{iz}", props.transform, new Vector3(cx, bandY + 7.32f, cz), new Vector3(1.22f, 0.36f, 1.22f), palette.GarageYellowStripe);
            }
        }

        // Exposed concrete ceiling beams, linear fluorescent strip fixtures, white parking stall markings & yellow wheel stops
        float[] deckYs = { 0.02f, 3.52f, 7.02f, 10.52f };
        float[] deckXs = { 46.5f, 83.5f, 46.5f, 83.5f };
        for (int d = 0; d < deckYs.Length; d++)
        {
            float dy = deckYs[d];
            float dx = deckXs[d];
            CreateVisualBox($"GarageLaneLine_{d}", props.transform, new Vector3(dx, dy, -46f), new Vector3(0.35f, 0.02f, 54f), palette.GarageYellowStripe);

            // Overhead concrete ceiling beam & linear fluorescent tube strip along each deck drive aisle
            float ceilingUnderY = d < 2 ? dy + 6.25f : EvadeMallLayout.ParkingGarageCeilingY - 0.35f;
            CreateVisualBox($"GarageBeam_{d}", props.transform, new Vector3(dx, ceilingUnderY, -46f), new Vector3(0.65f, 0.42f, 58f), palette.PillarConcrete);
            CreateVisualBox($"GarageFluorStrip_{d}", props.transform, new Vector3(dx, ceilingUnderY - 0.24f, -46f), new Vector3(0.24f, 0.08f, 48f), palette.LightFixtureEmissive);

            // Painted white parking stalls (~2.7m wide x 5.2m deep) & yellow concrete wheel stops along outer wall
            float stallX = (d % 2 == 0) ? 38.8f : 92.0f;
            float stopX = (d % 2 == 0) ? 36.2f : 94.6f;
            for (float sz = -70f; sz <= -22f; sz += 3.2f)
            {
                if (Mathf.Abs(sz - (-46f)) < 5.5f)
                {
                    continue; // Keep Food Court portal clear!
                }

                CreateVisualBox($"GarageStallLine_{d}_{sz:0}", props.transform, new Vector3(stallX, dy, sz), new Vector3(5.2f, 0.015f, 0.14f), palette.WhiteLinePaint);
                CreateVisualBox($"GarageWheelStop_{d}_{sz:0}", props.transform, new Vector3(stopX, dy + 0.08f, sz + 1.6f), new Vector3(0.22f, 0.14f, 2.0f), palette.GarageYellowStripe);
            }
        }

        // Abandoned parked cars tucked neatly into outer stalls as waist-to-head tactical cover (with anti-stand clips!)
        BuildGarageParkedCars(geom.transform, props.transform, EvadeMallLayout.GarageParkedCarsDeck1A, EvadeMallLayout.GroundFloorY, 6.2f, "D1A", palette);
        BuildGarageParkedCars(geom.transform, props.transform, EvadeMallLayout.GarageParkedCarsDeck1B, EvadeMallLayout.MidSubLevelY, 6.2f, "D1B", palette);
        BuildGarageParkedCars(geom.transform, props.transform, EvadeMallLayout.GarageParkedCarsDeck2A, EvadeMallLayout.UpperFloorY, 8.8f, "D2A", palette);
        BuildGarageParkedCars(geom.transform, props.transform, EvadeMallLayout.GarageParkedCarsDeck2B, EvadeMallLayout.GarageTopDeckY, 5.5f, "D2B", palette);
    }

    private static void BuildGarageParkedCars(
        Transform geomParent,
        Transform propsParent,
        EvadeMallRect[] cars,
        float deckY,
        float headroom,
        string tag,
        MallPalette palette)
    {
        for (int i = 0; i < cars.Length; i++)
        {
            EvadeMallRect c = cars[i];
            CreateBox($"GarageCar_{tag}_{i:00}", propsParent, new Vector3(c.CenterX, deckY + 0.62f, c.CenterZ), new Vector3(c.SizeX, 1.05f, c.SizeZ), palette.CarBodyMuted, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"GarageCarCabin_{tag}_{i:00}", propsParent, new Vector3(c.CenterX, deckY + 1.42f, c.CenterZ), new Vector3(c.SizeX * 0.56f, 0.68f, c.SizeZ * 0.86f), palette.RailingGlass);
            CreateVisualBox($"GarageCarRoof_{tag}_{i:00}", propsParent, new Vector3(c.CenterX, deckY + 1.78f, c.CenterZ), new Vector3(c.SizeX * 0.54f, 0.08f, c.SizeZ * 0.84f), palette.CarBodyMuted);
            float clipH = Mathf.Max(1.0f, headroom - 1.85f);
            CreateInvisibleBlocker($"GarageCarClip_{tag}_{i:00}", geomParent, new Vector3(c.CenterX, deckY + 1.85f + clipH * 0.5f, c.CenterZ), new Vector3(c.SizeX, clipH, c.SizeZ));
        }
    }

    private static void BuildBackOfHouseZone(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject props = new GameObject("Props_BackOfHouse");
        props.transform.SetParent(propsParent, false);
        GameObject geom = new GameObject("Zone_BackOfHouse");
        geom.transform.SetParent(geometryParent, false);

        // West Loading Dock: 4 sealed metal roll-up bay doors (positioned clear of the X=-108 Core-to-Ring passages at Z=-58, 0, 56)
        float[] bayZs = { -14f, 14f, 26f, 36f };
        for (int i = 0; i < bayZs.Length; i++)
        {
            CreateVisualBox($"LoadingBayDoor_{i:00}", props.transform, new Vector3(-107.7f, 2.4f, bayZs[i]), new Vector3(0.35f, 4.6f, 5.2f), palette.LoadingDockDoor);
            CreateVisualBox($"LoadingBayStripe_{i:00}", props.transform, new Vector3(-107.5f, 4.85f, bayZs[i]), new Vector3(0.45f, 0.35f, 5.6f), palette.GarageYellowStripe);
            CreateVisualBox($"LoadingBayJoist_{i:00}", props.transform, new Vector3(-102f, 6.15f, bayZs[i]), new Vector3(11.4f, 0.32f, 0.28f), palette.PipeIndustrial);
        }

        // Dense overhead utility pipe bundles along North, South, West & East service loops
        float[] bohPipeYs = { 5.95f, 13.15f };
        for (int f = 0; f < bohPipeYs.Length; f++)
        {
            float py = bohPipeYs[f];
            // Overhead twin utility pipes along North, South, West & East service loops
            CreateVisualBox($"BOH_PipeN_A_F{f}", props.transform, new Vector3(0f, py, 85.8f), new Vector3(208f, 0.28f, 0.28f), palette.PipeIndustrial);
            CreateVisualBox($"BOH_PipeN_B_F{f}", props.transform, new Vector3(0f, py, 86.5f), new Vector3(208f, 0.22f, 0.22f), palette.BrushedSteel);
            CreateVisualBox($"BOH_PipeS_A_F{f}", props.transform, new Vector3(0f, py, -85.8f), new Vector3(208f, 0.28f, 0.28f), palette.PipeIndustrial);
            CreateVisualBox($"BOH_PipeS_B_F{f}", props.transform, new Vector3(0f, py, -86.5f), new Vector3(208f, 0.22f, 0.22f), palette.BrushedSteel);
            CreateVisualBox($"BOH_PipeW_A_F{f}", props.transform, new Vector3(-106.2f, py, 0f), new Vector3(0.28f, 0.28f, 168f), palette.PipeIndustrial);
            CreateVisualBox($"BOH_PipeE_A_F{f}", props.transform, new Vector3(106.2f, py, 0f), new Vector3(0.28f, 0.28f, 168f), palette.PipeIndustrial);
        }

        // Stockroom crate/pallet islands with orange-and-blue warehouse shelving frames (Evade Ikea & NN Mall Stockroom references)
        Vector3[] stockPallets =
        {
            new Vector3(-78f, 0f, 83f),
            new Vector3(-30f, 0f, 83f),
            new Vector3(30f, 0f, 83f),
            new Vector3(78f, 0f, 83f),
            new Vector3(-78f, 0f, -83f),
            new Vector3(78f, 0f, -83f),
            new Vector3(102f, 0f, -46f),
            new Vector3(-102f, 0f, 46f),
        };
        for (int i = 0; i < stockPallets.Length; i++)
        {
            Vector3 p = stockPallets[i];
            CreateBox($"BOH_StockRack_{i:00}", props.transform, new Vector3(p.x, 1.1f, p.z), new Vector3(2.2f, 2.2f, 3.8f), palette.PalletWood, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"BOH_RackBeamLow_{i:00}", props.transform, new Vector3(p.x, 1.15f, p.z), new Vector3(2.28f, 0.16f, 3.92f), palette.WarehouseRackOrange);
            CreateVisualBox($"BOH_RackBeamTop_{i:00}", props.transform, new Vector3(p.x, 2.22f, p.z), new Vector3(2.28f, 0.16f, 3.92f), palette.WarehouseRackOrange);
            CreateVisualBox($"BOH_RackPostA_{i:00}", props.transform, new Vector3(p.x - 1.05f, 1.55f, p.z - 1.85f), new Vector3(0.16f, 3.1f, 0.16f), palette.WarehouseRackBlue);
            CreateVisualBox($"BOH_RackPostB_{i:00}", props.transform, new Vector3(p.x + 1.05f, 1.55f, p.z + 1.85f), new Vector3(0.16f, 3.1f, 0.16f), palette.WarehouseRackBlue);
            CreateInvisibleBlocker($"BOH_StockClip_{i:00}", geom.transform, new Vector3(p.x, 4.3f, p.z), new Vector3(2.2f, 4.2f, 3.8f));
        }

        // Wide BOH Concourse end-cap walls with 10m wide doorways connecting West/East/North Concourses into BOH ring
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float wh = f == 0 ? 6.4f : 7.0f;
            BuildWallAlongZWithDoorAt(geom.transform, $"BOH_WestConcGate_F{f}", -96f, -14f, 14f, 0f, fy, wh, 0.6f, 10f, 6.0f, palette.ServiceWall, palette.GarageYellowStripe);
            BuildWallAlongZWithDoorAt(geom.transform, $"BOH_EastConcGate_F{f}", 96f, -14f, 14f, 0f, fy, wh, 0.6f, 10f, 6.0f, palette.ServiceWall, palette.GarageYellowStripe);
            BuildWallAlongXWithDoorAt(geom.transform, $"BOH_NorthConcGate_F{f}", 78f, -34f, 34f, 0f, fy, wh, 0.6f, 10f, 6.0f, palette.ServiceWall, palette.GarageYellowStripe);
        }
    }

    private static void BuildConcourseDetails(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject geom = new GameObject("ConcourseArchitecture");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_Concourses");
        props.transform.SetParent(propsParent, false);

        // Contrasting terrazzo floor border bands (Northridge Long Concourse & Pink Column Wing references)
        CreateVisualBox("NorthConcBorderW", props.transform, new Vector3(-11.2f, 0.018f, 53f), new Vector3(0.55f, 0.015f, 48f), palette.FountainStone);
        CreateVisualBox("NorthConcBorderE", props.transform, new Vector3(11.2f, 0.018f, 53f), new Vector3(0.55f, 0.015f, 48f), palette.FountainStone);
        CreateVisualBox("WestConcBorderN", props.transform, new Vector3(-65f, 0.018f, 6.2f), new Vector3(58f, 0.015f, 0.55f), palette.FountainStone);
        CreateVisualBox("WestConcBorderS", props.transform, new Vector3(-65f, 0.018f, -6.2f), new Vector3(58f, 0.015f, 0.55f), palette.FountainStone);
        CreateVisualBox("EastConcBorderN", props.transform, new Vector3(65f, 0.018f, 6.2f), new Vector3(58f, 0.015f, 0.55f), palette.FountainStone);
        CreateVisualBox("EastConcBorderS", props.transform, new Vector3(65f, 0.018f, -6.2f), new Vector3(58f, 0.015f, 0.55f), palette.FountainStone);

        // Signature painted steel concourse column rows beneath skylights (Northridge Pink Column Wing reference)
        float[] concXs = { -84f, -72f, -46f };
        for (int i = 0; i < concXs.Length; i++)
        {
            float wx = concXs[i];
            CreateVisualBox($"WestPinkColN_{i:00}", props.transform, new Vector3(wx, 7.0f, 6.75f), new Vector3(0.62f, 14.0f, 0.62f), palette.ConcoursePinkSteel);
            CreateVisualBox($"WestPinkColS_{i:00}", props.transform, new Vector3(wx, 7.0f, -6.75f), new Vector3(0.62f, 14.0f, 0.62f), palette.ConcoursePinkSteel);
            float ex = -wx;
            CreateVisualBox($"EastSteelColN_{i:00}", props.transform, new Vector3(ex, 7.0f, 6.75f), new Vector3(0.62f, 14.0f, 0.62f), palette.BrushedSteel);
            CreateVisualBox($"EastSteelColS_{i:00}", props.transform, new Vector3(ex, 7.0f, -6.75f), new Vector3(0.62f, 14.0f, 0.62f), palette.BrushedSteel);
        }

        // Freestanding Center Concourse Kiosks leaving >= 4.5m chase lanes on BOTH sides (Canton Centre & Hickory Hollow references)
        for (int i = 0; i < EvadeMallLayout.ConcourseKiosks.Length; i++)
        {
            EvadeMallRect k = EvadeMallLayout.ConcourseKiosks[i];
            CreateBox($"ConcourseKiosk_{i:00}", props.transform, new Vector3(k.CenterX, 0.55f, k.CenterZ), new Vector3(k.SizeX, 1.1f, k.SizeZ), palette.PlanterBase, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"ConcourseKioskCounter_{i:00}", props.transform, new Vector3(k.CenterX, 1.14f, k.CenterZ), new Vector3(k.SizeX + 0.16f, 0.08f, k.SizeZ + 0.16f), palette.WallPlaster);
            CreateVisualBox($"ConcourseKioskCanopy_{i:00}", props.transform, new Vector3(k.CenterX, 3.1f, k.CenterZ), new Vector3(k.SizeX + 0.35f, 0.32f, k.SizeZ + 0.35f), palette.DarkTrim);
            CreateVisualBox($"ConcourseKioskLight_{i:00}", props.transform, new Vector3(k.CenterX, 2.90f, k.CenterZ), new Vector3(k.SizeX - 0.4f, 0.08f, k.SizeZ - 0.4f), palette.LightFixtureEmissive);
            CreateInvisibleBlocker($"ConcourseKioskClip_{i:00}", geom.transform, new Vector3(k.CenterX, 4.9f, k.CenterZ), new Vector3(k.SizeX + 0.2f, 3.8f, k.SizeZ + 0.2f));
        }
    }

    private static void BuildStorefronts(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        GameObject storesRoot = new GameObject("Storefronts");
        storesRoot.transform.SetParent(geometryParent, false);

        for (int i = 0; i < EvadeMallLayout.Storefronts.Length; i++)
        {
            EvadeMallStorefrontDef store = EvadeMallLayout.Storefronts[i];
            string safeName = store.Name.Replace(" ", "_").Replace("&", "And");
            GameObject storeGo = new GameObject($"Store_{store.FloorIndex}_{safeName}");
            storeGo.transform.SetParent(storesRoot.transform, false);

            Material accentMat = CreateOrLoadMaterial(
                $"StoreAccent_{safeName}",
                new Color(store.AccentR, store.AccentG, store.AccentB),
                smoothness: 0.45f,
                metallic: 0.1f,
                emission: new Color(store.AccentR, store.AccentG, store.AccentB) * 0.35f);

            Material neonMat = CreateOrLoadMaterial(
                $"StoreNeon_{safeName}",
                new Color(store.AccentR, store.AccentG, store.AccentB),
                smoothness: 0.7f,
                metallic: 0f,
                emission: new Color(store.AccentR, store.AccentG, store.AccentB) * 1.5f);

            float wallHeight = store.FloorIndex == 0 ? 6.4f : 7.0f;
            float doorHeight = EvadeMallLayout.MinDoorwayHeight;
            const float wallThick = 0.5f;
            EvadeMallRect b = store.Bounds;

            bool isNorthWingStore = b.MinZ >= 28f;
            if (isNorthWingStore)
            {
                bool isWestSide = b.CenterX < 0f;
                float frontWallX = isWestSide ? b.MaxX : b.MinX;
                float rearWallX = isWestSide ? b.MinX : b.MaxX;

                // Front wall facing North Concourse (7.5m door + partially rolled slatted aluminum security grate header!)
                BuildWallAlongZWithDoor(storeGo.transform, "FrontWall", frontWallX, b.MinZ, b.MaxZ, store.FloorY, wallHeight, wallThick, store.FrontDoorWidth, doorHeight, palette.WallPlaster, accentMat);
                CreateVisualBox("SecurityGrateHousing", storeGo.transform, new Vector3(frontWallX, store.FloorY + doorHeight - 0.14f, b.CenterZ), new Vector3(0.32f, 0.28f, store.FrontDoorWidth + 0.2f), palette.StoreGrateMetal);
                CreateVisualBox("SecurityGrateValance", storeGo.transform, new Vector3(frontWallX, store.FloorY + doorHeight - 0.42f, b.CenterZ), new Vector3(0.10f, 0.30f, store.FrontDoorWidth - 0.1f), palette.StoreGrateMetal);
                float signX = frontWallX + (isWestSide ? 0.32f : -0.32f);
                CreateVisualBox("NeonFascia", storeGo.transform, new Vector3(signX, store.FloorY + wallHeight - 0.32f, b.CenterZ), new Vector3(0.14f, 0.32f, b.SizeZ - 1.5f), neonMat);

                // Rear wall connecting directly into Department Store (West) or Cinema (East) with 6.5m wide doorway!
                BuildWallAlongZWithDoor(storeGo.transform, "RearWall", rearWallX, b.MinZ, b.MaxZ, store.FloorY, wallHeight, wallThick, store.RearDoorWidth, doorHeight, palette.ServiceWall, palette.DarkTrim);

                // Side wall toward middle cross-alley gets 6.5m wide side exit
                float innerSideZ = b.CenterZ > 53f ? b.MinZ : b.MaxZ;
                float outerSideZ = b.CenterZ > 53f ? b.MaxZ : b.MinZ;
                BuildWallAlongXWithDoor(storeGo.transform, "InnerSideWall", innerSideZ, b.MinX, b.MaxX, store.FloorY, wallHeight, wallThick, store.SideDoorWidth, doorHeight, palette.WallPlaster, accentMat);
                CreateBox("OuterSideWall", storeGo.transform, new Vector3(b.CenterX, store.FloorY + wallHeight * 0.5f, outerSideZ), new Vector3(b.SizeX, wallHeight, wallThick), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
            }
            else
            {
                // West / East Grand Concourse inline boutique
                bool isSouthOfCenter = b.CenterZ < 0f;
                float frontWallZ = isSouthOfCenter ? b.MaxZ : b.MinZ;

                BuildWallAlongXWithDoor(storeGo.transform, "FrontWall", frontWallZ, b.MinX, b.MaxX, store.FloorY, wallHeight, wallThick, store.FrontDoorWidth, doorHeight, palette.WallPlaster, accentMat);
                CreateVisualBox("SecurityGrateHeader", storeGo.transform, new Vector3(b.CenterX, store.FloorY + doorHeight - 0.18f, frontWallZ), new Vector3(store.FrontDoorWidth, 0.36f, 0.18f), palette.StoreGrateMetal);
                float signZ = frontWallZ + (isSouthOfCenter ? 0.32f : -0.32f);
                CreateVisualBox("NeonFascia", storeGo.transform, new Vector3(b.CenterX, store.FloorY + wallHeight - 0.32f, signZ), new Vector3(b.SizeX - 1.5f, 0.32f, 0.14f), neonMat);

                if (b.CenterX < 0f)
                {
                    // West boutiques share the zone boundary wall (which already has the 6m rear door cut at x = -78!)
                    BuildWallAlongZWithDoor(storeGo.transform, "InnerSideWall", b.MaxX, b.MinZ, b.MaxZ, store.FloorY, wallHeight, wallThick, store.SideDoorWidth, doorHeight, palette.WallPlaster, accentMat);
                    CreateBox("OuterSideWall", storeGo.transform, new Vector3(b.MinX, store.FloorY + wallHeight * 0.5f, b.CenterZ), new Vector3(wallThick, wallHeight, b.SizeZ), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
                }
                else
                {
                    // East concourse pavilions have 3 wide exits (Front, West side, East side) without penetrating Theater/Garage walls
                    BuildWallAlongZWithDoor(storeGo.transform, "WestSideWall", b.MinX, b.MinZ, b.MaxZ, store.FloorY, wallHeight, wallThick, store.RearDoorWidth, doorHeight, palette.WallPlaster, accentMat);
                    BuildWallAlongZWithDoor(storeGo.transform, "EastSideWall", b.MaxX, b.MinZ, b.MaxZ, store.FloorY, wallHeight, wallThick, store.SideDoorWidth, doorHeight, palette.WallPlaster, accentMat);
                }
            }

            // Center display island with anti-stand ceiling clip
            EvadeMallRect island = EvadeMallLayout.GetStoreIslandRect(store);
            CreateBox($"StoreIsland_{safeName}", propsParent, new Vector3(island.CenterX, store.FloorY + 0.9f, island.CenterZ), new Vector3(island.SizeX, 1.8f, island.SizeZ), palette.DarkTrim, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"StoreIslandAccent_{safeName}", propsParent, new Vector3(island.CenterX, store.FloorY + 1.83f, island.CenterZ), new Vector3(island.SizeX + 0.08f, 0.08f, island.SizeZ + 0.08f), accentMat);
        }
    }

    private static void BuildOverheadGrappleRig(Transform parent, MallPalette palette)
    {
        // Central Atrium 4 steel trusses (y = 14.9m) with anti-stand clips to 17.5m roof
        float[] atriumTrussXs = { -16f, -5.5f, 5.5f, 16f };
        for (int i = 0; i < atriumTrussXs.Length; i++)
        {
            BuildGrappleTrussZ(parent, $"AtriumTruss_{i:00}", atriumTrussXs[i], -20f, 20f, EvadeMallLayout.AtriumGrappleTrussY, EvadeMallLayout.AtriumCeilingY, palette);
        }

        // Food Court 3 steel trusses (y = 13.5m) across the open dining hall
        float[] fcTrussXs = { -12f, 0f, 12f };
        for (int i = 0; i < fcTrussXs.Length; i++)
        {
            BuildGrappleTrussZ(parent, $"FoodCourtTruss_{i:00}", fcTrussXs[i], -70f, -28f, 13.5f, EvadeMallLayout.FoodCourtVaultCeilingY, palette);
        }

        // Arcade Play Hall 3 steel trusses (y = 13.1m) above the climbable play structure
        float[] arcadeTrussXs = { -76f, -65f, -54f };
        for (int i = 0; i < arcadeTrussXs.Length; i++)
        {
            BuildGrappleTrussZ(parent, $"ArcadeTruss_{i:00}", arcadeTrussXs[i], -70f, -22f, 13.1f, EvadeMallLayout.ArcadeCeilingY, palette);
        }

        // North, West, East Concourse trusses (y = 13.5m)
        BuildGrappleTrussZ(parent, "NorthConcTruss_W", -5f, 28f, 78f, 13.5f, EvadeMallLayout.ConcourseVaultCeilingY, palette);
        BuildGrappleTrussZ(parent, "NorthConcTruss_E", 5f, 28f, 78f, 13.5f, EvadeMallLayout.ConcourseVaultCeilingY, palette);
        BuildGrappleTrussX(parent, "WestConcTruss_S", -96f, -34f, -3f, 13.5f, EvadeMallLayout.ConcourseVaultCeilingY, palette);
        BuildGrappleTrussX(parent, "WestConcTruss_N", -96f, -34f, 3f, 13.5f, EvadeMallLayout.ConcourseVaultCeilingY, palette);
        BuildGrappleTrussX(parent, "EastConcTruss_S", 34f, 96f, -3f, 13.5f, EvadeMallLayout.ConcourseVaultCeilingY, palette);
        BuildGrappleTrussX(parent, "EastConcTruss_N", 34f, 96f, 3f, 13.5f, EvadeMallLayout.ConcourseVaultCeilingY, palette);

        // 36 Glowing Layer-10 Grapple Anchor Pods with drop rods & anti-stand clips
        for (int i = 0; i < EvadeMallLayout.GrapplePods.Length; i++)
        {
            EvadeMallGrapplePodDef pod = EvadeMallLayout.GrapplePods[i];
            float rodBottom = pod.Y + 0.45f;
            float rodHeight = Mathf.Max(0.4f, pod.TrussY - rodBottom);
            CreateBox($"{pod.Name}_Rod", parent, new Vector3(pod.X, rodBottom + rodHeight * 0.5f, pod.Z), new Vector3(0.32f, rodHeight, 0.32f), palette.DarkTrim, LayerDefault, NavAreaNotWalkable);

            GameObject podGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            podGo.name = pod.Name;
            podGo.transform.SetParent(parent, false);
            podGo.transform.position = new Vector3(pod.X, pod.Y, pod.Z);
            podGo.transform.localScale = Vector3.one * 1.15f;
            podGo.layer = LayerGrapple;
            MeshRenderer mr = podGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = palette.GrapplePodEmissive;
            }

            CreateInvisibleBlocker($"{pod.Name}_AntiStand", parent, new Vector3(pod.X, pod.Y + 0.85f, pod.Z), new Vector3(1.1f, 0.9f, 1.1f));
        }
    }

    private static void BuildGrappleTrussZ(Transform parent, string name, float x, float minZ, float maxZ, float trussY, float ceilY, MallPalette palette)
    {
        float span = maxZ - minZ;
        float cz = (minZ + maxZ) * 0.5f;
        CreateBox(name, parent, new Vector3(x, trussY, cz), new Vector3(0.75f, 0.75f, span), palette.GrappleBeam, LayerGrapple, NavAreaNotWalkable);
        float clipBottom = trussY + 0.38f;
        float clipH = Mathf.Max(0.4f, ceilY - clipBottom);
        CreateInvisibleBlocker(name + "_AntiStand", parent, new Vector3(x, clipBottom + clipH * 0.5f, cz), new Vector3(0.85f, clipH, span));
    }

    private static void BuildGrappleTrussX(Transform parent, string name, float minX, float maxX, float z, float trussY, float ceilY, MallPalette palette)
    {
        float span = maxX - minX;
        float cx = (minX + maxX) * 0.5f;
        CreateBox(name, parent, new Vector3(cx, trussY, z), new Vector3(span, 0.75f, 0.75f), palette.GrappleBeam, LayerGrapple, NavAreaNotWalkable);
        float clipBottom = trussY + 0.38f;
        float clipH = Mathf.Max(0.4f, ceilY - clipBottom);
        CreateInvisibleBlocker(name + "_AntiStand", parent, new Vector3(cx, clipBottom + clipH * 0.5f, z), new Vector3(span, clipH, 0.85f));
    }

    private static void BuildZoneSignage(Transform parent, MallPalette palette, TMP_FontAsset signFont)
    {
        for (int i = 0; i < EvadeMallLayout.ZoneSigns.Length; i++)
        {
            BuildSignFromDef(parent, EvadeMallLayout.ZoneSigns[i], palette, signFont);
        }
    }

    private static void BuildSignFromDef(Transform parent, in EvadeMallSignDef s, MallPalette palette, TMP_FontAsset signFont)
    {
        GameObject signRoot = new GameObject(s.Name);
        signRoot.transform.SetParent(parent, false);
        signRoot.transform.position = new Vector3(s.X, s.Y, s.Z);
        signRoot.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

        Material accentMat = CreateOrLoadMaterial(
            $"SignAccent_{s.ZoneId}",
            new Color(s.AccentR, s.AccentG, s.AccentB),
            0.5f,
            0.1f,
            new Color(s.AccentR, s.AccentG, s.AccentB) * 0.85f);

        // Dark backing board + colored top/bottom neon accent strips (visual only, zero snag)
        CreateLocalVisualBox("Backing", signRoot.transform, Vector3.zero, new Vector3(s.Width, s.Height, 0.22f), palette.SignBackingDark);
        CreateLocalVisualBox("StripeTop", signRoot.transform, new Vector3(0f, s.Height * 0.5f + 0.08f, 0f), new Vector3(s.Width + 0.16f, 0.16f, 0.26f), accentMat);
        CreateLocalVisualBox("StripeBot", signRoot.transform, new Vector3(0f, -(s.Height * 0.5f + 0.08f), 0f), new Vector3(s.Width + 0.16f, 0.16f, 0.26f), accentMat);

        // Double-sided crisp 3D TextMeshPro lettering so signage reads from BOTH approaches
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject textGo = new GameObject(side > 0 ? "Label_Front" : "Label_Back");
            textGo.transform.SetParent(signRoot.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, side * 0.14f);
            textGo.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            if (signFont != null)
            {
                tmp.font = signFont;
            }

            tmp.text = s.Label;
            tmp.fontSize = 7.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(s.Width - 0.6f, s.Height - 0.2f);
        }
    }

    private static void BuildZoneLighting(Transform lightsParent, MallPalette palette, List<GameObject> dynamicLights)
    {
        // Subtle cool skylight wash (single shadow caster for low-end PC perf)
        GameObject dirGo = new GameObject("SkylightDirectional");
        dirGo.transform.SetParent(lightsParent, false);
        dirGo.transform.rotation = Quaternion.Euler(68f, -25f, 0f);
        Light dir = dirGo.AddComponent<Light>();
        dir.type = LightType.Directional;
        dir.color = new Color(0.84f, 0.90f, 0.98f);
        dir.intensity = 0.42f;
        dir.shadows = LightShadows.Soft;

        // Soft, wide zone-tinted fill lights (all Shadows=None, culled via LightManager at 140m).
        // Positioned slightly below ceiling slabs with wide ranges to avoid ceiling/floor glare hot spots.
        // Central Atrium (cool daylight skylight wash + ground-level fill)
        AddFixtureLight("Light_Atrium_0", lightsParent, new Vector3(-12f, 14.8f, 10f), new Color(0.84f, 0.91f, 1.0f), 12f, 68f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Atrium_1", lightsParent, new Vector3(12f, 14.8f, -10f), new Color(0.84f, 0.91f, 1.0f), 12f, 68f, palette.LightFixtureEmissive, dynamicLights);
        AddPointLight("Light_Atrium_GF_Fill", lightsParent, new Vector3(0f, 5.4f, 0f), new Color(0.88f, 0.93f, 1.0f), 10f, 58f, dynamicLights);

        // Food Court (warm golden dining glow + ground-level fill)
        AddFixtureLight("Light_FoodCourt_0", lightsParent, new Vector3(-12f, 13.2f, -45f), new Color(1.0f, 0.90f, 0.76f), 11f, 64f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_FoodCourt_1", lightsParent, new Vector3(12f, 13.2f, -60f), new Color(1.0f, 0.90f, 0.76f), 11f, 64f, palette.LightFixtureEmissive, dynamicLights);
        AddPointLight("Light_FoodCourt_GF_Fill", lightsParent, new Vector3(0f, 5.2f, -52f), new Color(1.0f, 0.92f, 0.80f), 10f, 58f, dynamicLights);

        // Department Store (warm cream retail fluorescent on both floors)
        AddFixtureLight("Light_Dept_GF_0", lightsParent, new Vector3(-76f, 5.4f, 32f), new Color(1.0f, 0.96f, 0.88f), 10f, 58f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Dept_GF_1", lightsParent, new Vector3(-52f, 5.4f, 60f), new Color(1.0f, 0.96f, 0.88f), 10f, 58f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Dept_UF_0", lightsParent, new Vector3(-76f, 12.8f, 60f), new Color(1.0f, 0.96f, 0.88f), 10f, 58f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Dept_UF_1", lightsParent, new Vector3(-52f, 12.8f, 32f), new Color(1.0f, 0.96f, 0.88f), 10f, 58f, palette.LightFixtureEmissive, dynamicLights);

        // Cinema Lobby (warm gold/crimson) + 3 readable auditorium screen glows
        AddFixtureLight("Light_CinemaLobby_GF_S", lightsParent, new Vector3(46f, 5.4f, 30f), new Color(1.0f, 0.80f, 0.58f), 11f, 58f, palette.EmergencyAmberEmissive, dynamicLights);
        AddFixtureLight("Light_CinemaLobby_GF_N", lightsParent, new Vector3(46f, 5.4f, 60f), new Color(1.0f, 0.80f, 0.58f), 11f, 58f, palette.EmergencyAmberEmissive, dynamicLights);
        AddFixtureLight("Light_CinemaLobby_UF", lightsParent, new Vector3(46f, 12.6f, 46f), new Color(1.0f, 0.80f, 0.58f), 11f, 60f, palette.EmergencyAmberEmissive, dynamicLights);
        AddPointLight("Light_CinemaScreen_T1", lightsParent, new Vector3(82f, 7.6f, 24.5f), new Color(0.72f, 0.84f, 1.0f), 12f, 56f, dynamicLights);
        AddPointLight("Light_CinemaScreen_T2", lightsParent, new Vector3(82f, 7.6f, 46.0f), new Color(0.80f, 0.72f, 1.0f), 12f, 56f, dynamicLights);
        AddPointLight("Light_CinemaScreen_T3", lightsParent, new Vector3(82f, 7.6f, 67.5f), new Color(0.68f, 0.90f, 0.98f), 12f, 56f, dynamicLights);

        // Arcade & Kids Play Zone (readable violet/cyan fill on both levels)
        AddFixtureLight("Light_Arcade_0", lightsParent, new Vector3(-76f, 13.0f, -34f), new Color(0.84f, 0.70f, 1.0f), 12f, 62f, palette.GrapplePodEmissive, dynamicLights);
        AddFixtureLight("Light_Arcade_1", lightsParent, new Vector3(-52f, 13.0f, -58f), new Color(0.64f, 0.90f, 1.0f), 12f, 62f, palette.GrapplePodEmissive, dynamicLights);
        AddPointLight("Light_Arcade_PlayMid", lightsParent, new Vector3(-65f, 5.6f, -46f), new Color(1.0f, 0.76f, 0.92f), 12f, 56f, dynamicLights);
        AddPointLight("Light_Arcade_GF_NE", lightsParent, new Vector3(-48f, 5.2f, -28f), new Color(0.76f, 0.88f, 1.0f), 10f, 52f, dynamicLights);

        // Indoor Parking Garage (even industrial fluorescent across staggered decks)
        AddFixtureLight("Light_Garage_1A_N", lightsParent, new Vector3(46f, 5.4f, -32f), new Color(0.88f, 0.95f, 0.90f), 11f, 58f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Garage_1A_S", lightsParent, new Vector3(46f, 5.4f, -60f), new Color(0.88f, 0.95f, 0.90f), 11f, 58f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Garage_1B", lightsParent, new Vector3(83f, 8.8f, -46f), new Color(0.88f, 0.95f, 0.90f), 11f, 60f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Garage_2A", lightsParent, new Vector3(46f, 14.8f, -32f), new Color(0.92f, 0.95f, 0.88f), 12f, 62f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_Garage_2B", lightsParent, new Vector3(83f, 14.8f, -60f), new Color(0.92f, 0.95f, 0.88f), 12f, 62f, palette.LightFixtureEmissive, dynamicLights);

        // Main Concourses (North, West, East)
        AddFixtureLight("Light_NorthConc_0", lightsParent, new Vector3(0f, 13.2f, 46f), new Color(0.90f, 0.96f, 1.0f), 11f, 62f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_NorthConc_1", lightsParent, new Vector3(0f, 13.2f, 68f), new Color(0.90f, 0.96f, 1.0f), 11f, 62f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_WestConc_0", lightsParent, new Vector3(-52f, 13.2f, 0f), new Color(0.90f, 0.95f, 1.0f), 11f, 62f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_WestConc_1", lightsParent, new Vector3(-80f, 13.2f, 0f), new Color(0.90f, 0.95f, 1.0f), 11f, 62f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_EastConc_0", lightsParent, new Vector3(52f, 13.2f, 0f), new Color(0.98f, 0.94f, 0.88f), 11f, 62f, palette.LightFixtureEmissive, dynamicLights);
        AddFixtureLight("Light_EastConc_1", lightsParent, new Vector3(80f, 13.2f, 0f), new Color(0.98f, 0.94f, 0.88f), 11f, 62f, palette.LightFixtureEmissive, dynamicLights);

        // Back-of-House amber service lights (spaced around perimeter on both floors)
        Vector3[] bohLights =
        {
            new Vector3(-102f, 5.2f, 46f),
            new Vector3(-102f, 5.2f, 0f),
            new Vector3(-102f, 5.2f, -46f),
            new Vector3(102f, 5.2f, 46f),
            new Vector3(102f, 5.2f, 0f),
            new Vector3(102f, 5.2f, -46f),
            new Vector3(-48f, 5.2f, 83f),
            new Vector3(48f, 5.2f, 83f),
            new Vector3(-48f, 5.2f, -83f),
            new Vector3(48f, 5.2f, -83f),
            new Vector3(-102f, 12.6f, 0f),
            new Vector3(102f, 12.6f, 0f),
            new Vector3(0f, 12.6f, 83f),
            new Vector3(0f, 12.6f, -83f),
        };
        for (int i = 0; i < bohLights.Length; i++)
        {
            AddFixtureLight($"Light_BOH_{i:00}", lightsParent, bohLights[i], new Color(1.0f, 0.78f, 0.52f), 9.5f, 58f, palette.EmergencyAmberEmissive, dynamicLights);
        }
    }

    private static void AddFixtureLight(
        string name,
        Transform parent,
        Vector3 pos,
        Color color,
        float intensity,
        float range,
        Material fixtureMat,
        List<GameObject> dynamicLights)
    {
        CreateVisualBox(name + "_Fixture", parent, pos + Vector3.up * 0.85f, new Vector3(3.4f, 0.14f, 0.65f), fixtureMat);
        AddPointLight(name, parent, pos, color, intensity, range, dynamicLights);
    }

    private readonly struct VisualBatchKey : IEquatable<VisualBatchKey>
    {
        public readonly Material Material;
        public readonly int CellX;
        public readonly int CellZ;

        public VisualBatchKey(Material material, int cellX, int cellZ)
        {
            Material = material;
            CellX = cellX;
            CellZ = cellZ;
        }

        public bool Equals(VisualBatchKey other)
        {
            return ReferenceEquals(Material, other.Material) && CellX == other.CellX && CellZ == other.CellZ;
        }

        public override bool Equals(object obj)
        {
            return obj is VisualBatchKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = Material != null ? Material.GetHashCode() : 0;
                h = (h * 397) ^ CellX;
                h = (h * 397) ^ CellZ;
                return h;
            }
        }
    }

    private static void CombineVisualMeshesByMaterial(Transform root)
    {
        const float SpatialChunkMeters = 64f;
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(includeInactive: false);
        Dictionary<VisualBatchKey, List<CombineInstance>> groups = new Dictionary<VisualBatchKey, List<CombineInstance>>();
        List<(GameObject Go, VisualBatchKey Key)> toRemove = new List<(GameObject, VisualBatchKey)>();

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable)
            {
                continue;
            }

            // Only combine purely visual decorative meshes (no colliders, no text, no lights)
            if (mf.GetComponent<Collider>() != null || mf.GetComponent<Light>() != null || mf.GetComponent<TMP_Text>() != null)
            {
                continue;
            }

            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null)
            {
                continue;
            }

            Vector3 worldPos = mf.transform.position;
            int cellX = Mathf.FloorToInt(worldPos.x / SpatialChunkMeters);
            int cellZ = Mathf.FloorToInt(worldPos.z / SpatialChunkMeters);
            VisualBatchKey key = new VisualBatchKey(mr.sharedMaterial, cellX, cellZ);
            if (!groups.TryGetValue(key, out List<CombineInstance> list))
            {
                list = new List<CombineInstance>();
                groups[key] = list;
            }

            CombineInstance ci = new CombineInstance
            {
                mesh = mf.sharedMesh,
                transform = root.worldToLocalMatrix * mf.transform.localToWorldMatrix,
            };
            list.Add(ci);
            toRemove.Add((mf.gameObject, key));
        }

        if (groups.Count == 0)
        {
            return;
        }

        GameObject batchRoot = new GameObject("CombinedVisualBatches");
        batchRoot.transform.SetParent(root, false);

        int batchIndex = 0;
        foreach (KeyValuePair<VisualBatchKey, List<CombineInstance>> kvp in groups)
        {
            if (kvp.Value.Count < 2)
            {
                continue;
            }

            Mesh combined = new Mesh
            {
                name = $"VisualBatch_{kvp.Key.Material.name}_{kvp.Key.CellX}_{kvp.Key.CellZ}_{batchIndex++}",
                indexFormat = IndexFormat.UInt32,
            };
            combined.CombineMeshes(kvp.Value.ToArray(), mergeSubMeshes: true, useMatrices: true);
            combined.RecalculateBounds();

            GameObject go = new GameObject(combined.name);
            go.transform.SetParent(batchRoot.transform, false);
            go.layer = LayerDefault;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = combined;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = kvp.Key.Material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        // Destroy original individual visual primitives that were merged into multi-mesh batches
        for (int i = 0; i < toRemove.Count; i++)
        {
            GameObject go = toRemove[i].Go;
            if (go == null)
            {
                continue;
            }

            if (groups.TryGetValue(toRemove[i].Key, out List<CombineInstance> list) && list.Count >= 2 && go.transform.childCount == 0)
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    private static void BuildSpawnPoints(
        Transform spawnsParent,
        MapBound mapBound,
        EvadeChaserSpawnPoints chaserSpawnPoints)
    {
        GameObject playerSpawnsGo = new GameObject("PlayerSpawns");
        playerSpawnsGo.transform.SetParent(spawnsParent, false);
        for (int i = 0; i < EvadeMallLayout.PlayerSpawns.Length; i++)
        {
            EvadeMallSpawnDef def = EvadeMallLayout.PlayerSpawns[i];
            GameObject sp = new GameObject(def.Name);
            sp.transform.SetParent(playerSpawnsGo.transform, false);
            sp.transform.position = new Vector3(def.X, def.Y, def.Z);
            mapBound.spawnPos.Add(sp.transform);
        }

        GameObject chaserSpawnsGo = new GameObject("ChaserSpawns");
        chaserSpawnsGo.transform.SetParent(spawnsParent, false);
        for (int i = 0; i < EvadeMallLayout.ChaserSpawns.Length; i++)
        {
            EvadeMallSpawnDef def = EvadeMallLayout.ChaserSpawns[i];
            GameObject sp = new GameObject(def.Name);
            sp.transform.SetParent(chaserSpawnsGo.transform, false);
            sp.transform.position = new Vector3(def.X, def.Y, def.Z);
            chaserSpawnPoints.chaserSpawns.Add(sp.transform);
        }

        BuildExpansionSpawnPoints(playerSpawnsGo.transform, chaserSpawnsGo.transform, mapBound, chaserSpawnPoints);

        GameObject hillsGo = new GameObject("Hills");
        hillsGo.transform.SetParent(spawnsParent, false);
        Vector3[] hillPositions =
        {
            new Vector3(0f, 0.5f, 11.0f),
            new Vector3(0f, 0.5f, -50f),
            new Vector3(-65f, 3.8f, -46f),
            new Vector3(46f, 7.5f, -46f),
        };
        for (int i = 0; i < hillPositions.Length; i++)
        {
            GameObject hill = new GameObject($"Hill_{i:00}");
            hill.transform.SetParent(hillsGo.transform, false);
            hill.transform.position = hillPositions[i];
            mapBound.hills.Add(hill.transform);
        }
    }

    private static void BuildStandardSceneSystems()
    {
        InstantiatePrefabIfFound(CanvasPrefabPath);
        InstantiatePrefabIfFound(BoxPrefabPath);

        GameObject eventGo = new GameObject("Event");
        eventGo.AddComponent<EventSystem>();
        eventGo.AddComponent<InputSystemUIInputModule>();

        GameObject postProcessGo = new GameObject("Post-process Volume");
        Volume volume = postProcessGo.AddComponent<Volume>();
        volume.isGlobal = true;
        VolumeProfile profile = CreateOrLoadMallPostProcessProfile()
            ?? AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile != null)
        {
            volume.sharedProfile = profile;
        }
    }

    private static VolumeProfile CreateOrLoadMallPostProcessProfile()
    {
        EnsureFolderExists(EvadeMallLayout.MaterialsFolderPath);
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MallVolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, MallVolumeProfilePath);
        }

        Tonemapping tone = GetOrAddVolumeComponent<Tonemapping>(profile);
        tone.active = true;
        tone.mode.Override(TonemappingMode.Neutral);

        ColorAdjustments colorAdj = GetOrAddVolumeComponent<ColorAdjustments>(profile);
        colorAdj.active = true;
        colorAdj.postExposure.Override(0.12f);
        colorAdj.contrast.Override(5f);
        colorAdj.saturation.Override(6f);

        Bloom bloom = GetOrAddVolumeComponent<Bloom>(profile);
        bloom.active = true;
        bloom.threshold.Override(1.35f);
        bloom.intensity.Override(0.14f);
        bloom.scatter.Override(0.50f);

        Vignette vignette = GetOrAddVolumeComponent<Vignette>(profile);
        vignette.active = false;
        vignette.intensity.Override(0f);

        ChromaticAberration ca = GetOrAddVolumeComponent<ChromaticAberration>(profile);
        ca.active = false;
        ca.intensity.Override(0f);

        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static T GetOrAddVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T comp) || comp == null)
        {
            comp = profile.Add<T>(true);
        }

        if (!AssetDatabase.Contains(comp))
        {
            AssetDatabase.AddObjectToAsset(comp, profile);
        }

        EditorUtility.SetDirty(comp);
        return comp;
    }

    private static void InstantiatePrefabIfFound(string assetPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab != null)
        {
            PrefabUtility.InstantiatePrefab(prefab);
        }
        else
        {
            Debug.LogWarning($"[EvadeMallSceneBuilder] Prefab not found at {assetPath}");
        }
    }

    private static void ConfigureSceneNavMeshSettings()
    {
        UnityEngine.Object navSettingsObj = NavMeshBuilder.navMeshSettingsObject;
        if (navSettingsObj == null)
        {
            return;
        }

        SerializedObject so = new SerializedObject(navSettingsObj);
        SerializedProperty buildSettings = so.FindProperty("m_BuildSettings");
        if (buildSettings != null)
        {
            SetFloatProp(buildSettings, "agentRadius", EvadeMallLayout.NavAgentRadius);
            SetFloatProp(buildSettings, "agentHeight", EvadeMallLayout.NavAgentHeight);
            SetFloatProp(buildSettings, "agentSlope", EvadeMallLayout.NavAgentSlope);
            SetFloatProp(buildSettings, "agentClimb", EvadeMallLayout.NavAgentClimb);
            // Zero ledgeDropHeight matches every working scene in Assets/Scenes and avoids
            // auto-generating thousands of cross-floor OffMeshLinks on 7m multi-level mall slabs.
            SetFloatProp(buildSettings, "ledgeDropHeight", 0f);
            SetFloatProp(buildSettings, "maxJumpAcrossDistance", 0f);
            SetFloatProp(buildSettings, "minRegionArea", NavMeshMinRegionArea);

            SerializedProperty manualCell = buildSettings.FindPropertyRelative("manualCellSize");
            if (manualCell != null)
            {
                manualCell.boolValue = true;
            }

            SetFloatProp(buildSettings, "cellSize", NavMeshCellSize);

            SerializedProperty manualTile = buildSettings.FindPropertyRelative("manualTileSize");
            if (manualTile != null)
            {
                manualTile.boolValue = true;
            }

            SerializedProperty tileSize = buildSettings.FindPropertyRelative("tileSize");
            if (tileSize != null)
            {
                tileSize.intValue = NavMeshTileSize;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private readonly struct NavMeshCoverageStats
    {
        public readonly int TriangleCount;
        public readonly float AreaF0;
        public readonly float AreaF1;
        public readonly float AreaF2;
        public readonly float ExpectedF0;
        public readonly float ExpectedF1;
        public readonly float ExpectedF2;
        public readonly int ValidSpawns;
        public readonly int TotalSpawns;

        public float TotalArea => AreaF0 + AreaF1 + AreaF2;
        public float TotalExpected => ExpectedF0 + ExpectedF1 + ExpectedF2;
        public float CoverageF0 => ExpectedF0 > 1f ? AreaF0 / ExpectedF0 : 0f;
        public float CoverageF1 => ExpectedF1 > 1f ? AreaF1 / ExpectedF1 : 0f;
        public float CoverageF2 => ExpectedF2 > 1f ? AreaF2 / ExpectedF2 : 0f;
        public float TotalCoverage => TotalExpected > 1f ? TotalArea / TotalExpected : 0f;
        public float SpawnValidRatio => TotalSpawns > 0 ? (float)ValidSpawns / TotalSpawns : 0f;

        public NavMeshCoverageStats(
            int triangleCount,
            float areaF0,
            float areaF1,
            float areaF2,
            float expectedF0,
            float expectedF1,
            float expectedF2,
            int validSpawns,
            int totalSpawns)
        {
            TriangleCount = triangleCount;
            AreaF0 = areaF0;
            AreaF1 = areaF1;
            AreaF2 = areaF2;
            ExpectedF0 = expectedF0;
            ExpectedF1 = expectedF1;
            ExpectedF2 = expectedF2;
            ValidSpawns = validSpawns;
            TotalSpawns = totalSpawns;
        }

        public bool MeetsBar()
        {
            return TotalCoverage >= 0.55f
                && CoverageF0 >= 0.55f
                && CoverageF1 >= 0.45f
                && CoverageF2 >= 0.45f
                && SpawnValidRatio >= 0.90f;
        }

        public string FormatSummary()
        {
            return $"Tris={TriangleCount}, Total={TotalArea:F0}/{TotalExpected:F0}m2 ({TotalCoverage * 100f:F1}%), "
                + $"F0={AreaF0:F0}/{ExpectedF0:F0}m2 ({CoverageF0 * 100f:F1}%), "
                + $"F1={AreaF1:F0}/{ExpectedF1:F0}m2 ({CoverageF1 * 100f:F1}%), "
                + $"F2={AreaF2:F0}/{ExpectedF2:F0}m2 ({CoverageF2 * 100f:F1}%), "
                + $"SpawnsValid={ValidSpawns}/{TotalSpawns}";
        }
    }

    public static void ReleaseFallbackNavMeshInstance()
    {
        if (_fallbackNavMeshInstance.valid)
        {
            UnityEngine.AI.NavMesh.RemoveNavMeshData(_fallbackNavMeshInstance);
            _fallbackNavMeshInstance = default;
        }
    }

    private static void BakeAndVerifyNavMesh(
        Transform mapRoot,
        MapBound mapBound,
        EvadeChaserSpawnPoints chaserSpawnPoints)
    {
        LastSnappedSpawns = new List<string>();
        LastNavMeshFallbackTriggered = false;
        LastNavMeshBakeMethod = "Legacy UnityEditor.AI.NavMeshBuilder.BuildNavMesh";

        ReleaseFallbackNavMeshInstance();
        UnityEngine.AI.NavMesh.RemoveAllNavMeshData();
        NavMeshBuilder.ClearAllNavMeshes();
        NavMeshBuilder.BuildNavMesh();

        ComputeExpectedWalkableFloorAreas(mapRoot, out float expectedF0, out float expectedF1, out float expectedF2);
        NavMeshCoverageStats legacyStats = MeasureNavMeshCoverage(mapBound, chaserSpawnPoints, expectedF0, expectedF1, expectedF2);
        Debug.Log($"[EvadeMallSceneBuilder] Legacy NavMesh bake stats: {legacyStats.FormatSummary()}");

        NavMeshCoverageStats finalStats = legacyStats;
        if (!legacyStats.MeetsBar())
        {
            Debug.LogWarning(
                $"[EvadeMallSceneBuilder] Legacy NavMesh bake fell short ({legacyStats.FormatSummary()}). "
                + "Running explicit UnityEngine.AI.NavMeshBuilder.BuildNavMeshData fallback.");

            if (BakeNavMeshDataFallback(mapRoot))
            {
                LastNavMeshFallbackTriggered = true;
                LastNavMeshBakeMethod = "Fallback UnityEngine.AI.NavMeshBuilder.BuildNavMeshData";
                finalStats = MeasureNavMeshCoverage(mapBound, chaserSpawnPoints, expectedF0, expectedF1, expectedF2);
                Debug.Log($"[EvadeMallSceneBuilder] Fallback NavMesh bake stats: {finalStats.FormatSummary()}");
            }
        }

        // Last-resort spawn snap: only moves truly disconnected or off-NavMesh spawns within their authored zone
        SnapInvalidSpawnsToNavMesh(mapBound, chaserSpawnPoints);
        finalStats = MeasureNavMeshCoverage(mapBound, chaserSpawnPoints, expectedF0, expectedF1, expectedF2);
        LastNavMeshBakeSummary = finalStats.FormatSummary();

        // Release any temporary runtime fallback handle before scene save/reopen so m_NavMeshData is never loaded twice
        ReleaseFallbackNavMeshInstance();
    }

    private static bool BakeNavMeshDataFallback(Transform mapRoot)
    {
        List<UnityEngine.AI.NavMeshBuildSource> sources = CollectNavigationStaticSources(mapRoot);
        if (sources.Count == 0)
        {
            Debug.LogError("[EvadeMallSceneBuilder] Fallback NavMesh bake found 0 NavigationStatic MeshFilter sources.");
            return false;
        }

        UnityEngine.AI.NavMeshBuildSettings settings = UnityEngine.AI.NavMesh.GetSettingsByID(0);
        settings.agentRadius = EvadeMallLayout.NavAgentRadius;
        settings.agentHeight = EvadeMallLayout.NavAgentHeight;
        settings.agentSlope = EvadeMallLayout.NavAgentSlope;
        settings.agentClimb = EvadeMallLayout.NavAgentClimb;
        settings.minRegionArea = NavMeshMinRegionArea;
        settings.overrideVoxelSize = true;
        settings.voxelSize = NavMeshCellSize;
        settings.overrideTileSize = true;
        settings.tileSize = NavMeshTileSize;

        Bounds worldBounds = new Bounds(
            new Vector3(0f, 12f, 0f),
            new Vector3(EvadeMallLayout.TotalWidthX + 20f, 36f, EvadeMallLayout.TotalDepthZ + 20f));

        UnityEngine.AI.NavMeshData data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(
            settings,
            sources,
            worldBounds,
            Vector3.zero,
            Quaternion.identity);

        if (data == null)
        {
            Debug.LogError("[EvadeMallSceneBuilder] UnityEngine.AI.NavMeshBuilder.BuildNavMeshData returned null.");
            return false;
        }

        EnsureFolderExists("Assets/Scenes/EvadeMall");
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(NavMeshAssetPath) != null)
        {
            AssetDatabase.DeleteAsset(NavMeshAssetPath);
        }

        AssetDatabase.CreateAsset(data, NavMeshAssetPath);
        AssetDatabase.SaveAssets();

        UnityEngine.AI.NavMeshData savedAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(NavMeshAssetPath);
        UnityEngine.Object navSettingsObj = NavMeshBuilder.navMeshSettingsObject;
        if (navSettingsObj != null && savedAsset != null)
        {
            SerializedObject so = new SerializedObject(navSettingsObj);
            SerializedProperty navDataProp = so.FindProperty("m_NavMeshData");
            if (navDataProp != null)
            {
                navDataProp.objectReferenceValue = savedAsset;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        ReleaseFallbackNavMeshInstance();
        UnityEngine.AI.NavMesh.RemoveAllNavMeshData();
        if (savedAsset != null)
        {
            _fallbackNavMeshInstance = UnityEngine.AI.NavMesh.AddNavMeshData(savedAsset);
        }

        Debug.Log($"[EvadeMallSceneBuilder] Fallback BuildNavMeshData succeeded from {sources.Count} sources and bound {NavMeshAssetPath}.");
        return true;
    }

    private static List<UnityEngine.AI.NavMeshBuildSource> CollectNavigationStaticSources(Transform root)
    {
        List<UnityEngine.AI.NavMeshBuildSource> sources = new List<UnityEngine.AI.NavMeshBuildSource>(2048);
        if (root == null)
        {
            return sources;
        }

        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(false);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null)
            {
                continue;
            }

            GameObject go = mf.gameObject;
            if (!go.activeInHierarchy)
            {
                continue;
            }

            if ((GameObjectUtility.GetStaticEditorFlags(go) & StaticEditorFlags.NavigationStatic) == 0)
            {
                continue;
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled)
            {
                continue;
            }

            UnityEngine.AI.NavMeshBuildSource src = new UnityEngine.AI.NavMeshBuildSource
            {
                shape = UnityEngine.AI.NavMeshBuildSourceShape.Mesh,
                sourceObject = mf.sharedMesh,
                transform = mf.transform.localToWorldMatrix,
                area = GameObjectUtility.GetNavMeshArea(go),
                component = mr,
            };
            sources.Add(src);
        }

        return sources;
    }

    public static void ComputeExpectedWalkableFloorAreas(
        Transform mapRoot,
        out float expectedF0,
        out float expectedF1,
        out float expectedF2)
    {
        expectedF0 = 0f;
        expectedF1 = 0f;
        expectedF2 = 0f;
        if (mapRoot == null)
        {
            return;
        }

        BoxCollider[] boxes = mapRoot.GetComponentsInChildren<BoxCollider>(false);
        for (int i = 0; i < boxes.Length; i++)
        {
            BoxCollider bc = boxes[i];
            if (bc == null || !bc.enabled)
            {
                continue;
            }

            GameObject go = bc.gameObject;
            if (!go.activeInHierarchy)
            {
                continue;
            }

            if ((GameObjectUtility.GetStaticEditorFlags(go) & StaticEditorFlags.NavigationStatic) == 0)
            {
                continue;
            }

            if (GameObjectUtility.GetNavMeshArea(go) != NavAreaWalkable)
            {
                continue;
            }

            Vector3 lossy = go.transform.lossyScale;
            float sizeX = Mathf.Abs(bc.size.x * lossy.x);
            float sizeY = Mathf.Abs(bc.size.y * lossy.y);
            float sizeZ = Mathf.Abs(bc.size.z * lossy.z);
            float area = sizeX * sizeZ;
            float topY = go.transform.TransformPoint(bc.center).y + sizeY * 0.5f;

            if (topY < NavMeshFloor0MaxY)
            {
                expectedF0 += area;
            }
            else if (topY < NavMeshFloor1MaxY)
            {
                expectedF1 += area;
            }
            else
            {
                expectedF2 += area;
            }
        }
    }

    public static void ComputeNavMeshFloorAreas(
        out int triangleCount,
        out float areaF0,
        out float areaF1,
        out float areaF2)
    {
        triangleCount = 0;
        areaF0 = 0f;
        areaF1 = 0f;
        areaF2 = 0f;

        UnityEngine.AI.NavMeshTriangulation tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
        if (tri.vertices == null || tri.indices == null || tri.indices.Length < 3)
        {
            return;
        }

        triangleCount = tri.indices.Length / 3;
        for (int i = 0; i < tri.indices.Length; i += 3)
        {
            Vector3 a = tri.vertices[tri.indices[i]];
            Vector3 b = tri.vertices[tri.indices[i + 1]];
            Vector3 c = tri.vertices[tri.indices[i + 2]];
            float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            float avgY = (a.y + b.y + c.y) / 3f;

            if (avgY < NavMeshFloor0MaxY)
            {
                areaF0 += area;
            }
            else if (avgY < NavMeshFloor1MaxY)
            {
                areaF1 += area;
            }
            else
            {
                areaF2 += area;
            }
        }
    }

    /// <summary>
    /// Verifies NavMesh connectivity from the central hub to a target point.
    /// First tests a single direct CalculatePath query. If Detour returns PathPartial (its 2048-node
    /// A* pool can truncate 250-400m multi-floor queries across the 400x300m 3-floor mall), verifies
    /// connectivity via a stitched chain of individually PathComplete legs through Ring Concourse
    /// floor-transition anchors. Returns false unless every leg in the chain is PathComplete.
    /// </summary>
    public static bool HasCompleteOrMultiLegPathFromHub(
        Vector3 hubPos,
        Vector3 targetNavPos,
        UnityEngine.AI.NavMeshPath scratch,
        out bool usedMultiLeg,
        out UnityEngine.AI.NavMeshPathStatus directStatus)
    {
        usedMultiLeg = false;
        scratch.ClearCorners();
        bool directOk = UnityEngine.AI.NavMesh.CalculatePath(hubPos, targetNavPos, UnityEngine.AI.NavMesh.AllAreas, scratch)
            && scratch.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
        directStatus = scratch.status;
        if (directOk)
        {
            return true;
        }

        if (directStatus != UnityEngine.AI.NavMeshPathStatus.PathPartial)
        {
            return false;
        }

        // Choose the Ring Concourse quadrant waypoints closest to the target on L1 (Y=7) and L2 (Y=14)
        Vector3[] ringAnchorsL1 =
        {
            new Vector3(0f, EvadeMallLayout.UpperFloorY, 96f),
            new Vector3(0f, EvadeMallLayout.UpperFloorY, -96f),
            new Vector3(-118f, EvadeMallLayout.UpperFloorY, 0f),
            new Vector3(118f, EvadeMallLayout.UpperFloorY, 0f),
        };
        Vector3[] ringAnchorsL2 =
        {
            new Vector3(0f, EvadeMallLayout.ThirdFloorY, 96f),
            new Vector3(0f, EvadeMallLayout.ThirdFloorY, -96f),
            new Vector3(-118f, EvadeMallLayout.ThirdFloorY, 0f),
            new Vector3(118f, EvadeMallLayout.ThirdFloorY, 0f),
        };

        int bestIdx = 0;
        float bestDistSq = float.MaxValue;
        for (int i = 0; i < ringAnchorsL1.Length; i++)
        {
            float dx = targetNavPos.x - ringAnchorsL1[i].x;
            float dz = targetNavPos.z - ringAnchorsL1[i].z;
            float d2 = dx * dx + dz * dz;
            if (d2 < bestDistSq)
            {
                bestDistSq = d2;
                bestIdx = i;
            }
        }

        // Try 2-leg path through nearest L1 Ring anchor, then 3-leg path through L1 -> L2 Ring anchors
        if (UnityEngine.AI.NavMesh.SamplePosition(ringAnchorsL1[bestIdx], out UnityEngine.AI.NavMeshHit l1Hit, 6.0f, UnityEngine.AI.NavMesh.AllAreas))
        {
            if (IsDirectLegComplete(hubPos, l1Hit.position, scratch))
            {
                if (IsDirectLegComplete(l1Hit.position, targetNavPos, scratch))
                {
                    usedMultiLeg = true;
                    return true;
                }

                if (UnityEngine.AI.NavMesh.SamplePosition(ringAnchorsL2[bestIdx], out UnityEngine.AI.NavMeshHit l2Hit, 6.0f, UnityEngine.AI.NavMesh.AllAreas)
                    && IsDirectLegComplete(l1Hit.position, l2Hit.position, scratch)
                    && IsDirectLegComplete(l2Hit.position, targetNavPos, scratch))
                {
                    usedMultiLeg = true;
                    return true;
                }
            }
        }

        // Fallback: try every Ring anchor on L1/L2 in case target is near a corner between two ring sides
        for (int i = 0; i < ringAnchorsL1.Length; i++)
        {
            if (i == bestIdx)
            {
                continue;
            }

            if (!UnityEngine.AI.NavMesh.SamplePosition(ringAnchorsL1[i], out UnityEngine.AI.NavMeshHit altL1Hit, 6.0f, UnityEngine.AI.NavMesh.AllAreas)
                || !IsDirectLegComplete(hubPos, altL1Hit.position, scratch))
            {
                continue;
            }

            if (IsDirectLegComplete(altL1Hit.position, targetNavPos, scratch))
            {
                usedMultiLeg = true;
                return true;
            }

            if (UnityEngine.AI.NavMesh.SamplePosition(ringAnchorsL2[i], out UnityEngine.AI.NavMeshHit altL2Hit, 6.0f, UnityEngine.AI.NavMesh.AllAreas)
                && IsDirectLegComplete(altL1Hit.position, altL2Hit.position, scratch)
                && IsDirectLegComplete(altL2Hit.position, targetNavPos, scratch))
            {
                usedMultiLeg = true;
                return true;
            }
        }

        return false;
    }

    private static bool IsDirectLegComplete(Vector3 from, Vector3 to, UnityEngine.AI.NavMeshPath scratch)
    {
        scratch.ClearCorners();
        return UnityEngine.AI.NavMesh.CalculatePath(from, to, UnityEngine.AI.NavMesh.AllAreas, scratch)
            && scratch.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
    }

    private static NavMeshCoverageStats MeasureNavMeshCoverage(
        MapBound mapBound,
        EvadeChaserSpawnPoints chaserSpawnPoints,
        float expectedF0,
        float expectedF1,
        float expectedF2)
    {
        ComputeNavMeshFloorAreas(out int triCount, out float areaF0, out float areaF1, out float areaF2);

        Vector3 hubQuery = new Vector3(0f, EvadeMallLayout.GroundFloorY + 0.5f, 11.0f);
        bool hubOk = UnityEngine.AI.NavMesh.SamplePosition(
            hubQuery,
            out UnityEngine.AI.NavMeshHit hubHit,
            4.0f,
            UnityEngine.AI.NavMesh.AllAreas);

        int validSpawns = 0;
        int totalSpawns = 0;
        UnityEngine.AI.NavMeshPath path = new UnityEngine.AI.NavMeshPath();

        CountValidSpawns(mapBound != null ? mapBound.spawnPos : null, hubOk, hubHit.position, path, ref validSpawns, ref totalSpawns);
        CountValidSpawns(chaserSpawnPoints != null ? chaserSpawnPoints.chaserSpawns : null, hubOk, hubHit.position, path, ref validSpawns, ref totalSpawns);

        return new NavMeshCoverageStats(
            triCount,
            areaF0,
            areaF1,
            areaF2,
            expectedF0,
            expectedF1,
            expectedF2,
            validSpawns,
            totalSpawns);
    }

    private static void CountValidSpawns(
        List<Transform> spawns,
        bool hubOk,
        Vector3 hubPos,
        UnityEngine.AI.NavMeshPath path,
        ref int validSpawns,
        ref int totalSpawns)
    {
        if (spawns == null)
        {
            return;
        }

        for (int i = 0; i < spawns.Count; i++)
        {
            totalSpawns++;
            Transform t = spawns[i];
            if (t == null)
            {
                continue;
            }

            if (!UnityEngine.AI.NavMesh.SamplePosition(t.position, out UnityEngine.AI.NavMeshHit hit, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
            {
                continue;
            }

            if (!hubOk)
            {
                continue;
            }

            if (HasCompleteOrMultiLegPathFromHub(hubPos, hit.position, path, out _, out _))
            {
                validSpawns++;
            }
        }
    }

    private static void SnapInvalidSpawnsToNavMesh(
        MapBound mapBound,
        EvadeChaserSpawnPoints chaserSpawnPoints)
    {
        Vector3 hubQuery = new Vector3(0f, EvadeMallLayout.GroundFloorY + 0.5f, 11.0f);
        if (!UnityEngine.AI.NavMesh.SamplePosition(hubQuery, out UnityEngine.AI.NavMeshHit hubHit, 4.0f, UnityEngine.AI.NavMesh.AllAreas))
        {
            return;
        }

        UnityEngine.AI.NavMeshPath path = new UnityEngine.AI.NavMeshPath();
        SnapSpawnListIfInvalid(mapBound != null ? mapBound.spawnPos : null, hubHit.position, path);
        SnapSpawnListIfInvalid(chaserSpawnPoints != null ? chaserSpawnPoints.chaserSpawns : null, hubHit.position, path);
    }

    private static void SnapSpawnListIfInvalid(
        List<Transform> spawns,
        Vector3 hubPos,
        UnityEngine.AI.NavMeshPath path)
    {
        if (spawns == null)
        {
            return;
        }

        float[] searchRadii = { 2.0f, 4.0f, 6.5f, 10.0f };
        for (int i = 0; i < spawns.Count; i++)
        {
            Transform t = spawns[i];
            if (t == null)
            {
                continue;
            }

            Vector3 original = t.position;
            EvadeMallZoneId originalZone = EvadeMallLayout.GetZoneAt(original.x, original.z);
            string failureReason = null;
            if (!UnityEngine.AI.NavMesh.SamplePosition(original, out UnityEngine.AI.NavMeshHit hit, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
            {
                failureReason = "OffNavMesh";
            }
            else if (!HasCompleteOrMultiLegPathFromHub(hubPos, hit.position, path, out _, out UnityEngine.AI.NavMeshPathStatus directStatus))
            {
                failureReason = directStatus.ToString();
            }

            if (failureReason == null)
            {
                continue;
            }

            bool snapped = false;
            for (int ri = 0; ri < searchRadii.Length && !snapped; ri++)
            {
                float radius = searchRadii[ri];
                const int angleSteps = 16;
                for (int ai = 0; ai < angleSteps; ai++)
                {
                    float rad = ai * (Mathf.PI * 2f / angleSteps);
                    Vector3 probe = new Vector3(
                        original.x + Mathf.Cos(rad) * radius,
                        original.y,
                        original.z + Mathf.Sin(rad) * radius);

                    if (EvadeMallLayout.GetZoneAt(probe.x, probe.z) != originalZone)
                    {
                        continue;
                    }

                    if (!UnityEngine.AI.NavMesh.SamplePosition(probe, out UnityEngine.AI.NavMeshHit cand, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
                    {
                        continue;
                    }

                    if (Mathf.Abs(cand.position.y - (original.y - 0.5f)) > 1.8f)
                    {
                        continue;
                    }

                    if (EvadeMallLayout.GetZoneAt(cand.position.x, cand.position.z) != originalZone)
                    {
                        continue;
                    }

                    if (!HasCompleteOrMultiLegPathFromHub(hubPos, cand.position, path, out _, out _))
                    {
                        continue;
                    }

                    Vector3 targetPos = new Vector3(cand.position.x, cand.position.y + 0.5f, cand.position.z);
                    Collider[] blockers = Physics.OverlapSphere(targetPos + Vector3.up * 0.8f, 0.45f, 1 << LayerDefault);
                    if (blockers != null && blockers.Length > 0)
                    {
                        continue;
                    }

                    t.position = targetPos;
                    LastSnappedSpawns.Add(
                        $"{t.name} ({failureReason}): ({original.x:F1}, {original.y:F1}, {original.z:F1}) -> ({targetPos.x:F1}, {targetPos.y:F1}, {targetPos.z:F1})");
                    snapped = true;
                    break;
                }
            }
        }
    }

    private static void SetFloatProp(SerializedProperty parent, string name, float value)
    {
        SerializedProperty prop = parent.FindPropertyRelative(name);
        if (prop != null)
        {
            prop.floatValue = value;
        }
    }

    private static void EnsureSceneRegisteredInBuildSettings(string scenePath)
    {
        EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
        for (int i = 0; i < current.Length; i++)
        {
            if (string.Equals(current[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
            {
                if (!current[i].enabled)
                {
                    current[i].enabled = true;
                    EditorBuildSettings.scenes = current;
                }

                return;
            }
        }

        List<EditorBuildSettingsScene> updated = new List<EditorBuildSettingsScene>(current);
        updated.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = updated.ToArray();
    }

    private static MallPalette CreateOrLoadPalette()
    {
        return new MallPalette
        {
            TileFloorGround = CreateOrLoadMaterial("TileFloorGround", new Color(0.68f, 0.66f, 0.62f), 0.24f, 0.04f),
            TileFloorUpper = CreateOrLoadMaterial("TileFloorUpper", new Color(0.64f, 0.65f, 0.68f), 0.24f, 0.04f),
            FoodCourtFloor = CreateOrLoadMaterial("FoodCourtFloor", new Color(0.76f, 0.66f, 0.54f), 0.24f, 0.03f),
            DeptStoreFloor = CreateOrLoadMaterial("DeptStoreFloor", new Color(0.82f, 0.78f, 0.72f), 0.26f, 0.03f),
            CinemaCarpet = CreateOrLoadMaterial("CinemaCarpet", new Color(0.66f, 0.40f, 0.44f), 0.08f, 0.0f),
            ArcadeCarpet = CreateOrLoadMaterial("ArcadeCarpet", new Color(0.54f, 0.50f, 0.72f), 0.12f, 0.02f),
            GarageConcrete = CreateOrLoadMaterial("GarageConcrete", new Color(0.64f, 0.65f, 0.68f), 0.14f, 0.02f),
            GarageAsphalt = CreateOrLoadMaterial("GarageAsphalt", new Color(0.54f, 0.56f, 0.60f), 0.12f, 0.02f),
            ServiceFloor = CreateOrLoadMaterial("ServiceFloor", new Color(0.58f, 0.60f, 0.63f), 0.16f, 0.02f),

            WallPlaster = CreateOrLoadMaterial("WallPlaster", new Color(0.78f, 0.76f, 0.72f), 0.14f, 0.0f),
            DeptWall = CreateOrLoadMaterial("DeptWall", new Color(0.82f, 0.76f, 0.70f), 0.16f, 0.0f),
            CinemaWall = CreateOrLoadMaterial("CinemaWall", new Color(0.56f, 0.52f, 0.58f), 0.10f, 0.02f),
            ArcadeWall = CreateOrLoadMaterial("ArcadeWall", new Color(0.56f, 0.52f, 0.74f), 0.16f, 0.04f),
            ServiceWall = CreateOrLoadMaterial("ServiceWall", new Color(0.64f, 0.66f, 0.70f), 0.12f, 0.03f),
            DarkTrim = CreateOrLoadMaterial("DarkTrim", new Color(0.44f, 0.46f, 0.50f), 0.25f, 0.25f),
            PillarConcrete = CreateOrLoadMaterial("PillarConcrete", new Color(0.66f, 0.65f, 0.64f), 0.16f, 0.02f),
            CeilingAcoustic = CreateOrLoadMaterial("CeilingAcoustic", new Color(0.62f, 0.64f, 0.68f), 0.08f, 0.0f),
            SkylightGlass = CreateOrLoadMaterial("SkylightGlass", new Color(0.42f, 0.52f, 0.64f), 0.55f, 0.10f, new Color(0.36f, 0.46f, 0.60f)),
            EscalatorTread = CreateOrLoadMaterial("EscalatorTread", new Color(0.48f, 0.50f, 0.54f), 0.24f, 0.35f),
            EscalatorTrim = CreateOrLoadMaterial("EscalatorTrim", new Color(0.95f, 0.78f, 0.12f), 0.45f, 0.1f, new Color(0.45f, 0.34f, 0.04f)),
            BrushedSteel = CreateOrLoadMaterial("BrushedSteel", new Color(0.66f, 0.69f, 0.72f), 0.72f, 0.78f),
            RailingGlass = CreateOrLoadMaterial("RailingGlass", new Color(0.42f, 0.56f, 0.64f), 0.85f, 0.15f),
            PlanterBase = CreateOrLoadMaterial("PlanterBase", new Color(0.39f, 0.35f, 0.31f), 0.22f, 0.02f),
            PlanterFoliage = CreateOrLoadMaterial("PlanterFoliage", new Color(0.19f, 0.34f, 0.21f), 0.10f, 0.0f),
            StoreGrateMetal = CreateOrLoadMaterial("StoreGrateMetal", new Color(0.32f, 0.34f, 0.38f), 0.60f, 0.80f),

            FoodCourtTable = CreateOrLoadMaterial("FoodCourtTable", new Color(0.76f, 0.44f, 0.26f), 0.35f, 0.05f),
            DeptAccentBurgundy = CreateOrLoadMaterial("DeptAccentBurgundy", new Color(0.52f, 0.18f, 0.26f), 0.30f, 0.05f),
            CinemaSeatRed = CreateOrLoadMaterial("CinemaSeatRed", new Color(0.58f, 0.12f, 0.16f), 0.15f, 0.0f),
            CinemaScreenGlow = CreateOrLoadMaterial("CinemaScreenGlow", new Color(0.78f, 0.84f, 0.96f), 0.20f, 0.0f, new Color(0.52f, 0.64f, 0.86f)),
            PlayDeckCyan = CreateOrLoadMaterial("PlayDeckCyan", new Color(0.14f, 0.78f, 0.88f), 0.40f, 0.05f, new Color(0.06f, 0.32f, 0.40f)),
            PlayDeckYellow = CreateOrLoadMaterial("PlayDeckYellow", new Color(0.95f, 0.80f, 0.16f), 0.40f, 0.05f, new Color(0.28f, 0.22f, 0.04f)),
            PlayDeckMagenta = CreateOrLoadMaterial("PlayDeckMagenta", new Color(0.90f, 0.22f, 0.68f), 0.40f, 0.05f, new Color(0.34f, 0.08f, 0.26f)),
            PlayDeckLime = CreateOrLoadMaterial("PlayDeckLime", new Color(0.32f, 0.88f, 0.28f), 0.40f, 0.05f, new Color(0.10f, 0.32f, 0.08f)),
            GarageYellowStripe = CreateOrLoadMaterial("GarageYellowStripe", new Color(0.94f, 0.76f, 0.14f), 0.35f, 0.02f, new Color(0.24f, 0.18f, 0.02f)),
            LoadingDockDoor = CreateOrLoadMaterial("LoadingDockDoor", new Color(0.42f, 0.44f, 0.46f), 0.40f, 0.65f),
            PalletWood = CreateOrLoadMaterial("PalletWood", new Color(0.54f, 0.40f, 0.26f), 0.12f, 0.0f),

            GrappleBeam = CreateOrLoadMaterial("GrappleBeam", new Color(0.86f, 0.58f, 0.12f), 0.50f, 0.55f, new Color(0.22f, 0.13f, 0.02f)),
            GrapplePodEmissive = CreateOrLoadMaterial("GrapplePodEmissive", new Color(0.15f, 0.92f, 1.0f), 0.80f, 0.20f, new Color(0.22f, 1.1f, 1.35f)),
            LightFixtureEmissive = CreateOrLoadMaterial("LightFixtureEmissive", new Color(0.92f, 0.96f, 1.0f), 0.35f, 0f, new Color(0.85f, 0.90f, 0.96f)),
            EmergencyAmberEmissive = CreateOrLoadMaterial("EmergencyAmberEmissive", new Color(1.0f, 0.74f, 0.36f), 0.35f, 0f, new Color(0.95f, 0.62f, 0.24f)),
            SignBackingDark = CreateOrLoadMaterial("SignBackingDark", new Color(0.10f, 0.11f, 0.14f), 0.30f, 0.25f),

            FountainStone = CreateOrLoadMaterial("FountainStone", new Color(0.72f, 0.68f, 0.61f), 0.26f, 0.03f),
            ConcoursePinkSteel = CreateOrLoadMaterial("ConcoursePinkSteel", new Color(0.72f, 0.42f, 0.54f), 0.50f, 0.42f),
            VendorRedTrim = CreateOrLoadMaterial("VendorRedTrim", new Color(0.84f, 0.14f, 0.16f), 0.42f, 0.06f),
            FoodCourtMuralWarm = CreateOrLoadMaterial("FoodCourtMuralWarm", new Color(0.76f, 0.56f, 0.30f), 0.18f, 0.0f),
            PuddleDarkGloss = CreateOrLoadMaterial("PuddleDarkGloss", new Color(0.08f, 0.11f, 0.14f), 0.92f, 0.25f),
            CarBodyMuted = CreateOrLoadMaterial("CarBodyMuted", new Color(0.46f, 0.42f, 0.36f), 0.35f, 0.30f),
            WarehouseRackOrange = CreateOrLoadMaterial("WarehouseRackOrange", new Color(0.90f, 0.40f, 0.12f), 0.32f, 0.25f),
            WarehouseRackBlue = CreateOrLoadMaterial("WarehouseRackBlue", new Color(0.16f, 0.34f, 0.68f), 0.32f, 0.25f),
            ExitSignRedEmissive = CreateOrLoadMaterial("ExitSignRedEmissive", new Color(0.95f, 0.12f, 0.12f), 0.20f, 0f, new Color(1.4f, 0.14f, 0.14f)),
            WhiteLinePaint = CreateOrLoadMaterial("WhiteLinePaint", new Color(0.86f, 0.86f, 0.84f), 0.18f, 0.0f),
            PlaySlideBlue = CreateOrLoadMaterial("PlaySlideBlue", new Color(0.16f, 0.44f, 0.86f), 0.55f, 0.05f),
            PipeIndustrial = CreateOrLoadMaterial("PipeIndustrial", new Color(0.38f, 0.40f, 0.42f), 0.45f, 0.65f),
        };
    }

    private static Material CreateOrLoadMaterial(
        string name,
        Color baseColor,
        float smoothness,
        float metallic,
        Color? emission = null)
    {
        string path = $"{EvadeMallLayout.MaterialsFolderPath}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", baseColor);
        }

        if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", baseColor);
        }

        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", smoothness);
        }

        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", metallic);
        }

        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void CreateUpperSlab(string name, Transform parent, float minX, float maxX, float minZ, float maxZ, float centerY, float thickness, Material mat)
    {
        CreateSubdividedSlab(name, parent, minX, maxX, minZ, maxZ, centerY, thickness, mat, LayerGround, NavAreaWalkable);
    }

    private static void BuildCeilingSlab(string name, Transform parent, float minX, float maxX, float minZ, float maxZ, float ceilingBottomY, float thickness, Material mat)
    {
        CreateSubdividedSlab(name, parent, minX, maxX, minZ, maxZ, ceilingBottomY + thickness * 0.5f, thickness, mat, LayerDefault, NavAreaNotWalkable);
    }

    private static void CreateSubdividedSlab(
        string name,
        Transform parent,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float centerY,
        float thickness,
        Material mat,
        int layer,
        int navArea)
    {
        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;
        int tilesX = Mathf.Max(1, Mathf.CeilToInt(spanX / MaxWalkableSlabSpan));
        int tilesZ = Mathf.Max(1, Mathf.CeilToInt(spanZ / MaxWalkableSlabSpan));

        if (tilesX == 1 && tilesZ == 1)
        {
            CreateBox(name, parent, new Vector3((minX + maxX) * 0.5f, centerY, (minZ + maxZ) * 0.5f), new Vector3(spanX, thickness, spanZ), mat, layer, navArea);
            return;
        }

        float stepX = spanX / tilesX;
        float stepZ = spanZ / tilesZ;
        for (int ix = 0; ix < tilesX; ix++)
        {
            float cx = minX + (ix + 0.5f) * stepX;
            for (int iz = 0; iz < tilesZ; iz++)
            {
                float cz = minZ + (iz + 0.5f) * stepZ;
                CreateBox(
                    $"{name}_{ix:00}_{iz:00}",
                    parent,
                    new Vector3(cx, centerY, cz),
                    new Vector3(stepX, thickness, stepZ),
                    mat,
                    layer,
                    navArea);
            }
        }
    }

    private static void BuildRailingSegment(Transform parent, string name, Vector3 baseCenter, float sizeX, float sizeZ, float height, MallPalette palette)
    {
        CreateBox(name, parent, new Vector3(baseCenter.x, baseCenter.y + height * 0.5f, baseCenter.z), new Vector3(sizeX, height, sizeZ), palette.RailingGlass, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox(name + "_Handrail", parent, new Vector3(baseCenter.x, baseCenter.y + height + 0.04f, baseCenter.z), new Vector3(sizeX + 0.06f, 0.08f, sizeZ + 0.06f), palette.BrushedSteel);
    }

    private static void BuildWallAlongZWithDoor(
        Transform parent, string prefix, float wallX, float minZ, float maxZ,
        float floorY, float wallHeight, float thickness, float doorWidth, float doorHeight,
        Material wallMat, Material headerMat)
    {
        BuildWallAlongZWithDoorAt(parent, prefix, wallX, minZ, maxZ, (minZ + maxZ) * 0.5f, floorY, wallHeight, thickness, doorWidth, doorHeight, wallMat, headerMat);
    }

    private static void BuildWallAlongZWithDoorAt(
        Transform parent, string prefix, float wallX, float minZ, float maxZ, float doorCenterZ,
        float floorY, float wallHeight, float thickness, float doorWidth, float doorHeight,
        Material wallMat, Material headerMat)
    {
        float halfDoor = doorWidth * 0.5f;
        float doorMinZ = doorCenterZ - halfDoor;
        float doorMaxZ = doorCenterZ + halfDoor;

        float seg1Len = doorMinZ - minZ;
        if (seg1Len > 0.1f)
        {
            CreateBox(prefix + "_SegA", parent, new Vector3(wallX, floorY + wallHeight * 0.5f, minZ + seg1Len * 0.5f), new Vector3(thickness, wallHeight, seg1Len), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        float seg2Len = maxZ - doorMaxZ;
        if (seg2Len > 0.1f)
        {
            CreateBox(prefix + "_SegB", parent, new Vector3(wallX, floorY + wallHeight * 0.5f, doorMaxZ + seg2Len * 0.5f), new Vector3(thickness, wallHeight, seg2Len), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        float headerHeight = wallHeight - doorHeight;
        if (headerHeight > 0.05f)
        {
            CreateBox(prefix + "_Header", parent, new Vector3(wallX, floorY + doorHeight + headerHeight * 0.5f, doorCenterZ), new Vector3(thickness, headerHeight, doorWidth), headerMat, LayerDefault, NavAreaNotWalkable);
        }
    }

    private static void BuildWallAlongXWithDoor(
        Transform parent, string prefix, float wallZ, float minX, float maxX,
        float floorY, float wallHeight, float thickness, float doorWidth, float doorHeight,
        Material wallMat, Material headerMat)
    {
        BuildWallAlongXWithDoorAt(parent, prefix, wallZ, minX, maxX, (minX + maxX) * 0.5f, floorY, wallHeight, thickness, doorWidth, doorHeight, wallMat, headerMat);
    }

    private static void BuildWallAlongXWithDoorAt(
        Transform parent, string prefix, float wallZ, float minX, float maxX, float doorCenterX,
        float floorY, float wallHeight, float thickness, float doorWidth, float doorHeight,
        Material wallMat, Material headerMat)
    {
        float halfDoor = doorWidth * 0.5f;
        float doorMinX = doorCenterX - halfDoor;
        float doorMaxX = doorCenterX + halfDoor;

        float seg1Len = doorMinX - minX;
        if (seg1Len > 0.1f)
        {
            CreateBox(prefix + "_SegA", parent, new Vector3(minX + seg1Len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(seg1Len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        float seg2Len = maxX - doorMaxX;
        if (seg2Len > 0.1f)
        {
            CreateBox(prefix + "_SegB", parent, new Vector3(doorMaxX + seg2Len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(seg2Len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        float headerHeight = wallHeight - doorHeight;
        if (headerHeight > 0.05f)
        {
            CreateBox(prefix + "_Header", parent, new Vector3(doorCenterX, floorY + doorHeight + headerHeight * 0.5f, wallZ), new Vector3(doorWidth, headerHeight, thickness), headerMat, LayerDefault, NavAreaNotWalkable);
        }
    }

    private static void BuildWallAlongXWithTwoDoors(
        Transform parent, string prefix, float wallZ, float minX, float maxX,
        float door1CenterX, float door1Width, float door2CenterX, float door2Width,
        float floorY, float wallHeight, float thickness, float doorHeight,
        Material wallMat, Material headerMat)
    {
        float d1Min = door1CenterX - door1Width * 0.5f;
        float d1Max = door1CenterX + door1Width * 0.5f;
        float d2Min = door2CenterX - door2Width * 0.5f;
        float d2Max = door2CenterX + door2Width * 0.5f;

        if (d1Min - minX > 0.1f)
        {
            float len = d1Min - minX;
            CreateBox(prefix + "_SegA", parent, new Vector3(minX + len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        if (d2Min - d1Max > 0.1f)
        {
            float len = d2Min - d1Max;
            CreateBox(prefix + "_SegMid", parent, new Vector3(d1Max + len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        if (maxX - d2Max > 0.1f)
        {
            float len = maxX - d2Max;
            CreateBox(prefix + "_SegB", parent, new Vector3(d2Max + len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        float headerHeight = wallHeight - doorHeight;
        if (headerHeight > 0.05f)
        {
            CreateBox(prefix + "_Header1", parent, new Vector3(door1CenterX, floorY + doorHeight + headerHeight * 0.5f, wallZ), new Vector3(door1Width, headerHeight, thickness), headerMat, LayerDefault, NavAreaNotWalkable);
            CreateBox(prefix + "_Header2", parent, new Vector3(door2CenterX, floorY + doorHeight + headerHeight * 0.5f, wallZ), new Vector3(door2Width, headerHeight, thickness), headerMat, LayerDefault, NavAreaNotWalkable);
        }
    }

    private static GameObject CreateBox(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Material material,
        int layer,
        int navMeshArea)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.layer = layer;

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        GameObjectUtility.SetStaticEditorFlags(
            go,
            StaticEditorFlags.NavigationStatic
            | StaticEditorFlags.BatchingStatic
            | StaticEditorFlags.OccluderStatic
            | StaticEditorFlags.OccludeeStatic);
        GameObjectUtility.SetNavMeshArea(go, navMeshArea);
        return go;
    }

    private static GameObject CreateVisualBox(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.layer = LayerDefault;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            UnityEngine.Object.DestroyImmediate(col);
        }

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        GameObjectUtility.SetStaticEditorFlags(
            go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    private static GameObject CreateVisualCylinder(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.layer = LayerDefault;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            UnityEngine.Object.DestroyImmediate(col);
        }

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        GameObjectUtility.SetStaticEditorFlags(
            go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    private static GameObject CreateLocalVisualBox(
        string name,
        Transform parent,
        Vector3 localPosition,
        Vector3 scale,
        Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = scale;
        go.layer = LayerDefault;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            UnityEngine.Object.DestroyImmediate(col);
        }

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        GameObjectUtility.SetStaticEditorFlags(
            go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    private static GameObject CreateInvisibleBlocker(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.layer = LayerDefault;
        BoxCollider col = go.AddComponent<BoxCollider>();
        col.size = scale;
        return go;
    }

    private static void AddPointLight(
        string name,
        Transform parent,
        Vector3 position,
        Color color,
        float intensity,
        float range,
        List<GameObject> dynamicLights)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        dynamicLights.Add(go);
    }

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath))
        {
            return;
        }

        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }
}
#endif
