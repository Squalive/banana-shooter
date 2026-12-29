#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Evade;
using Manager;
using MapEditor;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Procedural Unity Editor scene builder for the dedicated pure-indoor Evade map:
/// Abandoned Mall (Classic, 108m x 88m, Assets/Scenes/EvadeMall.unity).
/// Builds 2-story sealed architecture, URP materials, lighting, anti-cheese geometry,
/// overhead atrium grapple pods, player & nextbot spawn points, bakes NavMesh,
/// and registers the scene in EditorBuildSettings.
/// </summary>
public static class EvadeClassicMallSceneBuilder
{
    private const int LayerDefault = 0;
    private const int LayerGround = 3;
    private const int LayerGrapple = 10;

    private const int NavAreaWalkable = 0;
    private const int NavAreaNotWalkable = 1;

    private const string CanvasPrefabPath = "Assets/Prefab/Canvas.prefab";
    private const string BoxPrefabPath = "Assets/Prefab/UI/Box.prefab";
    private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

    private sealed class MallPalette
    {
        public Material TileFloorGround;
        public Material TileFloorUpper;
        public Material ServiceFloor;
        public Material WallPlaster;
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
        public Material GrappleBeam;
        public Material GrapplePodEmissive;
        public Material LightFixtureEmissive;
        public Material EmergencyAmberEmissive;
        public Material AntiStandInvisible;
    }

    [MenuItem("Tools/Evade/Build Abandoned Mall (Classic) Scene")]
    public static void BuildAndBakeScene()
    {
        EnsureFolderExists("Assets/Scenes");
        EnsureFolderExists("Assets/Materials");
        if (AssetDatabase.IsValidFolder(EvadeClassicMallLayout.MaterialsFolderPath))
        {
            AssetDatabase.DeleteAsset(EvadeClassicMallLayout.MaterialsFolderPath);
        }

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(EvadeClassicMallLayout.NavMeshAssetPath) != null)
        {
            AssetDatabase.DeleteAsset(EvadeClassicMallLayout.NavMeshAssetPath);
        }

        EnsureFolderExists(EvadeClassicMallLayout.MaterialsFolderPath);

        MallPalette palette = CreateOrLoadPalette();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ConfigureIndoorAtmosphere();

        List<GameObject> dynamicLights = new List<GameObject>();

        // 1. Standard Banana Shooter map root with MapBound, LightManager, and EvadeChaserSpawnPoints
        GameObject mapRoot = new GameObject("Map");
        GameObject layoutVersionMarker = new GameObject(EvadeClassicMallLayout.GetLayoutVersionMarker());
        layoutVersionMarker.transform.SetParent(mapRoot.transform, false);

        MapBound mapBound = mapRoot.AddComponent<MapBound>();
        mapBound.center = new Vector3(0f, 8f, 0f);
        mapBound.size = new Vector3(EvadeClassicMallLayout.TotalWidthX + 8f, 22f, EvadeClassicMallLayout.TotalDepthZ + 8f);
        mapBound.spawnPos = new List<Transform>();
        mapBound.hills = new List<Transform>();

        LightManager lightManager = mapRoot.AddComponent<LightManager>();
        lightManager.maxDistance = 75f;
        lightManager.lights = dynamicLights;

        EvadeChaserSpawnPoints chaserSpawnPoints = mapRoot.AddComponent<EvadeChaserSpawnPoints>();
        chaserSpawnPoints.chaserSpawns = new List<Transform>();

        GameObject geometryRoot = new GameObject("Geometry");
        geometryRoot.transform.SetParent(mapRoot.transform, false);

        GameObject propsRoot = new GameObject("Props");
        propsRoot.transform.SetParent(mapRoot.transform, false);

        GameObject grappleRoot = new GameObject("GrappleAnchors");
        grappleRoot.transform.SetParent(mapRoot.transform, false);

        GameObject lightsRoot = new GameObject("Lights");
        lightsRoot.transform.SetParent(mapRoot.transform, false);

        GameObject spawnsRoot = new GameObject("Spawns");
        spawnsRoot.transform.SetParent(mapRoot.transform, false);

        // 2. Sealed indoor shell: floors, outer walls, perimeter ceiling, vaulted atrium skylight
        BuildSealedShell(geometryRoot.transform, palette);

        // 3. Mezzanine walkway rim railings with wide 8m drop-off gaps + structural columns
        BuildMezzanineRailingsAndColumns(geometryRoot.transform, palette);

        // 4. Four 7m-wide smooth escalator ramps (21.25 deg slope) connecting Ground <-> Mezzanine
        BuildEscalatorRamps(geometryRoot.transform, palette);

        // 5. Central atrium food court planter/seating islands (spaced >= 8.4m)
        BuildFoodCourtIslands(propsRoot.transform, palette);

        // 6. Eight interconnected color-coded storefronts (4 Ground, 4 Upper, 3 exits each >= 6.5m)
        BuildStorefronts(geometryRoot.transform, propsRoot.transform, lightsRoot.transform, palette, dynamicLights);

        // 7. Service corridor detailing & emergency fixtures
        BuildServiceCorridorAccents(propsRoot.transform, lightsRoot.transform, palette, dynamicLights);

        // 8. Overhead atrium steel trusses & 12 Layer-10 Grapple anchor pods (with ceiling anti-stand clips)
        BuildOverheadGrappleRig(grappleRoot.transform, palette);

        // 9. Atmospheric abandoned-mall lighting (skylight wash + fluorescent/emergency point lights)
        BuildAtriumAndConcourseLighting(lightsRoot.transform, palette, dynamicLights);

        // 10. Player spawns (16), Chaser spawns (14), and KOTH hill anchors (4)
        BuildSpawnPoints(spawnsRoot.transform, mapBound, chaserSpawnPoints);

        // 11. Required Banana Shooter UI prefabs, EventSystem, and Post-Process Volume
        BuildStandardSceneSystems();

