#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using MapEditor;
using Evade;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private const float ExpansionWallThickness = 0.6f;
    private const float ExpansionDoorHeight = 5.8f;

    private readonly struct WallOpening
    {
        public readonly float Center;
        public readonly float Width;

        public WallOpening(float center, float width)
        {
            Center = center;
            Width = width;
        }
    }

    private static void BuildCoreOuterWallsWithPassages(Transform shell, MallPalette palette)
    {
        GameObject root = new GameObject("CoreBoundaryWalls");
        root.transform.SetParent(shell, false);

        float chw = EvadeMallLayout.CoreHalfWidthX;
        float chd = EvadeMallLayout.CoreHalfDepthZ;
        float[] coreFloorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };

        WallOpening[] westOpenings = ToOpenings(EvadeMallLayout.CoreWestEastPassageZWest, EvadeMallLayout.CorePassageWidth);
        WallOpening[] eastOpenings = ToOpenings(EvadeMallLayout.CoreWestEastPassageZEast, EvadeMallLayout.CorePassageWidth);
        WallOpening[] nsOpenings = ToOpenings(EvadeMallLayout.CoreNorthSouthPassageX, EvadeMallLayout.CorePassageWidth);

        // Floor 0 and Floor 1: wide 10m passages cut through the 216x176 core perimeter into the Ring Concourse
        for (int f = 0; f < coreFloorYs.Length; f++)
        {
            float fy = coreFloorYs[f];
            BuildMultiOpeningWallAlongZ(root.transform, $"CoreWall_W_F{f}", -chw, -chd, chd, fy, 7.0f, 0.8f, ExpansionDoorHeight, westOpenings, palette.ServiceWall, palette.DarkTrim);
            BuildMultiOpeningWallAlongZ(root.transform, $"CoreWall_E_F{f}", chw, -chd, chd, fy, 7.0f, 0.8f, ExpansionDoorHeight, eastOpenings, palette.ServiceWall, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(root.transform, $"CoreWall_N_F{f}", chd, -chw, chw, fy, 7.0f, 0.8f, ExpansionDoorHeight, nsOpenings, palette.ServiceWall, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(root.transform, $"CoreWall_S_F{f}", -chd, -chw, chw, fy, 7.0f, 0.8f, ExpansionDoorHeight, nsOpenings, palette.ServiceWall, palette.DarkTrim);
        }

        // Floor 2 (Y = 14..21.8): solid clerestory seal walls separating the 3rd-floor ring concourse from the 2-story core roof
        float sealH = (EvadeMallLayout.ExpansionCeilingY - EvadeMallLayout.ThirdFloorY) + 0.8f;
        float sealY = EvadeMallLayout.ThirdFloorY + sealH * 0.5f;
        CreateBox("CoreSeal_L3_North", root.transform, new Vector3(0f, sealY, chd), new Vector3(chw * 2f + 0.8f, sealH, 0.8f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
        CreateBox("CoreSeal_L3_South", root.transform, new Vector3(0f, sealY, -chd), new Vector3(chw * 2f + 0.8f, sealH, 0.8f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
        CreateBox("CoreSeal_L3_West", root.transform, new Vector3(-chw, sealY, 0f), new Vector3(0.8f, sealH, chd * 2f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
        CreateBox("CoreSeal_L3_East", root.transform, new Vector3(chw, sealY, 0f), new Vector3(0.8f, sealH, chd * 2f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
    }

    private static void BuildExpansionStructure(Transform geometryParent, MallPalette palette)
    {
        GameObject root = new GameObject("Expansion_400x300");
        root.transform.SetParent(geometryParent, false);

        BuildExpansionFloorTints(root.transform, palette);
        BuildExpansionUpperFloors(root.transform, palette);
        BuildExpansionCeilingsAndRoof(root.transform, palette);
        BuildExpansionZoneBoundaryWalls(root.transform, palette);
        BuildExpansionRamps(root.transform, palette);
    }

    private static void BuildExpansionFloorTints(Transform parent, MallPalette palette)
    {
        GameObject tints = new GameObject("ExpansionFloorTints");
        tints.transform.SetParent(parent, false);

        for (int i = 0; i < EvadeMallLayout.ExpansionZones.Length; i++)
        {
            EvadeMallZoneDef zone = EvadeMallLayout.ExpansionZones[i];
            EvadeMallRect b = zone.Bounds;
            Material mat = GetExpansionFloorMaterial(zone.Id, 0, palette);
            float minX = b.MinX + 0.05f;
            float maxX = b.MaxX - 0.05f;
            float minZ = b.MinZ + 0.05f;
            float maxZ = b.MaxZ - 0.05f;
            int tilesX = Mathf.Max(1, Mathf.CeilToInt((maxX - minX) / MaxWalkableSlabSpan));
            int tilesZ = Mathf.Max(1, Mathf.CeilToInt((maxZ - minZ) / MaxWalkableSlabSpan));
            float stepX = (maxX - minX) / tilesX;
            float stepZ = (maxZ - minZ) / tilesZ;

            for (int ix = 0; ix < tilesX; ix++)
            {
                float cx = minX + (ix + 0.5f) * stepX;
                for (int iz = 0; iz < tilesZ; iz++)
                {
                    float cz = minZ + (iz + 0.5f) * stepZ;
                    CreateVisualBox(
                        $"ExpFloorTint_{zone.Id}_{ix:00}_{iz:00}",
                        tints.transform,
                        new Vector3(cx, 0.01f, cz),
                        new Vector3(stepX, 0.02f, stepZ),
                        mat);
                }
            }
        }
    }

    private static void BuildExpansionUpperFloors(Transform parent, MallPalette palette)
    {
        GameObject floorsRoot = new GameObject("ExpansionUpperFloors");
        floorsRoot.transform.SetParent(parent, false);

        const float slabT = 0.6f;
        int[] floorIndices = { 1, 2 };
        float[] floorTopYs = { EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };

        for (int fi = 0; fi < floorIndices.Length; fi++)
        {
            int floorIndex = floorIndices[fi];
            float centerY = floorTopYs[fi] - slabT * 0.5f;
            EvadeMallRect[] cutouts = EvadeMallLayout.GetExpansionFloorCutouts(floorIndex);

            for (int z = 0; z < EvadeMallLayout.ExpansionZones.Length; z++)
            {
                EvadeMallZoneDef zone = EvadeMallLayout.ExpansionZones[z];
                Material mat = GetExpansionFloorMaterial(zone.Id, floorIndex, palette);
                List<EvadeMallRect> pieces = EvadeMallLayout.SubtractCutouts(zone.Bounds, cutouts);
                for (int p = 0; p < pieces.Count; p++)
                {
                    EvadeMallRect r = pieces[p];
                    CreateUpperSlab(
                        $"ExpFloor_F{floorIndex}_{zone.Id}_{p:00}",
                        floorsRoot.transform,
                        r.MinX,
                        r.MaxX,
                        r.MinZ,
                        r.MaxZ,
                        centerY,
                        slabT,
                        mat);
                }
            }

            // Perimeter guardrails around the 4 open skylight voids on L2 and L3
            BuildExpansionVoidRailings(floorsRoot.transform, floorIndex, floorTopYs[fi], palette);
        }
    }

    private static void BuildExpansionVoidRailings(Transform parent, int floorIndex, float floorY, MallPalette palette)
    {
        float rh = EvadeMallLayout.RailingHeight;
        const float railT = 0.2f;

        for (int i = 0; i < EvadeMallLayout.ExpansionSkylightVoids.Length; i++)
        {
            EvadeMallRect v = EvadeMallLayout.ExpansionSkylightVoids[i];
            bool isKidsVoid = i == 1;

            // KidsPlayZone skylight void leaves 6m open gaps where climbable play-structure ramps land on L2 & L3
            if (isKidsVoid && floorIndex == 1)
            {
                BuildSplitRailingX(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_N", v.MinX, v.MaxX, v.MaxZ + railT * 0.5f, -164f, 6.0f, floorY, railT, rh, palette);
                BuildSplitRailingX(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_S", v.MinX, v.MaxX, v.MinZ - railT * 0.5f, -164f, 6.0f, floorY, railT, rh, palette);
                BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_W", new Vector3(v.MinX - railT * 0.5f, floorY, v.CenterZ), railT, v.SizeZ, rh, palette);
                BuildSplitRailingZ(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_E", v.MinZ, v.MaxZ, v.MaxX + railT * 0.5f, -90f, 5.5f, floorY, railT, rh, palette);
                continue;
            }

            if (isKidsVoid && floorIndex == 2)
            {
                BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_N", new Vector3(v.CenterX, floorY, v.MaxZ + railT * 0.5f), v.SizeX, railT, rh, palette);
                BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_S", new Vector3(v.CenterX, floorY, v.MinZ - railT * 0.5f), v.SizeX, railT, rh, palette);
                BuildSplitRailingZ(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_W", v.MinZ, v.MaxZ, v.MinX - railT * 0.5f, -90f, 5.5f, floorY, railT, rh, palette);
                BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_E", new Vector3(v.MaxX + railT * 0.5f, floorY, v.CenterZ), railT, v.SizeZ, rh, palette);
                continue;
            }

            BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_N", new Vector3(v.CenterX, floorY, v.MaxZ + railT * 0.5f), v.SizeX, railT, rh, palette);
            BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_S", new Vector3(v.CenterX, floorY, v.MinZ - railT * 0.5f), v.SizeX, railT, rh, palette);
            BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_W", new Vector3(v.MinX - railT * 0.5f, floorY, v.CenterZ), railT, v.SizeZ, rh, palette);
            BuildRailingSegment(parent, $"ExpVoidRail_F{floorIndex}_{i:00}_E", new Vector3(v.MaxX + railT * 0.5f, floorY, v.CenterZ), railT, v.SizeZ, rh, palette);
        }
    }

    private static void BuildSplitRailingX(Transform parent, string name, float minX, float maxX, float z, float gapCenterX, float gapWidth, float floorY, float railT, float rh, MallPalette palette)
    {
        float gMin = gapCenterX - gapWidth * 0.5f;
        float gMax = gapCenterX + gapWidth * 0.5f;
        if (gMin - minX > 0.2f)
        {
            BuildRailingSegment(parent, name + "_A", new Vector3((minX + gMin) * 0.5f, floorY, z), gMin - minX, railT, rh, palette);
        }

        if (maxX - gMax > 0.2f)
        {
            BuildRailingSegment(parent, name + "_B", new Vector3((gMax + maxX) * 0.5f, floorY, z), maxX - gMax, railT, rh, palette);
        }
    }

    private static void BuildSplitRailingZ(Transform parent, string name, float minZ, float maxZ, float x, float gapCenterZ, float gapWidth, float floorY, float railT, float rh, MallPalette palette)
    {
        float gMin = gapCenterZ - gapWidth * 0.5f;
        float gMax = gapCenterZ + gapWidth * 0.5f;
        if (gMin - minZ > 0.2f)
        {
            BuildRailingSegment(parent, name + "_A", new Vector3(x, floorY, (minZ + gMin) * 0.5f), railT, gMin - minZ, rh, palette);
        }

        if (maxZ - gMax > 0.2f)
        {
            BuildRailingSegment(parent, name + "_B", new Vector3(x, floorY, (gMax + maxZ) * 0.5f), railT, maxZ - gMax, rh, palette);
        }
    }

    private static void BuildExpansionCeilingsAndRoof(Transform parent, MallPalette palette)
    {
        GameObject roofRoot = new GameObject("ExpansionCeilingsAndRoof");
        roofRoot.transform.SetParent(parent, false);

        const float ceilT = 0.8f;

        // Outer cap over the 2-story core so the full 400x300 shell is weather-tight above the core skylights
        BuildCeilingSlab(
            "Roof_CoreOuterCap",
            roofRoot.transform,
            -EvadeMallLayout.CoreHalfWidthX - 0.8f,
            EvadeMallLayout.CoreHalfWidthX + 0.8f,
            -EvadeMallLayout.CoreHalfDepthZ - 0.8f,
            EvadeMallLayout.CoreHalfDepthZ + 0.8f,
            EvadeMallLayout.ExpansionCeilingY,
            ceilT,
            palette.CeilingAcoustic);

        for (int i = 0; i < EvadeMallLayout.ExpansionZones.Length; i++)
        {
            EvadeMallZoneDef zone = EvadeMallLayout.ExpansionZones[i];
            EvadeMallRect b = zone.Bounds;

            if (zone.CeilingY > EvadeMallLayout.ExpansionCeilingY + 0.1f)
            {
                BuildVaultedRoofWithRisers(
                    $"ExpVault_{zone.Id}",
                    roofRoot.transform,
                    b,
                    EvadeMallLayout.ExpansionCeilingY,
                    zone.CeilingY,
                    palette.SkylightGlass,
                    palette.WallPlaster,
                    palette.DarkTrim,
                    addMullions: true);
            }
            else
            {
                BuildCeilingSlab(
                    $"ExpCeil_{zone.Id}",
                    roofRoot.transform,
                    b.MinX - 0.2f,
                    b.MaxX + 0.2f,
                    b.MinZ - 0.2f,
                    b.MaxZ + 0.2f,
                    zone.CeilingY,
                    ceilT,
                    palette.CeilingAcoustic);
            }
        }
    }

    private static void BuildExpansionZoneBoundaryWalls(Transform parent, MallPalette palette)
    {
        GameObject wallsRoot = new GameObject("ExpansionZoneWalls");
        wallsRoot.transform.SetParent(parent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };

        WallOpening[] westRingBoundaryOpenings =
        {
            new WallOpening(-127f, 10f),
            new WallOpening(-96f, 10f),
            new WallOpening(-72f, 10f),
            new WallOpening(-46f, 10f),
            new WallOpening(-8f, 12f),
            new WallOpening(38f, 12f),
            new WallOpening(74f, 10f),
            new WallOpening(96f, 10f),
            new WallOpening(127f, 10f),
        };

        WallOpening[] eastRingBoundaryOpenings =
        {
            new WallOpening(-127f, 10f),
            new WallOpening(-96f, 10f),
            new WallOpening(-74f, 10f),
            new WallOpening(-40f, 12f),
            new WallOpening(40f, 12f),
            new WallOpening(74f, 10f),
            new WallOpening(96f, 10f),
            new WallOpening(127f, 10f),
        };

        WallOpening[] northSouthRingBoundaryOpenings =
        {
            new WallOpening(-92f, 12f),
            new WallOpening(-36f, 12f),
            new WallOpening(36f, 12f),
            new WallOpening(92f, 12f),
        };

        WallOpening[] singleCenterW = { new WallOpening(-164f, 12f) };
        WallOpening[] singleCenterE = { new WallOpening(164f, 12f) };
        WallOpening[] singleCenterN = { new WallOpening(127f, 12f) };
        WallOpening[] singleCenterS = { new WallOpening(-127f, 12f) };

        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float wh = 7.0f;

            // Main ring concourse outer boundary walls (X = +-128, Z = +-104)
            BuildMultiOpeningWallAlongZ(wallsRoot.transform, $"ExpWall_RingOuterW_F{f}", EvadeMallLayout.RingOuterWestX, -EvadeMallLayout.HalfDepthZ, EvadeMallLayout.HalfDepthZ, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, westRingBoundaryOpenings, palette.WallPlaster, palette.DarkTrim);
            BuildMultiOpeningWallAlongZ(wallsRoot.transform, $"ExpWall_RingOuterE_F{f}", EvadeMallLayout.RingOuterEastX, -EvadeMallLayout.HalfDepthZ, EvadeMallLayout.HalfDepthZ, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, eastRingBoundaryOpenings, palette.WallPlaster, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(wallsRoot.transform, $"ExpWall_RingOuterN_F{f}", EvadeMallLayout.RingOuterNorthZ, EvadeMallLayout.RingOuterWestX, EvadeMallLayout.RingOuterEastX, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, northSouthRingBoundaryOpenings, palette.WallPlaster, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(wallsRoot.transform, $"ExpWall_RingOuterS_F{f}", EvadeMallLayout.RingOuterSouthZ, EvadeMallLayout.RingOuterWestX, EvadeMallLayout.RingOuterEastX, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, northSouthRingBoundaryOpenings, palette.WallPlaster, palette.DarkTrim);

            // Transverse wing-to-wing dividing walls (outer perimeter loop)
            BuildMultiOpeningWallAlongX(wallsRoot.transform, $"ExpWall_Nordic_WestCourt_F{f}", 60f, -EvadeMallLayout.HalfWidthX, EvadeMallLayout.RingOuterWestX, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, singleCenterW, palette.WallPlaster, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(wallsRoot.transform, $"ExpWall_WestCourt_KidsPlay_F{f}", -30f, -EvadeMallLayout.HalfWidthX, EvadeMallLayout.RingOuterWestX, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, singleCenterW, palette.WallPlaster, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(wallsRoot.transform, $"ExpWall_EastCourt_Anchor_F{f}", 60f, EvadeMallLayout.RingOuterEastX, EvadeMallLayout.HalfWidthX, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, singleCenterE, palette.DeptWall, palette.DarkTrim);
            BuildMultiOpeningWallAlongX(wallsRoot.transform, $"ExpWall_Anchor_Auto_F{f}", -60f, EvadeMallLayout.RingOuterEastX, EvadeMallLayout.HalfWidthX, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, singleCenterE, palette.ServiceWall, palette.DarkTrim);
            BuildMultiOpeningWallAlongZ(wallsRoot.transform, $"ExpWall_Market_Botanical_F{f}", 0f, EvadeMallLayout.RingOuterNorthZ, EvadeMallLayout.HalfDepthZ, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, singleCenterN, palette.WallPlaster, palette.DarkTrim);
            BuildMultiOpeningWallAlongZ(wallsRoot.transform, $"ExpWall_Bowling_SouthHub_F{f}", 0f, -EvadeMallLayout.HalfDepthZ, EvadeMallLayout.RingOuterSouthZ, fy, wh, ExpansionWallThickness, ExpansionDoorHeight, singleCenterS, palette.ServiceWall, palette.DarkTrim);
        }
    }

    private static void BuildExpansionRamps(Transform parent, MallPalette palette)
    {
        GameObject rampsRoot = new GameObject("ExpansionRamps");
        rampsRoot.transform.SetParent(parent, false);

        for (int i = 0; i < EvadeMallLayout.ExpansionRamps.Length; i++)
        {
            BuildRampFromDef(rampsRoot.transform, EvadeMallLayout.ExpansionRamps[i], palette);
        }
    }

    private static void BuildExpansionLighting(Transform lightsParent, MallPalette palette, List<GameObject> dynamicLights)
    {
        // Per-zone multi-fixture lighting across all 3 floors (Shadows=None, culled via LightManager).
        // Intensities are calibrated for URP physical inverse-square point light attenuation so every wing
        // and vaulted 3-story court has readable pools of light without washing out its mood.
        float[] lightYs = { 5.8f, 12.8f, 19.6f };
        for (int i = 0; i < EvadeMallLayout.ExpansionZones.Length; i++)
        {
            EvadeMallZoneDef zone = EvadeMallLayout.ExpansionZones[i];
            EvadeMallRect b = zone.Bounds;
            Color tint = GetExpansionZoneLightTint(zone.Id);
            bool isVaulted = zone.CeilingY > EvadeMallLayout.ExpansionCeilingY + 0.1f;

            if (isVaulted)
            {
                // Soft wide vaulted fill plus floor-level perimeter fill lights on all 3 levels
                AddFixtureLight($"Light_Exp_{zone.Id}_Vault", lightsParent, new Vector3(b.CenterX, zone.CeilingY - 2.6f, b.CenterZ), tint, 14f, 76f, palette.LightFixtureEmissive, dynamicLights);

                bool alongX = b.SizeX >= b.SizeZ;
                float offset = (alongX ? b.SizeX : b.SizeZ) * 0.28f;
                for (int f = 0; f < lightYs.Length; f++)
                {
                    Vector3 posA = alongX
                        ? new Vector3(b.CenterX - offset, lightYs[f] - 0.6f, b.CenterZ)
                        : new Vector3(b.CenterX, lightYs[f] - 0.6f, b.CenterZ - offset);
                    Vector3 posB = alongX
                        ? new Vector3(b.CenterX + offset, lightYs[f] - 0.6f, b.CenterZ)
                        : new Vector3(b.CenterX, lightYs[f] - 0.6f, b.CenterZ + offset);
                    AddFixtureLight($"Light_Exp_{zone.Id}_F{f}_A", lightsParent, posA, tint, 10f, 64f, palette.LightFixtureEmissive, dynamicLights);
                    AddFixtureLight($"Light_Exp_{zone.Id}_F{f}_B", lightsParent, posB, tint, 10f, 64f, palette.LightFixtureEmissive, dynamicLights);
                }
            }
            else
            {
                bool alongX = b.SizeX >= b.SizeZ;
                float majorSpan = alongX ? b.SizeX : b.SizeZ;
                int count = majorSpan >= 160f ? 3 : (majorSpan >= 72f ? 2 : 1);

                for (int f = 0; f < lightYs.Length; f++)
                {
                    for (int k = 0; k < count; k++)
                    {
                        float t = count == 1 ? 0.5f : (k + 0.5f) / count;
                        float cx = alongX ? Mathf.Lerp(b.MinX, b.MaxX, t) : b.CenterX;
                        float cz = alongX ? b.CenterZ : Mathf.Lerp(b.MinZ, b.MaxZ, t);
                        float zoneIntensity = zone.Id == EvadeMallZoneId.BowlingAlley ? 16.5f : 10f;
                        float zoneRange = zone.Id == EvadeMallZoneId.BowlingAlley ? 74f : 66f;
                        AddFixtureLight(
                            $"Light_Exp_{zone.Id}_F{f}_{k}",
                            lightsParent,
                            new Vector3(cx, lightYs[f] - 0.6f, cz),
                            tint,
                            zoneIntensity,
                            zoneRange,
                            palette.LightFixtureEmissive,
                            dynamicLights);
                    }
                }
            }
        }
    }

    private static void BuildExpansionSpawnPoints(
        Transform playerSpawnsRoot,
        Transform chaserSpawnsRoot,
        MapBound mapBound,
        EvadeChaserSpawnPoints chaserSpawnPoints)
    {
        for (int i = 0; i < EvadeMallLayout.ExpansionPlayerSpawns.Length; i++)
        {
            EvadeMallSpawnDef def = EvadeMallLayout.ExpansionPlayerSpawns[i];
            GameObject sp = new GameObject(def.Name);
            sp.transform.SetParent(playerSpawnsRoot, false);
            sp.transform.position = new Vector3(def.X, def.Y, def.Z);
            mapBound.spawnPos.Add(sp.transform);
        }

        for (int i = 0; i < EvadeMallLayout.ExpansionChaserSpawns.Length; i++)
        {
            EvadeMallSpawnDef def = EvadeMallLayout.ExpansionChaserSpawns[i];
            GameObject sp = new GameObject(def.Name);
            sp.transform.SetParent(chaserSpawnsRoot, false);
            sp.transform.position = new Vector3(def.X, def.Y, def.Z);
            chaserSpawnPoints.chaserSpawns.Add(sp.transform);
        }
    }

    private static void BuildMultiOpeningWallAlongZ(
        Transform parent,
        string prefix,
        float wallX,
        float minZ,
        float maxZ,
        float floorY,
        float wallHeight,
        float thickness,
        float doorHeight,
        WallOpening[] openings,
        Material wallMat,
        Material headerMat)
    {
        WallOpening[] sorted = (WallOpening[])openings.Clone();
        Array.Sort(sorted, (a, b) => a.Center.CompareTo(b.Center));

        float cursor = minZ;
        float headerH = wallHeight - doorHeight;
        for (int i = 0; i < sorted.Length; i++)
        {
            float dMin = Mathf.Max(minZ, sorted[i].Center - sorted[i].Width * 0.5f);
            float dMax = Mathf.Min(maxZ, sorted[i].Center + sorted[i].Width * 0.5f);
            if (dMin - cursor > 0.1f)
            {
                float len = dMin - cursor;
                CreateBox($"{prefix}_Seg{i:00}", parent, new Vector3(wallX, floorY + wallHeight * 0.5f, cursor + len * 0.5f), new Vector3(thickness, wallHeight, len), wallMat, LayerDefault, NavAreaNotWalkable);
            }

            if (headerH > 0.05f && dMax - dMin > 0.1f)
            {
                CreateBox($"{prefix}_Hdr{i:00}", parent, new Vector3(wallX, floorY + doorHeight + headerH * 0.5f, (dMin + dMax) * 0.5f), new Vector3(thickness, headerH, dMax - dMin), headerMat, LayerDefault, NavAreaNotWalkable);
            }

            cursor = Mathf.Max(cursor, dMax);
        }

        if (maxZ - cursor > 0.1f)
        {
            float len = maxZ - cursor;
            CreateBox($"{prefix}_SegEnd", parent, new Vector3(wallX, floorY + wallHeight * 0.5f, cursor + len * 0.5f), new Vector3(thickness, wallHeight, len), wallMat, LayerDefault, NavAreaNotWalkable);
        }
    }

    private static void BuildMultiOpeningWallAlongX(
        Transform parent,
        string prefix,
        float wallZ,
        float minX,
        float maxX,
        float floorY,
        float wallHeight,
        float thickness,
        float doorHeight,
        WallOpening[] openings,
        Material wallMat,
        Material headerMat)
    {
        WallOpening[] sorted = (WallOpening[])openings.Clone();
        Array.Sort(sorted, (a, b) => a.Center.CompareTo(b.Center));

        float cursor = minX;
        float headerH = wallHeight - doorHeight;
        for (int i = 0; i < sorted.Length; i++)
        {
            float dMin = Mathf.Max(minX, sorted[i].Center - sorted[i].Width * 0.5f);
            float dMax = Mathf.Min(maxX, sorted[i].Center + sorted[i].Width * 0.5f);
            if (dMin - cursor > 0.1f)
            {
                float len = dMin - cursor;
                CreateBox($"{prefix}_Seg{i:00}", parent, new Vector3(cursor + len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
            }

            if (headerH > 0.05f && dMax - dMin > 0.1f)
            {
                CreateBox($"{prefix}_Hdr{i:00}", parent, new Vector3((dMin + dMax) * 0.5f, floorY + doorHeight + headerH * 0.5f, wallZ), new Vector3(dMax - dMin, headerH, thickness), headerMat, LayerDefault, NavAreaNotWalkable);
            }

            cursor = Mathf.Max(cursor, dMax);
        }

        if (maxX - cursor > 0.1f)
        {
            float len = maxX - cursor;
            CreateBox($"{prefix}_SegEnd", parent, new Vector3(cursor + len * 0.5f, floorY + wallHeight * 0.5f, wallZ), new Vector3(len, wallHeight, thickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }
    }

    private static WallOpening[] ToOpenings(float[] centers, float width)
    {
        WallOpening[] result = new WallOpening[centers.Length];
        for (int i = 0; i < centers.Length; i++)
        {
            result[i] = new WallOpening(centers[i], width);
        }

        return result;
    }

    private static Material GetExpansionFloorMaterial(EvadeMallZoneId zoneId, int floorIndex, MallPalette palette)
    {
        switch (zoneId)
        {
            case EvadeMallZoneId.EastAnchorStore:
                return palette.DeptStoreFloor;
            case EvadeMallZoneId.Supermarket:
                return palette.FoodCourtFloor;
            case EvadeMallZoneId.KidsPlayZone:
                return palette.ArcadeCarpet;
            case EvadeMallZoneId.NordicWarehouse:
            case EvadeMallZoneId.AutoCenter:
            case EvadeMallZoneId.SouthLoadingHub:
                return palette.GarageConcrete;
            case EvadeMallZoneId.BowlingAlley:
                return palette.CinemaCarpet;
            case EvadeMallZoneId.WestCourt:
            case EvadeMallZoneId.EastCourt:
            case EvadeMallZoneId.BotanicalPlaza:
                return floorIndex == 0 ? palette.TileFloorGround : palette.TileFloorUpper;
            default:
                return floorIndex == 0 ? palette.TileFloorGround : palette.TileFloorUpper;
        }
    }

    private static Color GetExpansionZoneLightTint(EvadeMallZoneId zoneId)
    {
        switch (zoneId)
        {
            case EvadeMallZoneId.KidsPlayZone:
                return new Color(0.72f, 0.52f, 1.0f);
            case EvadeMallZoneId.EastAnchorStore:
                return new Color(1.0f, 0.94f, 0.84f);
            case EvadeMallZoneId.Supermarket:
                return new Color(1.0f, 0.90f, 0.72f);
            case EvadeMallZoneId.BotanicalPlaza:
                return new Color(0.78f, 0.96f, 0.84f);
            case EvadeMallZoneId.BowlingAlley:
                return new Color(0.82f, 0.88f, 1.0f);
            case EvadeMallZoneId.NordicWarehouse:
            case EvadeMallZoneId.AutoCenter:
            case EvadeMallZoneId.SouthLoadingHub:
                return new Color(0.86f, 0.90f, 0.88f);
            default:
                return new Color(0.82f, 0.88f, 0.96f);
        }
    }
}
#endif