        // 12. Save scene, configure & bake NavMesh for 4.5m nextbots, then re-save
        EditorSceneManager.SaveScene(scene, EvadeClassicMallLayout.SceneAssetPath);
        ConfigureSceneNavMeshSettings();
        NavMeshBuilder.BuildNavMesh();
        EditorSceneManager.SaveScene(scene, EvadeClassicMallLayout.SceneAssetPath);

        // 13. Register EvadeMall in EditorBuildSettings if not already present
        EnsureSceneRegisteredInBuildSettings(EvadeClassicMallLayout.SceneAssetPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[EvadeClassicMallSceneBuilder] Built and baked Abandoned Mega-Mall at {EvadeClassicMallLayout.SceneAssetPath}");
    }

    public static void EnsureSceneBuiltAndRegistered(bool forceRebuild = false)
    {
        string fullScenePath = Path.GetFullPath(EvadeClassicMallLayout.SceneAssetPath);
        string fullNavMeshPath = Path.GetFullPath(EvadeClassicMallLayout.NavMeshAssetPath);
        bool isStaleVersion = File.Exists(fullScenePath)
            && !EvadeClassicMallLayout.IsSceneVersionCurrent(File.ReadAllText(fullScenePath), EvadeClassicMallLayout.LayoutVersion);
        if (forceRebuild || isStaleVersion || !File.Exists(fullScenePath) || !File.Exists(fullNavMeshPath))
        {
            BuildAndBakeScene();
        }
        else
        {
            EnsureSceneRegisteredInBuildSettings(EvadeClassicMallLayout.SceneAssetPath);
        }
    }

    private static void ConfigureIndoorAtmosphere()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.24f, 0.27f, 0.33f);
        RenderSettings.ambientEquatorColor = new Color(0.16f, 0.17f, 0.20f);
        RenderSettings.ambientGroundColor = new Color(0.09f, 0.09f, 0.10f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.08f, 0.09f, 0.12f);
        RenderSettings.fogDensity = 0.0085f;
    }

    private static void BuildSealedShell(Transform parent, MallPalette palette)
    {
        GameObject shell = new GameObject("SealedShell");
        shell.transform.SetParent(parent, false);

        float w = EvadeClassicMallLayout.TotalWidthX;
        float d = EvadeClassicMallLayout.TotalDepthZ;
        float hw = EvadeClassicMallLayout.HalfWidthX;
        float hd = EvadeClassicMallLayout.HalfDepthZ;
        float ax = EvadeClassicMallLayout.AtriumHalfX;
        float az = EvadeClassicMallLayout.AtriumHalfZ;

        // Ground floor walkable slab (top flush at y = 0.0)
        CreateBox(
            "GroundFloor_Main",
            shell.transform,
            new Vector3(0f, -0.5f, 0f),
            new Vector3(w, 1.0f, d),
            palette.TileFloorGround,
            LayerGround,
            NavAreaWalkable);

        // Subtle recessed decorative concourse floor inlays (visual only, flush / collider-free)
        CreateVisualBox(
            "AtriumFloor_CenterInlay",
            shell.transform,
            new Vector3(0f, 0.01f, 0f),
            new Vector3(ax * 2f - 4f, 0.02f, az * 2f - 4f),
            palette.TileFloorUpper);

        // Upper mezzanine walkable slabs around the 48m x 40m atrium opening (top flush at y = 7.0, thickness 0.6)
        const float slabThickness = 0.6f;
        float slabCenterY = EvadeClassicMallLayout.UpperFloorY - slabThickness * 0.5f;

        float northSouthDepth = hd - az; // 24m
        CreateBox(
            "UpperFloor_North",
            shell.transform,
            new Vector3(0f, slabCenterY, az + northSouthDepth * 0.5f),
            new Vector3(w, slabThickness, northSouthDepth),
            palette.TileFloorUpper,
            LayerGround,
            NavAreaWalkable);

        CreateBox(
            "UpperFloor_South",
            shell.transform,
            new Vector3(0f, slabCenterY, -(az + northSouthDepth * 0.5f)),
            new Vector3(w, slabThickness, northSouthDepth),
            palette.TileFloorUpper,
            LayerGround,
            NavAreaWalkable);

        float eastWestWidth = hw - ax; // 30m
        CreateBox(
            "UpperFloor_West",
            shell.transform,
            new Vector3(-(ax + eastWestWidth * 0.5f), slabCenterY, 0f),
            new Vector3(eastWestWidth, slabThickness, az * 2f),
            palette.TileFloorUpper,
            LayerGround,
            NavAreaWalkable);

        CreateBox(
            "UpperFloor_East",
            shell.transform,
            new Vector3(ax + eastWestWidth * 0.5f, slabCenterY, 0f),
            new Vector3(eastWestWidth, slabThickness, az * 2f),
            palette.TileFloorUpper,
            LayerGround,
            NavAreaWalkable);

        // Dark decorative edge trim around the mezzanine balcony lip
        CreateVisualBox("MezzanineLip_N", shell.transform, new Vector3(0f, slabCenterY, az), new Vector3(ax * 2f + 0.4f, slabThickness + 0.08f, 0.35f), palette.DarkTrim);
        CreateVisualBox("MezzanineLip_S", shell.transform, new Vector3(0f, slabCenterY, -az), new Vector3(ax * 2f + 0.4f, slabThickness + 0.08f, 0.35f), palette.DarkTrim);
        CreateVisualBox("MezzanineLip_W", shell.transform, new Vector3(-ax, slabCenterY, 0f), new Vector3(0.35f, slabThickness + 0.08f, az * 2f + 0.4f), palette.DarkTrim);
        CreateVisualBox("MezzanineLip_E", shell.transform, new Vector3(ax, slabCenterY, 0f), new Vector3(0.35f, slabThickness + 0.08f, az * 2f + 0.4f), palette.DarkTrim);

        // Sealed exterior perimeter walls (full 14m height, thickness 1.5m)
        const float wallThickness = 1.5f;
        float wallHeight = EvadeClassicMallLayout.PerimeterCeilingY + 1.0f;
        float wallCenterY = wallHeight * 0.5f - 0.5f;

        CreateBox("OuterWall_North", shell.transform, new Vector3(0f, wallCenterY, hd + wallThickness * 0.5f), new Vector3(w + wallThickness * 2f, wallHeight, wallThickness), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);
        CreateBox("OuterWall_South", shell.transform, new Vector3(0f, wallCenterY, -(hd + wallThickness * 0.5f)), new Vector3(w + wallThickness * 2f, wallHeight, wallThickness), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);
        CreateBox("OuterWall_West", shell.transform, new Vector3(-(hw + wallThickness * 0.5f), wallCenterY, 0f), new Vector3(wallThickness, wallHeight, d), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);
        CreateBox("OuterWall_East", shell.transform, new Vector3(hw + wallThickness * 0.5f, wallCenterY, 0f), new Vector3(wallThickness, wallHeight, d), palette.ServiceWall, LayerDefault, NavAreaNotWalkable);

        // Sealed perimeter ceiling around the atrium at y = 14m
        const float ceilThick = 0.8f;
        float ceilY = EvadeClassicMallLayout.PerimeterCeilingY + ceilThick * 0.5f;
        CreateBox("Ceiling_North", shell.transform, new Vector3(0f, ceilY, az + northSouthDepth * 0.5f), new Vector3(w + 2f, ceilThick, northSouthDepth + 2f), palette.CeilingAcoustic, LayerDefault, NavAreaNotWalkable);
        CreateBox("Ceiling_South", shell.transform, new Vector3(0f, ceilY, -(az + northSouthDepth * 0.5f)), new Vector3(w + 2f, ceilThick, northSouthDepth + 2f), palette.CeilingAcoustic, LayerDefault, NavAreaNotWalkable);
        CreateBox("Ceiling_West", shell.transform, new Vector3(-(ax + eastWestWidth * 0.5f), ceilY, 0f), new Vector3(eastWestWidth + 2f, ceilThick, az * 2f + 0.5f), palette.CeilingAcoustic, LayerDefault, NavAreaNotWalkable);
        CreateBox("Ceiling_East", shell.transform, new Vector3(ax + eastWestWidth * 0.5f, ceilY, 0f), new Vector3(eastWestWidth + 2f, ceilThick, az * 2f + 0.5f), palette.CeilingAcoustic, LayerDefault, NavAreaNotWalkable);

        // Atrium clerestory riser walls (y = 14m -> 16m) + sealed skylight roof at y = 16m
        float riserH = EvadeClassicMallLayout.AtriumCeilingY - EvadeClassicMallLayout.PerimeterCeilingY;
        float riserY = EvadeClassicMallLayout.PerimeterCeilingY + riserH * 0.5f;
        CreateBox("AtriumRiser_N", shell.transform, new Vector3(0f, riserY, az + 0.4f), new Vector3(ax * 2f + 1.6f, riserH, 0.8f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
        CreateBox("AtriumRiser_S", shell.transform, new Vector3(0f, riserY, -(az + 0.4f)), new Vector3(ax * 2f + 1.6f, riserH, 0.8f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
        CreateBox("AtriumRiser_W", shell.transform, new Vector3(-(ax + 0.4f), riserY, 0f), new Vector3(0.8f, riserH, az * 2f + 1.6f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
        CreateBox("AtriumRiser_E", shell.transform, new Vector3(ax + 0.4f, riserY, 0f), new Vector3(0.8f, riserH, az * 2f + 1.6f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);

        // Sealed dark overcast skylight roof (solid LayerDefault so nobody can escape above)
        CreateBox(
            "AtriumSkylightRoof",
            shell.transform,
            new Vector3(0f, EvadeClassicMallLayout.AtriumCeilingY + 0.4f, 0f),
            new Vector3(ax * 2f + 2f, 0.8f, az * 2f + 2f),
            palette.SkylightGlass,
            LayerDefault,
            NavAreaNotWalkable);

        // Skylight structural steel mullion grid
        for (float mx = -18f; mx <= 18f; mx += 12f)
        {
            CreateVisualBox($"SkylightMullion_X_{mx:0}", shell.transform, new Vector3(mx, EvadeClassicMallLayout.AtriumCeilingY - 0.15f, 0f), new Vector3(0.45f, 0.35f, az * 2f), palette.DarkTrim);
        }

        for (float mz = -12f; mz <= 12f; mz += 12f)
        {
            CreateVisualBox($"SkylightMullion_Z_{mz:0}", shell.transform, new Vector3(0f, EvadeClassicMallLayout.AtriumCeilingY - 0.15f, mz), new Vector3(ax * 2f, 0.35f, 0.45f), palette.DarkTrim);
        }
    }

    private static void BuildMezzanineRailingsAndColumns(Transform parent, MallPalette palette)
    {
        GameObject root = new GameObject("MezzanineRailingsAndColumns");
        root.transform.SetParent(parent, false);

        float ax = EvadeClassicMallLayout.AtriumHalfX;
        float az = EvadeClassicMallLayout.AtriumHalfZ;
        float y = EvadeClassicMallLayout.UpperFloorY;
        float rh = EvadeClassicMallLayout.RailingHeight;
        float gapHalf = EvadeClassicMallLayout.RailingGapWidth * 0.5f; // 4m each side => 8m center gap

        // North & South atrium rim railings: x in [-24, -4] and [4, 24] (leaving 8m drop-off gap at x in [-4, 4])
        BuildRailingSegment(root.transform, "Railing_NW", new Vector3(-14f, y, az + 0.15f), 20f, 0.18f, rh, palette);
        BuildRailingSegment(root.transform, "Railing_NE", new Vector3(14f, y, az + 0.15f), 20f, 0.18f, rh, palette);
        BuildRailingSegment(root.transform, "Railing_SW", new Vector3(-14f, y, -(az + 0.15f)), 20f, 0.18f, rh, palette);
        BuildRailingSegment(root.transform, "Railing_SE", new Vector3(14f, y, -(az + 0.15f)), 20f, 0.18f, rh, palette);

        // West & East atrium rim railings: keep escalator landings [13..20] and [-20..-13] AND center gap [-4..4] open!
        // Railings span z in [4, 13] and [-13, -4] (9m segments each)
        BuildRailingSegment(root.transform, "Railing_WN", new Vector3(-(ax + 0.15f), y, 8.5f), 0.18f, 9.0f, rh, palette);
        BuildRailingSegment(root.transform, "Railing_WS", new Vector3(-(ax + 0.15f), y, -8.5f), 0.18f, 9.0f, rh, palette);
        BuildRailingSegment(root.transform, "Railing_EN", new Vector3(ax + 0.15f, y, 8.5f), 0.18f, 9.0f, rh, palette);
        BuildRailingSegment(root.transform, "Railing_ES", new Vector3(ax + 0.15f, y, -8.5f), 0.18f, 9.0f, rh, palette);

        // 8 tall structural columns at atrium corners & mid-spans (full height 0 -> 14m, zero standable ledges)
        Vector2[] columnCoords =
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

        for (int i = 0; i < columnCoords.Length; i++)
        {
            Vector2 c = columnCoords[i];
            CreateBox(
                $"AtriumColumn_{i:00}",
                root.transform,
                new Vector3(c.x, EvadeClassicMallLayout.PerimeterCeilingY * 0.5f, c.y),
                new Vector3(1.1f, EvadeClassicMallLayout.PerimeterCeilingY, 1.1f),
                palette.PillarConcrete,
                LayerDefault,
                NavAreaNotWalkable);
        }
    }

    private static void BuildRailingSegment(Transform parent, string name, Vector3 baseCenter, float sizeX, float sizeZ, float height, MallPalette palette)
    {
        // Glass balustrade panel (LayerDefault so players cannot jump-reset on top, NotWalkable for NavMesh)
        CreateBox(
            name,
            parent,
            new Vector3(baseCenter.x, baseCenter.y + height * 0.5f, baseCenter.z),
            new Vector3(sizeX, height, sizeZ),
            palette.RailingGlass,
            LayerDefault,
            NavAreaNotWalkable);

        // Brushed chrome handrail bar along the top
        CreateVisualBox(
            name + "_Handrail",
            parent,
            new Vector3(baseCenter.x, baseCenter.y + height + 0.04f, baseCenter.z),
            new Vector3(sizeX + 0.06f, 0.08f, sizeZ + 0.06f),
            palette.BrushedSteel);
    }

    private static void BuildEscalatorRamps(Transform parent, MallPalette palette)
    {
        GameObject rampsRoot = new GameObject("EscalatorRamps");
        rampsRoot.transform.SetParent(parent, false);

        for (int i = 0; i < EvadeClassicMallLayout.EscalatorRamps.Length; i++)
        {
            EvadeClassicMallRampDef ramp = EvadeClassicMallLayout.EscalatorRamps[i];
            float dx = ramp.TopX - ramp.BottomX;
            float dy = ramp.TopY - ramp.BottomY;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            float angleDeg = Mathf.Atan2(dy, Mathf.Abs(dx)) * Mathf.Rad2Deg;
            float signedAngleZ = dx > 0f ? angleDeg : -angleDeg;

            // Offset perpendicular to ramp surface by -thickness/2 so the TOP walkable surface
            // joins y = 0 at BottomX and y = 7 at TopX seamlessly!
            const float thickness = 0.55f;
            Vector3 dir = new Vector3(dx, dy, 0f).normalized;
            Vector3 upNormal = new Vector3(-dir.y * Mathf.Sign(dx), Mathf.Abs(dir.x), 0f).normalized;

            Vector3 midTop = new Vector3(
                (ramp.BottomX + ramp.TopX) * 0.5f,
                (ramp.BottomY + ramp.TopY) * 0.5f,
                ramp.CenterZ);
            Vector3 center = midTop - upNormal * (thickness * 0.5f);

            GameObject rampGo = CreateBox(
                ramp.Name,
                rampsRoot.transform,
                center,
                new Vector3(length + 0.6f, thickness, ramp.WidthZ),
                palette.EscalatorTread,
                LayerGround,
                NavAreaWalkable);
            rampGo.transform.rotation = Quaternion.Euler(0f, 0f, signedAngleZ);

            // Side balustrades & yellow safety trim strips along both edges of the 7m-wide escalator
            float halfW = ramp.WidthZ * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float railZ = ramp.CenterZ + side * (halfW + 0.14f);
                Vector3 railCenter = new Vector3(midTop.x, midTop.y, railZ) + upNormal * 0.48f;
                GameObject rail = CreateBox(
                    $"{ramp.Name}_Rail_{(side > 0 ? "N" : "S")}",
                    rampsRoot.transform,
                    railCenter,
                    new Vector3(length + 0.3f, 0.96f, 0.24f),
                    palette.BrushedSteel,
                    LayerDefault,
                    NavAreaNotWalkable);
                rail.transform.rotation = Quaternion.Euler(0f, 0f, signedAngleZ);

                Vector3 trimCenter = new Vector3(midTop.x, midTop.y, ramp.CenterZ + side * (halfW - 0.12f)) + upNormal * 0.02f;
                GameObject trim = CreateVisualBox(
                    $"{ramp.Name}_Trim_{(side > 0 ? "N" : "S")}",
                    rampsRoot.transform,
                    trimCenter,
                    new Vector3(length, 0.04f, 0.18f),
                    palette.EscalatorTrim);
                trim.transform.rotation = Quaternion.Euler(0f, 0f, signedAngleZ);
            }
        }
    }

    private static void BuildFoodCourtIslands(Transform parent, MallPalette palette)
    {
        GameObject fcRoot = new GameObject("FoodCourtIslands");
        fcRoot.transform.SetParent(parent, false);

        for (int i = 0; i < EvadeClassicMallLayout.FoodCourtIslands.Length; i++)
        {
            EvadeClassicMallRect rect = EvadeClassicMallLayout.FoodCourtIslands[i];
            float cx = rect.CenterX;
            float cz = rect.CenterZ;

            // Low terrazzo planter base (1.05m high, LayerDefault so no ground jump, easy for bots to climb over)
            CreateBox(
                $"FoodCourtPlanter_{i:00}",
                fcRoot.transform,
                new Vector3(cx, 0.525f, cz),
                new Vector3(rect.SizeX, 1.05f, rect.SizeZ),
                palette.PlanterBase,
                LayerDefault,
                NavAreaNotWalkable);

            // Stylized muted indoor foliage block inside the planter
            CreateBox(
                $"FoodCourtFoliage_{i:00}",
                fcRoot.transform,
                new Vector3(cx, 1.35f, cz),
                new Vector3(rect.SizeX * 0.72f, 0.65f, rect.SizeZ * 0.72f),
                palette.PlanterFoliage,
                LayerDefault,
                NavAreaNotWalkable);
        }
    }

    private static void BuildStorefronts(
        Transform geometryParent,
        Transform propsParent,
        Transform lightsParent,
        MallPalette palette,
        List<GameObject> dynamicLights)
    {
        GameObject storesRoot = new GameObject("Storefronts");
        storesRoot.transform.SetParent(geometryParent, false);

        for (int i = 0; i < EvadeClassicMallLayout.Storefronts.Length; i++)
        {
            EvadeClassicMallStorefrontDef store = EvadeClassicMallLayout.Storefronts[i];
            string safeName = store.Name.Replace(" ", "_");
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
                emission: new Color(store.AccentR, store.AccentG, store.AccentB) * 1.6f);

            float wallHeight = store.FloorIndex == 0 ? 6.4f : 7.0f;
            float doorHeight = EvadeClassicMallLayout.MinDoorwayHeight; // 6.0m clear height for 4.5m nextbots
            const float wallThick = 0.5f;

            EvadeClassicMallRect b = store.Bounds;
            bool isWestSide = b.CenterX < 0f;
            float frontWallX = isWestSide ? b.MaxX : b.MinX;
            float rearWallX = isWestSide ? b.MinX : b.MaxX;

            // 1. Front concourse wall (along Z) with 7.5m wide doorway
            BuildWallAlongZWithDoor(
                storeGo.transform,
                "FrontWall",
                frontWallX,
                b.MinZ,
                b.MaxZ,
                store.FloorY,
                wallHeight,
                wallThick,
                store.FrontDoorWidth,
                doorHeight,
                palette.WallPlaster,
                accentMat);

            // Glowing neon fascia bar above the front entrance facing the atrium concourse
            float signX = frontWallX + (isWestSide ? 0.32f : -0.32f);
            CreateVisualBox(
                "NeonFascia",
                storeGo.transform,
                new Vector3(signX, store.FloorY + wallHeight - 0.32f, b.CenterZ),
                new Vector3(0.14f, 0.32f, b.SizeZ - 1.5f),
                neonMat);

            // 2. Rear service-corridor wall (along Z) with 6.5m wide doorway into the service corridor ring
            BuildWallAlongZWithDoor(
                storeGo.transform,
                "RearWall",
                rearWallX,
                b.MinZ,
                b.MaxZ,
                store.FloorY,
                wallHeight,
                wallThick,
                store.RearDoorWidth,
                doorHeight,
                palette.ServiceWall,
                palette.DarkTrim);

            // 3. Side walls (along X): the wall closer to z = 0 gets a 6.5m wide side exit;
            //    the outer wall (z = ±26) is solid framing the North/South cross-corridors.
            float innerSideZ = b.CenterZ > 0f ? b.MinZ : b.MaxZ;
            float outerSideZ = b.CenterZ > 0f ? b.MaxZ : b.MinZ;

            BuildWallAlongXWithDoor(
                storeGo.transform,
                "InnerSideWall",
                innerSideZ,
                b.MinX,
                b.MaxX,
                store.FloorY,
                wallHeight,
                wallThick,
                store.SideDoorWidth,
                doorHeight,
                palette.WallPlaster,
                accentMat);

            CreateBox(
                "OuterSideWall",
                storeGo.transform,
                new Vector3(b.CenterX, store.FloorY + wallHeight * 0.5f, outerSideZ),
                new Vector3(b.SizeX, wallHeight, wallThick),
                palette.WallPlaster,
                LayerDefault,
                NavAreaNotWalkable);

            // 4. Compact center display counter/island (1.8m tall, wide >= 6m loopable aisle around it)
            EvadeClassicMallRect island = EvadeClassicMallLayout.GetStoreIslandRect(store);
            CreateBox(
                $"StoreIsland_{safeName}",
                propsParent,
                new Vector3(island.CenterX, store.FloorY + 0.9f, island.CenterZ),
                new Vector3(island.SizeX, 1.8f, island.SizeZ),
                palette.DarkTrim,
                LayerDefault,
                NavAreaNotWalkable);

            CreateVisualBox(
                $"StoreIslandAccent_{safeName}",
                propsParent,
                new Vector3(island.CenterX, store.FloorY + 1.83f, island.CenterZ),
                new Vector3(island.SizeX + 0.08f, 0.08f, island.SizeZ + 0.08f),
                accentMat);

            // 5. Interior store overhead point light (tinted slightly toward store accent for landmark readability)
            Color storeLightColor = Color.Lerp(new Color(0.92f, 0.95f, 1.0f), new Color(store.AccentR, store.AccentG, store.AccentB), 0.35f);
            AddPointLight(
                $"StoreLight_{store.FloorIndex}_{safeName}",
                lightsParent,
                new Vector3(b.CenterX, store.FloorY + wallHeight - 0.8f, b.CenterZ),
                storeLightColor,
                intensity: 2.4f,
                range: 24f,
                dynamicLights);
        }
    }

    private static void BuildWallAlongZWithDoor(
        Transform parent,
        string prefix,
        float wallX,
        float minZ,
        float maxZ,
        float floorY,
        float wallHeight,
        float thickness,
        float doorWidth,
        float doorHeight,
        Material wallMat,
        Material headerMat)
    {
        float centerZ = (minZ + maxZ) * 0.5f;
        float halfDoor = doorWidth * 0.5f;
        float doorMinZ = centerZ - halfDoor;
        float doorMaxZ = centerZ + halfDoor;

        float seg1Len = doorMinZ - minZ;
        if (seg1Len > 0.1f)
        {
            CreateBox(
                prefix + "_SegA",
                parent,
                new Vector3(wallX, floorY + wallHeight * 0.5f, minZ + seg1Len * 0.5f),
                new Vector3(thickness, wallHeight, seg1Len),
                wallMat,
                LayerDefault,
                NavAreaNotWalkable);
        }

        float seg2Len = maxZ - doorMaxZ;
        if (seg2Len > 0.1f)
        {
            CreateBox(
                prefix + "_SegB",
                parent,
                new Vector3(wallX, floorY + wallHeight * 0.5f, doorMaxZ + seg2Len * 0.5f),
                new Vector3(thickness, wallHeight, seg2Len),
                wallMat,
                LayerDefault,
                NavAreaNotWalkable);
        }

        float headerHeight = wallHeight - doorHeight;
        if (headerHeight > 0.05f)
        {
            CreateBox(
                prefix + "_Header",
                parent,
                new Vector3(wallX, floorY + doorHeight + headerHeight * 0.5f, centerZ),
                new Vector3(thickness, headerHeight, doorWidth),
                headerMat,
                LayerDefault,
                NavAreaNotWalkable);
        }
    }

    private static void BuildWallAlongXWithDoor(
        Transform parent,
        string prefix,
        float wallZ,
        float minX,
        float maxX,
        float floorY,
        float wallHeight,
        float thickness,
        float doorWidth,
        float doorHeight,
        Material wallMat,
        Material headerMat)
    {
        float centerX = (minX + maxX) * 0.5f;
        float halfDoor = doorWidth * 0.5f;
        float doorMinX = centerX - halfDoor;
        float doorMaxX = centerX + halfDoor;

        float seg1Len = doorMinX - minX;
        if (seg1Len > 0.1f)
        {
            CreateBox(
                prefix + "_SegA",
                parent,
                new Vector3(minX + seg1Len * 0.5f, floorY + wallHeight * 0.5f, wallZ),
                new Vector3(seg1Len, wallHeight, thickness),
                wallMat,
                LayerDefault,
                NavAreaNotWalkable);
        }

        float seg2Len = maxX - doorMaxX;
        if (seg2Len > 0.1f)
        {
            CreateBox(
                prefix + "_SegB",
                parent,
                new Vector3(doorMaxX + seg2Len * 0.5f, floorY + wallHeight * 0.5f, wallZ),
                new Vector3(seg2Len, wallHeight, thickness),
                wallMat,
                LayerDefault,
                NavAreaNotWalkable);
        }

        float headerHeight = wallHeight - doorHeight;
        if (headerHeight > 0.05f)
        {
            CreateBox(
                prefix + "_Header",
                parent,
                new Vector3(centerX, floorY + doorHeight + headerHeight * 0.5f, wallZ),
                new Vector3(doorWidth, headerHeight, thickness),
                headerMat,
                LayerDefault,
                NavAreaNotWalkable);
        }
    }

    private static void BuildServiceCorridorAccents(
        Transform propsParent,
        Transform lightsParent,
        MallPalette palette,
        List<GameObject> dynamicLights)
    {
        GameObject serviceRoot = new GameObject("ServiceCorridors");
        serviceRoot.transform.SetParent(propsParent, false);

        // Industrial amber emergency light strips & dim sodium lights in the 8m perimeter service ring on both floors
        float[] floorYs = { EvadeClassicMallLayout.GroundFloorY, EvadeClassicMallLayout.UpperFloorY };
        Vector2[] serviceLightCoords =
        {
            new Vector2(-50f, 36f),
            new Vector2(50f, 36f),
            new Vector2(-50f, -36f),
            new Vector2(50f, -36f),
            new Vector2(0f, 40f),
            new Vector2(0f, -40f),
            new Vector2(-50f, 0f),
            new Vector2(50f, 0f),
        };

        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float ceilingY = f == 0 ? 6.2f : 13.7f;
            for (int i = 0; i < serviceLightCoords.Length; i++)
            {
                Vector2 pt = serviceLightCoords[i];
                CreateVisualBox(
                    $"EmergencyFixture_F{f}_{i:00}",
                    serviceRoot.transform,
                    new Vector3(pt.x, ceilingY, pt.y),
                    new Vector3(2.2f, 0.14f, 0.45f),
                    palette.EmergencyAmberEmissive);

                AddPointLight(
                    $"ServiceLight_F{f}_{i:00}",
                    lightsParent,
                    new Vector3(pt.x, ceilingY - 0.5f, pt.y),
                    new Color(1.0f, 0.68f, 0.34f),
                    intensity: 1.9f,
                    range: 24f,
                    dynamicLights);
            }
        }
    }

    private static void BuildOverheadGrappleRig(Transform parent, MallPalette palette)
    {
        // Four longitudinal steel trusses spanning the central atrium at y = 13.4m (Layer 10 Grapple)
        float[] trussXs = { -16f, -5.5f, 5.5f, 16f };
        float trussSpanZ = EvadeClassicMallLayout.AtriumHalfZ * 2f;

        for (int i = 0; i < trussXs.Length; i++)
        {
            float tx = trussXs[i];
            CreateBox(
                $"AtriumGrappleTruss_{i:00}",
                parent,
                new Vector3(tx, EvadeClassicMallLayout.GrappleTrussY, 0f),
                new Vector3(0.75f, 0.75f, trussSpanZ),
                palette.GrappleBeam,
                LayerGrapple,
                NavAreaNotWalkable);

            // Invisible solid anti-stand ceiling clip from truss top up to the 16m roof
            // so players can swing from the beam without ever landing/camping on top of it!
            float clipBottom = EvadeClassicMallLayout.GrappleTrussY + 0.38f;
            float clipHeight = EvadeClassicMallLayout.AtriumCeilingY - clipBottom;
            CreateInvisibleBlocker(
                $"AtriumTrussAntiStand_{i:00}",
                parent,
                new Vector3(tx, clipBottom + clipHeight * 0.5f, 0f),
                new Vector3(0.85f, clipHeight, trussSpanZ),
                palette.AntiStandInvisible);
        }

        // Twelve glowing suspended grapple anchor pods (Layer 10 Grapple) hanging below the trusses at y = 12.1m
        for (int i = 0; i < EvadeClassicMallLayout.GrapplePods.Length; i++)
        {
            var pod = EvadeClassicMallLayout.GrapplePods[i];

            // Vertical steel drop rod connecting pod to truss (LayerDefault, no standable ledge)
            float rodBottom = pod.Y + 0.45f;
            float rodHeight = EvadeClassicMallLayout.GrappleTrussY - rodBottom;
            CreateBox(
                $"GrapplePodRod_{i:00}",
                parent,
                new Vector3(pod.X, rodBottom + rodHeight * 0.5f, pod.Z),
                new Vector3(0.32f, rodHeight, 0.32f),
                palette.DarkTrim,
                LayerDefault,
                NavAreaNotWalkable);

            // High-visibility cyan/gold grapple target pod on Layer 10 (Grapple)
            GameObject podGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            podGo.name = $"GrappleAnchorPod_{i:00}";
            podGo.transform.SetParent(parent, false);
            podGo.transform.position = new Vector3(pod.X, pod.Y, pod.Z);
            podGo.transform.localScale = Vector3.one * 1.15f;
            podGo.layer = LayerGrapple;
            MeshRenderer mr = podGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = palette.GrapplePodEmissive;
            }

            // Anti-stand clip directly above the sphere up to the truss
            CreateInvisibleBlocker(
                $"GrapplePodAntiStand_{i:00}",
                parent,
                new Vector3(pod.X, pod.Y + 0.85f, pod.Z),
                new Vector3(1.1f, 0.9f, 1.1f),
                palette.AntiStandInvisible);
        }
    }

    private static void BuildAtriumAndConcourseLighting(
        Transform lightsParent,
        MallPalette palette,
        List<GameObject> dynamicLights)
    {
        // Subtle cool overcast skylight directional fill
        GameObject dirLightGo = new GameObject("AtriumSkylightDirectional");
        dirLightGo.transform.SetParent(lightsParent, false);
        dirLightGo.transform.rotation = Quaternion.Euler(68f, -25f, 0f);
        Light dirLight = dirLightGo.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(0.62f, 0.72f, 0.88f);
        dirLight.intensity = 0.38f;
        dirLight.shadows = LightShadows.Soft;

        // 4 main atrium skylight shafts
        Vector3[] atriumLights =
        {
            new Vector3(-12f, 14.2f, 9f),
            new Vector3(12f, 14.2f, 9f),
            new Vector3(-12f, 14.2f, -9f),
            new Vector3(12f, 14.2f, -9f),
        };
        for (int i = 0; i < atriumLights.Length; i++)
        {
            AddPointLight(
                $"AtriumSkylightPoint_{i:00}",
                lightsParent,
                atriumLights[i],
                new Color(0.75f, 0.85f, 1.0f),
                intensity: 3.6f,
                range: 36f,
                dynamicLights);
        }

        // Concourse fluorescent fixtures on both Ground (under mezzanine soffit) and Upper mezzanine
        Vector2[] concourseCoords =
        {
            new Vector2(0f, 24f),
            new Vector2(0f, -24f),
            new Vector2(-28f, 0f),
            new Vector2(28f, 0f),
            new Vector2(-28f, 24f),
            new Vector2(28f, 24f),
            new Vector2(-28f, -24f),
            new Vector2(28f, -24f),
        };

        for (int i = 0; i < concourseCoords.Length; i++)
        {
            Vector2 c = concourseCoords[i];
            CreateVisualBox($"ConcourseFixture_GF_{i:00}", lightsParent, new Vector3(c.x, 6.28f, c.y), new Vector3(3.2f, 0.14f, 0.6f), palette.LightFixtureEmissive);
            AddPointLight($"ConcourseLight_GF_{i:00}", lightsParent, new Vector3(c.x, 5.7f, c.y), new Color(0.86f, 0.94f, 0.96f), 2.3f, 26f, dynamicLights);

            CreateVisualBox($"ConcourseFixture_UF_{i:00}", lightsParent, new Vector3(c.x, 13.85f, c.y), new Vector3(3.2f, 0.14f, 0.6f), palette.LightFixtureEmissive);
            AddPointLight($"ConcourseLight_UF_{i:00}", lightsParent, new Vector3(c.x, 13.2f, c.y), new Color(0.86f, 0.94f, 0.96f), 2.5f, 28f, dynamicLights);
        }
    }

    private static void BuildSpawnPoints(
        Transform spawnsParent,
        MapBound mapBound,
        EvadeChaserSpawnPoints chaserSpawnPoints)
    {
        GameObject playerSpawnsGo = new GameObject("PlayerSpawns");
        playerSpawnsGo.transform.SetParent(spawnsParent, false);

        for (int i = 0; i < EvadeClassicMallLayout.PlayerSpawns.Length; i++)
        {
            EvadeClassicMallSpawnDef def = EvadeClassicMallLayout.PlayerSpawns[i];
            GameObject sp = new GameObject(def.Name);
            sp.transform.SetParent(playerSpawnsGo.transform, false);
            sp.transform.position = new Vector3(def.X, def.Y, def.Z);
            mapBound.spawnPos.Add(sp.transform);
        }

        GameObject chaserSpawnsGo = new GameObject("ChaserSpawns");
        chaserSpawnsGo.transform.SetParent(spawnsParent, false);

        for (int i = 0; i < EvadeClassicMallLayout.ChaserSpawns.Length; i++)
        {
            EvadeClassicMallSpawnDef def = EvadeClassicMallLayout.ChaserSpawns[i];
            GameObject sp = new GameObject(def.Name);
            sp.transform.SetParent(chaserSpawnsGo.transform, false);
            sp.transform.position = new Vector3(def.X, def.Y, def.Z);
            chaserSpawnPoints.chaserSpawns.Add(sp.transform);
        }

        // KOTH hill anchors so the map is also compatible with other modes if voted
        GameObject hillsGo = new GameObject("Hills");
        hillsGo.transform.SetParent(spawnsParent, false);
        Vector3[] hillPositions =
        {
            new Vector3(0f, 0.5f, 0f),
            new Vector3(0f, 7.5f, 24f),
            new Vector3(0f, 7.5f, -24f),
            new Vector3(-28f, 0.5f, 0f),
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
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile != null)
        {
            volume.sharedProfile = profile;
        }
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
            Debug.LogWarning($"[EvadeClassicMallSceneBuilder] Prefab not found at {assetPath}");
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
            SetFloatProp(buildSettings, "agentRadius", EvadeClassicMallLayout.NavAgentRadius);
            SetFloatProp(buildSettings, "agentHeight", EvadeClassicMallLayout.NavAgentHeight);
            SetFloatProp(buildSettings, "agentSlope", EvadeClassicMallLayout.NavAgentSlope);
            SetFloatProp(buildSettings, "agentClimb", EvadeClassicMallLayout.NavAgentClimb);
            SetFloatProp(buildSettings, "ledgeDropHeight", 8.0f);
            SetFloatProp(buildSettings, "maxJumpAcrossDistance", 0f);
            SetFloatProp(buildSettings, "minRegionArea", 4.0f);
            so.ApplyModifiedPropertiesWithoutUndo();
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
            TileFloorGround = CreateOrLoadMaterial("TileFloorGround", new Color(0.58f, 0.56f, 0.52f), 0.42f, 0.05f),
            TileFloorUpper = CreateOrLoadMaterial("TileFloorUpper", new Color(0.50f, 0.51f, 0.53f), 0.38f, 0.06f),
            ServiceFloor = CreateOrLoadMaterial("ServiceFloor", new Color(0.28f, 0.29f, 0.30f), 0.18f, 0.02f),
            WallPlaster = CreateOrLoadMaterial("WallPlaster", new Color(0.68f, 0.66f, 0.62f), 0.15f, 0.0f),
            ServiceWall = CreateOrLoadMaterial("ServiceWall", new Color(0.32f, 0.34f, 0.36f), 0.12f, 0.04f),
            DarkTrim = CreateOrLoadMaterial("DarkTrim", new Color(0.16f, 0.17f, 0.19f), 0.35f, 0.35f),
            PillarConcrete = CreateOrLoadMaterial("PillarConcrete", new Color(0.46f, 0.45f, 0.44f), 0.18f, 0.02f),
            CeilingAcoustic = CreateOrLoadMaterial("CeilingAcoustic", new Color(0.22f, 0.23f, 0.26f), 0.08f, 0.0f),
            SkylightGlass = CreateOrLoadMaterial("SkylightGlass", new Color(0.14f, 0.19f, 0.28f), 0.85f, 0.15f, new Color(0.10f, 0.15f, 0.24f)),
            EscalatorTread = CreateOrLoadMaterial("EscalatorTread", new Color(0.25f, 0.26f, 0.29f), 0.30f, 0.45f),
            EscalatorTrim = CreateOrLoadMaterial("EscalatorTrim", new Color(0.95f, 0.78f, 0.12f), 0.45f, 0.1f, new Color(0.45f, 0.34f, 0.04f)),
            BrushedSteel = CreateOrLoadMaterial("BrushedSteel", new Color(0.66f, 0.69f, 0.72f), 0.72f, 0.78f),
            RailingGlass = CreateOrLoadMaterial("RailingGlass", new Color(0.42f, 0.56f, 0.64f), 0.85f, 0.15f),
            PlanterBase = CreateOrLoadMaterial("PlanterBase", new Color(0.39f, 0.35f, 0.31f), 0.22f, 0.02f),
            PlanterFoliage = CreateOrLoadMaterial("PlanterFoliage", new Color(0.19f, 0.34f, 0.21f), 0.10f, 0.0f),
            GrappleBeam = CreateOrLoadMaterial("GrappleBeam", new Color(0.86f, 0.58f, 0.12f), 0.50f, 0.55f, new Color(0.22f, 0.13f, 0.02f)),
            GrapplePodEmissive = CreateOrLoadMaterial("GrapplePodEmissive", new Color(0.15f, 0.92f, 1.0f), 0.80f, 0.20f, new Color(0.22f, 1.1f, 1.35f)),
            LightFixtureEmissive = CreateOrLoadMaterial("LightFixtureEmissive", new Color(0.90f, 0.97f, 1.0f), 0.50f, 0f, new Color(1.1f, 1.25f, 1.35f)),
            EmergencyAmberEmissive = CreateOrLoadMaterial("EmergencyAmberEmissive", new Color(1.0f, 0.62f, 0.18f), 0.50f, 0f, new Color(1.3f, 0.68f, 0.16f)),
            AntiStandInvisible = null,
        };
    }

    private static Material CreateOrLoadMaterial(
        string name,
        Color baseColor,
        float smoothness,
        float metallic,
        Color? emission = null)
    {
        string path = $"{EvadeClassicMallLayout.MaterialsFolderPath}/{name}.mat";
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

    private static GameObject CreateInvisibleBlocker(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Material unusedMaterial)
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
