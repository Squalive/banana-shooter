#if UNITY_EDITOR
using System;
using Evade;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private struct WingsBatch1Palette
    {
        // EastAnchorStore
        public Material AnchorSageWall;
        public Material AnchorBrass;
        public Material AnchorWalnut;
        // Supermarket
        public Material MarketGreen;
        public Material MarketShelfWhite;
        public Material MarketTerracotta;
        public Material MarketCheckoutRed;
        // NordicWarehouse
        public Material NordicBlue;
        public Material NordicYellow;
        public Material NordicBirch;
        public Material NordicRedSofa;
        // AutoCenter
        public Material AutoBayEpoxy;
        public Material AutoLiftRed;
        public Material AutoCarBody;
        public Material AutoTireRubber;
        // BowlingAlley
        public Material BowlingMaple;
        public Material BowlingGutter;
        public Material BowlingFasciaCyan;
        public Material BowlingFasciaCoral;
        public Material BowlingPinWhite;
        public Material BowlingBoothBurgundy;
    }

    private static WingsBatch1Palette CreateOrLoadWingsBatch1Palette()
    {
        return new WingsBatch1Palette
        {
            AnchorSageWall = CreateOrLoadMaterial("B1_AnchorSageWall", new Color(0.60f, 0.66f, 0.61f), 0.16f, 0.0f),
            AnchorBrass = CreateOrLoadMaterial("B1_AnchorBrass", new Color(0.76f, 0.62f, 0.34f), 0.68f, 0.72f),
            AnchorWalnut = CreateOrLoadMaterial("B1_AnchorWalnut", new Color(0.36f, 0.24f, 0.16f), 0.30f, 0.04f),

            MarketGreen = CreateOrLoadMaterial("B1_MarketGreen", new Color(0.18f, 0.56f, 0.34f), 0.28f, 0.04f),
            MarketShelfWhite = CreateOrLoadMaterial("B1_MarketShelfWhite", new Color(0.84f, 0.86f, 0.84f), 0.22f, 0.05f),
            MarketTerracotta = CreateOrLoadMaterial("B1_MarketTerracotta", new Color(0.74f, 0.42f, 0.28f), 0.20f, 0.02f),
            MarketCheckoutRed = CreateOrLoadMaterial("B1_MarketCheckoutRed", new Color(0.72f, 0.18f, 0.18f), 0.34f, 0.08f),

            NordicBlue = CreateOrLoadMaterial("B1_NordicBlue", new Color(0.12f, 0.36f, 0.72f), 0.24f, 0.04f),
            NordicYellow = CreateOrLoadMaterial("B1_NordicYellow", new Color(0.95f, 0.80f, 0.14f), 0.30f, 0.02f),
            NordicBirch = CreateOrLoadMaterial("B1_NordicBirch", new Color(0.82f, 0.72f, 0.54f), 0.28f, 0.02f),
            NordicRedSofa = CreateOrLoadMaterial("B1_NordicRedSofa", new Color(0.78f, 0.20f, 0.22f), 0.12f, 0.0f),

            AutoBayEpoxy = CreateOrLoadMaterial("B1_AutoBayEpoxy", new Color(0.56f, 0.58f, 0.62f), 0.24f, 0.06f),
            AutoLiftRed = CreateOrLoadMaterial("B1_AutoLiftRed", new Color(0.86f, 0.28f, 0.24f), 0.36f, 0.48f),
            AutoCarBody = CreateOrLoadMaterial("B1_AutoCarBody", new Color(0.46f, 0.54f, 0.64f), 0.40f, 0.35f),
            AutoTireRubber = CreateOrLoadMaterial("B1_AutoTireRubber", new Color(0.32f, 0.32f, 0.35f), 0.10f, 0.0f),

            BowlingMaple = CreateOrLoadMaterial("B1_BowlingMaple", new Color(0.88f, 0.74f, 0.52f), 0.42f, 0.02f),
            BowlingGutter = CreateOrLoadMaterial("B1_BowlingGutter", new Color(0.48f, 0.50f, 0.56f), 0.20f, 0.12f),
            BowlingFasciaCyan = CreateOrLoadMaterial("B1_BowlingFasciaCyan", new Color(0.34f, 0.86f, 0.96f), 0.35f, 0.08f, new Color(0.22f, 0.62f, 0.78f)),
            BowlingFasciaCoral = CreateOrLoadMaterial("B1_BowlingFasciaCoral", new Color(0.96f, 0.48f, 0.58f), 0.35f, 0.08f, new Color(0.64f, 0.24f, 0.36f)),
            BowlingPinWhite = CreateOrLoadMaterial("B1_BowlingPinWhite", new Color(0.94f, 0.94f, 0.92f), 0.35f, 0.02f),
            BowlingBoothBurgundy = CreateOrLoadMaterial("B1_BowlingBoothBurgundy", new Color(0.72f, 0.42f, 0.48f), 0.20f, 0.02f),
        };
    }

    private static void BuildWingsBatch1Zones(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        WingsBatch1Palette b1 = CreateOrLoadWingsBatch1Palette();

        BuildEastAnchorStoreZone(geometryParent, propsParent, palette, b1);
        BuildSupermarketZone(geometryParent, propsParent, palette, b1);
        BuildNordicWarehouseZone(geometryParent, propsParent, palette, b1);
        BuildAutoCenterZone(geometryParent, propsParent, palette, b1);
        BuildBowlingAlleyZone(geometryParent, propsParent, palette, b1);
    }

    private static void BuildWingsBatch1Signage(Transform signageParent, MallPalette palette, TMP_FontAsset signFont)
    {
        for (int i = 0; i < EvadeMallLayout.WingsBatch1Signs.Length; i++)
        {
            BuildSignFromDef(signageParent, EvadeMallLayout.WingsBatch1Signs[i], palette, signFont);
        }
    }

    // =========================================================================
    // 1. EastAnchorStore (X: 128..200, Z: -60..60, 3 floors)
    // =========================================================================
    private static void BuildEastAnchorStoreZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch1Palette b1)
    {
        GameObject geom = new GameObject("Zone_EastAnchorStore");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_EastAnchorStore");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // Two open-ended east perimeter sub-rooms (fitting/stock north, electronics/home south)
            BuildSubRoomPartitionZ(geom.transform, $"Anchor_SubRoomN_F{f}", 184f, 20f, 50f, fy, 7.0f, 28f, 42f, 6.0f, b1.AnchorSageWall, palette.DarkTrim);
            BuildSubRoomPartitionZ(geom.transform, $"Anchor_SubRoomS_F{f}", 184f, -50f, -20f, fy, 7.0f, -42f, -28f, 6.0f, b1.AnchorSageWall, palette.DarkTrim);

            // Sightline-breaker showroom baffles framing the central promenade (full 7m height, zero perches)
            CreateBox($"Anchor_BaffleN_F{f}", geom.transform, new Vector3(146.5f, fy + 3.5f, 24f), new Vector3(13f, 7.0f, 0.55f), b1.AnchorSageWall, LayerDefault, NavAreaNotWalkable);
            CreateBox($"Anchor_BaffleS_F{f}", geom.transform, new Vector3(146.5f, fy + 3.5f, -24f), new Vector3(13f, 7.0f, 0.55f), b1.AnchorSageWall, LayerDefault, NavAreaNotWalkable);

            // Low display island rows on North & South bays (aisles >= 8.8m)
            for (int i = 0; i < EvadeMallLayout.EastAnchorDisplayIslands.Length; i++)
            {
                BuildAisleRow(
                    geom.transform,
                    props.transform,
                    $"Anchor_Display_F{f}_{i:00}",
                    EvadeMallLayout.EastAnchorDisplayIslands[i],
                    fy,
                    height: 1.25f,
                    b1.AnchorWalnut,
                    palette.DeptAccentBurgundy,
                    b1.AnchorBrass);
            }

            // Mid-floor cosmetics & customer-service counter islands (low 1.15m cover)
            for (int i = 0; i < EvadeMallLayout.EastAnchorCounters.Length; i++)
            {
                BuildCounterIsland(
                    geom.transform,
                    props.transform,
                    $"Anchor_Counter_F{f}_{i:00}",
                    EvadeMallLayout.EastAnchorCounters[i],
                    fy,
                    b1.AnchorWalnut,
                    b1.AnchorBrass,
                    palette.DeptAccentBurgundy);
            }

            // Regular department-store column rhythm along the wide central promenade
            float[] colZs = { -48f, -24f, 24f, 48f };
            float[] colXs = { 153f, 171f };
            for (int cx = 0; cx < colXs.Length; cx++)
            {
                for (int cz = 0; cz < colZs.Length; cz++)
                {
                    CreateBox($"Anchor_Col_F{f}_{cx}_{cz}", geom.transform, new Vector3(colXs[cx], fy + 3.5f, colZs[cz]), new Vector3(0.95f, 7.0f, 0.95f), palette.DeptWall, LayerDefault, NavAreaNotWalkable);
                }
            }
        }
    }

    // =========================================================================
    // 2. Supermarket & Food Hall (X: -128..0, Z: 104..150, 3 floors)
    // =========================================================================
    private static void BuildSupermarketZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch1Palette b1)
    {
        GameObject geom = new GameObject("Zone_Supermarket");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_Supermarket");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // North Deli & Bakery back-kitchen sub-room (X: -86..-50, Z: 139..150) with 2 wide 6m doors
            BuildSubRoomPartitionX(geom.transform, $"Market_DeliWall_F{f}", 139f, -86f, -50f, fy, 7.0f, -78f, -58f, 6.0f, b1.MarketShelfWhite, b1.MarketGreen);
            BuildCounterIsland(geom.transform, props.transform, $"Market_DeliCounter_F{f}", new EvadeMallRect(-73f, -63f, 136.6f, 138.6f), fy, b1.MarketTerracotta, b1.MarketShelfWhite, b1.MarketGreen);

            // Sightline-breaker cold-storage bulkhead between grocery and deli (X = -84, Z: 137..149)
            CreateBox($"Market_CoolerWall_F{f}", geom.transform, new Vector3(-84f, fy + 3.5f, 144.5f), new Vector3(0.6f, 7.0f, 11.0f), palette.BrushedSteel, LayerDefault, NavAreaNotWalkable);

            // 3 long parallel grocery gondola shelving runs (aisles 6.2m, anti-stand clips to ceiling)
            for (int i = 0; i < EvadeMallLayout.SupermarketGondolas.Length; i++)
            {
                BuildGroceryGondolaRun(
                    geom.transform,
                    props.transform,
                    $"Market_Gondola_F{f}_{i:00}",
                    EvadeMallLayout.SupermarketGondolas[i],
                    fy,
                    b1.MarketShelfWhite,
                    b1.MarketGreen,
                    b1.MarketTerracotta);
            }

            // 4 supermarket checkout lanes along South approach (6.4m gaps, clear of doors & spawns)
            for (int i = 0; i < EvadeMallLayout.SupermarketCheckoutLanes.Length; i++)
            {
                BuildCheckoutLane(
                    geom.transform,
                    props.transform,
                    $"Market_Checkout_F{f}_{i:00}",
                    EvadeMallLayout.SupermarketCheckoutLanes[i],
                    fy,
                    b1.MarketCheckoutRed,
                    palette.DarkTrim,
                    palette.BrushedSteel);
            }

            // East Food-Hall vendor counters along North wall + 2 wide dining islands
            BuildCounterIsland(geom.transform, props.transform, $"Market_VendorW_F{f}", new EvadeMallRect(-38f, -24f, 142.8f, 145.0f), fy, b1.MarketTerracotta, b1.MarketShelfWhite, b1.MarketGreen);
            BuildCounterIsland(geom.transform, props.transform, $"Market_VendorE_F{f}", new EvadeMallRect(-20f, -8f, 142.8f, 145.0f), fy, b1.MarketTerracotta, b1.MarketShelfWhite, b1.MarketCheckoutRed);

            for (int i = 0; i < EvadeMallLayout.SupermarketDiningIslands.Length; i++)
            {
                BuildAisleRow(
                    geom.transform,
                    props.transform,
                    $"Market_Dining_F{f}_{i:00}",
                    EvadeMallLayout.SupermarketDiningIslands[i],
                    fy,
                    height: 1.05f,
                    b1.MarketTerracotta,
                    b1.MarketShelfWhite,
                    b1.MarketGreen);
            }
        }
    }

    // =========================================================================
    // 3. NordicWarehouse (X: -200..-128, Z: 60..150, 3 floors)
    // =========================================================================
    private static void BuildNordicWarehouseZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch1Palette b1)
    {
        GameObject geom = new GameObject("Zone_NordicWarehouse");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_NordicWarehouse");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };

        // Floors 0 & 1: High-bay orange-and-blue pallet racking maze with wide central spine & cross drive aisles
        for (int f = 0; f <= 1; f++)
        {
            float fy = floorYs[f];
            for (int i = 0; i < EvadeMallLayout.NordicWarehouseRacks.Length; i++)
            {
                BuildWarehouseRackRun(
                    geom.transform,
                    props.transform,
                    $"Nordic_Rack_F{f}_{i:00}",
                    EvadeMallLayout.NordicWarehouseRacks[i],
                    fy,
                    b1.NordicBlue,
                    palette.WarehouseRackOrange,
                    palette.PalletWood);
            }

            // North flat-pack staging island (clear of spawn at -184, 134)
            BuildCounterIsland(geom.transform, props.transform, $"Nordic_Staging_F{f}", new EvadeMallRect(-170f, -144f, 142.5f, 145.5f), fy, b1.NordicBlue, b1.NordicYellow, b1.NordicBirch);
        }

        // Floor 2: Open-ended Nordic Furniture Showroom vignettes (3 walkthrough display rooms, distinct from racking below)
        float fy2 = floorYs[2];
        BuildSubRoomPartitionZ(geom.transform, "Nordic_ShowroomW_F2", -172f, 74f, 128f, fy2, 7.0f, 88f, 114f, 8.0f, b1.NordicBlue, b1.NordicYellow);
        BuildSubRoomPartitionZ(geom.transform, "Nordic_ShowroomE_F2", -156f, 74f, 128f, fy2, 7.0f, 88f, 114f, 8.0f, b1.NordicBirch, b1.NordicBlue);

        EvadeMallRect[] showroomPlatforms =
        {
            new EvadeMallRect(-190f, -178f, 80f, 86f),
            new EvadeMallRect(-190f, -178f, 112f, 118f),
            new EvadeMallRect(-150f, -138f, 80f, 86f),
            new EvadeMallRect(-150f, -138f, 112f, 118f),
        };
        for (int i = 0; i < showroomPlatforms.Length; i++)
        {
            BuildAisleRow(geom.transform, props.transform, $"Nordic_Vignette_{i:00}", showroomPlatforms[i], fy2, height: 1.0f, b1.NordicBirch, b1.NordicRedSofa, b1.NordicYellow);
        }

        BuildCounterIsland(geom.transform, props.transform, "Nordic_ShowroomDesk_F2", new EvadeMallRect(-170f, -144f, 142.5f, 145.5f), fy2, b1.NordicBlue, b1.NordicYellow, b1.NordicBirch);
    }

    // =========================================================================
    // 4. AutoCenter (X: 128..200, Z: -150..-60, 3 floors)
    // =========================================================================
    private static void BuildAutoCenterZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch1Palette b1)
    {
        GameObject geom = new GameObject("Zone_AutoCenter");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_AutoCenter");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // 4 Hydraulic two-post car lift bays along West half (20m spacing, 12m clear of X=128)
            for (int i = 0; i < EvadeMallLayout.AutoCenterLiftBays.Length; i++)
            {
                BuildAutoLiftBay(
                    geom.transform,
                    props.transform,
                    $"Auto_LiftBay_F{f}_{i:00}",
                    EvadeMallLayout.AutoCenterLiftBays[i],
                    fy,
                    b1.AutoBayEpoxy,
                    b1.AutoLiftRed,
                    b1.AutoCarBody,
                    palette.GarageYellowStripe);
            }

            // East Parts & Tire Service sub-room (X: 176..200, Z: -94..-66) with 2 wide 6m doors (clear of spawn at 184,-105)
            BuildSubRoomPartitionZ(geom.transform, $"Auto_PartsRoom_F{f}", 176f, -94f, -66f, fy, 7.0f, -88f, -72f, 6.0f, palette.ServiceWall, palette.GarageYellowStripe);
            BuildCounterIsland(geom.transform, props.transform, $"Auto_PartsDesk_F{f}", new EvadeMallRect(184f, 194f, -81.2f, -78.8f), fy, palette.ServiceWall, b1.AutoLiftRed, palette.GarageYellowStripe);

            // South-East tire-stack & tool workbench islands (clear of spawns at 184,-134 and 184,-105)
            for (int i = 0; i < EvadeMallLayout.AutoCenterTireIslands.Length; i++)
            {
                BuildAisleRow(
                    geom.transform,
                    props.transform,
                    $"Auto_TireIsland_F{f}_{i:00}",
                    EvadeMallLayout.AutoCenterTireIslands[i],
                    fy,
                    height: 1.3f,
                    b1.AutoTireRubber,
                    b1.AutoLiftRed,
                    palette.GarageYellowStripe);
            }

            // Recessed visual roll-up service bay doors flush on South exterior wall (ground floor only)
            if (f == 0)
            {
                float[] bayDoorXs = { 142f, 158f, 174f, 188f };
                for (int d = 0; d < bayDoorXs.Length; d++)
                {
                    CreateVisualBox($"Auto_BayDoor_F{f}_{d:00}", props.transform, new Vector3(bayDoorXs[d], fy + 2.4f, -149.55f), new Vector3(5.6f, 4.6f, 0.3f), palette.LoadingDockDoor);
                    CreateVisualBox($"Auto_BayStripe_F{f}_{d:00}", props.transform, new Vector3(bayDoorXs[d], fy + 4.85f, -149.45f), new Vector3(6.0f, 0.32f, 0.36f), palette.GarageYellowStripe);
                }
            }
        }
    }

    // =========================================================================
    // 5. BowlingAlley (X: -128..0, Z: -150..-104, 3 floors)
    // =========================================================================
    private static void BuildBowlingAlleyZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch1Palette b1)
    {
        GameObject geom = new GameObject("Zone_BowlingAlley");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_BowlingAlley");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // West & East bowling lane decks flush against South wall (maple decks, gutters, low ball-returns, pins, neon fascia)
            BuildBowlingLaneBank(geom.transform, props.transform, $"Bowling_WestBank_F{f}", EvadeMallLayout.BowlingLaneDecks[0], laneCount: 6, fy, b1.BowlingMaple, b1.BowlingGutter, b1.BowlingFasciaCyan, b1.BowlingPinWhite, palette.BrushedSteel);
            BuildBowlingLaneBank(geom.transform, props.transform, $"Bowling_EastBank_F{f}", EvadeMallLayout.BowlingLaneDecks[1], laneCount: 4, fy, b1.BowlingMaple, b1.BowlingGutter, b1.BowlingFasciaCoral, b1.BowlingPinWhite, palette.BrushedSteel);

            // East Neon Lounge & Billiards freestanding sightline baffle (open 4m north passage + wide open south concourse => 2+ exits, zero dead ends)
            CreateBox($"Bowling_LoungeBaffle_F{f}", geom.transform, new Vector3(-24f, fy + 3.5f, -112f), new Vector3(0.55f, 7.0f, 8.0f), palette.ArcadeWall, LayerDefault, NavAreaNotWalkable);

            // Shoe-rental counter, concourse booths, and lounge billiard island (clear of spawn at -64,-114)
            BuildCounterIsland(geom.transform, props.transform, $"Bowling_ShoeCounter_F{f}", EvadeMallLayout.BowlingSeatingAndCounters[0], fy, b1.BowlingBoothBurgundy, b1.BowlingMaple, b1.BowlingFasciaCyan);

            for (int i = 1; i < EvadeMallLayout.BowlingSeatingAndCounters.Length; i++)
            {
                BuildAisleRow(
                    geom.transform,
                    props.transform,
                    $"Bowling_LoungeProp_F{f}_{i:00}",
                    EvadeMallLayout.BowlingSeatingAndCounters[i],
                    fy,
                    height: 1.05f,
                    b1.BowlingBoothBurgundy,
                    b1.BowlingMaple,
                    b1.BowlingFasciaCoral);
            }
        }
    }

    // =========================================================================
    // Reusable Helper Builders
    // =========================================================================
    private static void BuildAisleRow(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect rect,
        float floorY,
        float height,
        Material baseMat,
        Material topMat,
        Material trimMat)
    {
        CreateBox(
            name,
            geomParent,
            new Vector3(rect.CenterX, floorY + height * 0.5f, rect.CenterZ),
            new Vector3(rect.SizeX, height, rect.SizeZ),
            baseMat,
            LayerDefault,
            NavAreaNotWalkable);

        CreateVisualBox(
            name + "_Top",
            propsParent,
            new Vector3(rect.CenterX, floorY + height + 0.05f, rect.CenterZ),
            new Vector3(rect.SizeX + 0.12f, 0.10f, rect.SizeZ + 0.12f),
            topMat);

        CreateVisualBox(
            name + "_Trim",
            propsParent,
            new Vector3(rect.CenterX, floorY + 0.12f, rect.CenterZ),
            new Vector3(rect.SizeX + 0.08f, 0.16f, rect.SizeZ + 0.08f),
            trimMat);
    }

    private static void BuildCounterIsland(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect rect,
        float floorY,
        Material bodyMat,
        Material topMat,
        Material soffitMat)
    {
        const float counterH = 1.15f;
        CreateBox(
            name,
            geomParent,
            new Vector3(rect.CenterX, floorY + counterH * 0.5f, rect.CenterZ),
            new Vector3(rect.SizeX, counterH, rect.SizeZ),
            bodyMat,
            LayerDefault,
            NavAreaNotWalkable);

        CreateVisualBox(
            name + "_Top",
            propsParent,
            new Vector3(rect.CenterX, floorY + counterH + 0.06f, rect.CenterZ),
            new Vector3(rect.SizeX + 0.2f, 0.12f, rect.SizeZ + 0.2f),
            topMat);

        // Overhead suspended sign/soffit band (visual only, well above head height)
        CreateVisualBox(
            name + "_Soffit",
            propsParent,
            new Vector3(rect.CenterX, floorY + 5.6f, rect.CenterZ),
            new Vector3(rect.SizeX, 0.7f, Mathf.Max(0.6f, rect.SizeZ * 0.5f)),
            soffitMat);
    }

    private static void BuildGroceryGondolaRun(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect rect,
        float floorY,
        Material shelfMat,
        Material headerMat,
        Material stockMat)
    {
        const float shelfH = 2.5f;
        CreateBox(
            name,
            geomParent,
            new Vector3(rect.CenterX, floorY + shelfH * 0.5f, rect.CenterZ),
            new Vector3(rect.SizeX, shelfH, rect.SizeZ),
            shelfMat,
            LayerDefault,
            NavAreaNotWalkable);

        // Visual colored top header + middle product band
        CreateVisualBox(name + "_Header", propsParent, new Vector3(rect.CenterX, floorY + shelfH + 0.18f, rect.CenterZ), new Vector3(rect.SizeX + 0.1f, 0.32f, rect.SizeZ + 0.1f), headerMat);
        CreateVisualBox(name + "_MidBand", propsParent, new Vector3(rect.CenterX, floorY + 1.35f, rect.CenterZ), new Vector3(rect.SizeX + 0.14f, 0.42f, rect.SizeZ - 0.6f), stockMat);

        // Anti-stand clip to ceiling so players cannot perch on top of tall shelving where bots can't reach
        float clipBottom = floorY + shelfH;
        float clipH = 7.0f - shelfH;
        CreateInvisibleBlocker(name + "_AntiStand", geomParent, new Vector3(rect.CenterX, clipBottom + clipH * 0.5f, rect.CenterZ), new Vector3(rect.SizeX + 0.1f, clipH, rect.SizeZ + 0.1f));
    }

    private static void BuildCheckoutLane(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect rect,
        float floorY,
        Material bodyMat,
        Material beltMat,
        Material poleMat)
    {
        const float h = 1.0f;
        CreateBox(name, geomParent, new Vector3(rect.CenterX, floorY + h * 0.5f, rect.CenterZ), new Vector3(rect.SizeX, h, rect.SizeZ), bodyMat, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox(name + "_Belt", propsParent, new Vector3(rect.CenterX, floorY + h + 0.04f, rect.CenterZ), new Vector3(rect.SizeX * 0.68f, 0.08f, rect.SizeZ - 0.4f), beltMat);
        CreateVisualBox(name + "_LaneSignPole", propsParent, new Vector3(rect.CenterX, floorY + 2.1f, rect.MinZ + 0.6f), new Vector3(0.14f, 2.2f, 0.14f), poleMat);
        CreateVisualBox(name + "_LaneFlag", propsParent, new Vector3(rect.CenterX, floorY + 3.25f, rect.MinZ + 0.6f), new Vector3(0.75f, 0.55f, 0.2f), bodyMat);
    }

    private static void BuildWarehouseRackRun(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect rect,
        float floorY,
        Material uprightBlueMat,
        Material beamOrangeMat,
        Material palletMat)
    {
        const float rackH = 4.6f;
        // Single invisible NavAreaNotWalkable collider for the open steel pallet rack (visual boxes & steel beams render inside)
        GameObject coreCol = new GameObject(name + "_CoreCol");
        coreCol.transform.SetParent(geomParent, false);
        coreCol.transform.position = new Vector3(rect.CenterX, floorY + rackH * 0.5f, rect.CenterZ);
        coreCol.layer = LayerDefault;
        BoxCollider bc = coreCol.AddComponent<BoxCollider>();
        bc.size = new Vector3(rect.SizeX, rackH, rect.SizeZ);
        GameObjectUtility.SetStaticEditorFlags(coreCol, StaticEditorFlags.NavigationStatic);
        GameObjectUtility.SetNavMeshArea(coreCol, NavAreaNotWalkable);

        // Open front & back orange horizontal load beams (3 tiers)
        float[] beamYs = { 1.38f, 2.88f, 4.38f };
        for (int b = 0; b < beamYs.Length; b++)
        {
            CreateVisualBox($"{name}_BeamN_{b}", propsParent, new Vector3(rect.CenterX, floorY + beamYs[b], rect.MaxZ - 0.08f), new Vector3(rect.SizeX + 0.10f, 0.16f, 0.14f), beamOrangeMat);
            CreateVisualBox($"{name}_BeamS_{b}", propsParent, new Vector3(rect.CenterX, floorY + beamYs[b], rect.MinZ + 0.08f), new Vector3(rect.SizeX + 0.10f, 0.16f, 0.14f), beamOrangeMat);
        }

        // Open blue vertical steel upright frames (twin posts + top cross-tie) along the run
        int frameCount = 5;
        for (int p = 0; p < frameCount; p++)
        {
            float px = Mathf.Lerp(rect.MinX + 0.18f, rect.MaxX - 0.18f, p / (float)(frameCount - 1));
            CreateVisualBox($"{name}_PostN_{p}", propsParent, new Vector3(px, floorY + rackH * 0.5f + 0.15f, rect.MaxZ - 0.08f), new Vector3(0.18f, rackH + 0.3f, 0.18f), uprightBlueMat);
            CreateVisualBox($"{name}_PostS_{p}", propsParent, new Vector3(px, floorY + rackH * 0.5f + 0.15f, rect.MinZ + 0.08f), new Vector3(0.18f, rackH + 0.3f, 0.18f), uprightBlueMat);
            CreateVisualBox($"{name}_Tie_{p}", propsParent, new Vector3(px, floorY + rackH + 0.18f, rect.CenterZ), new Vector3(0.14f, 0.14f, rect.SizeZ), uprightBlueMat);
        }

        // Anti-stand clip from top of rack up to ceiling (7.0m)
        float clipBottom = floorY + rackH;
        float clipH = 7.0f - rackH;
        CreateInvisibleBlocker(name + "_AntiStand", geomParent, new Vector3(rect.CenterX, clipBottom + clipH * 0.5f, rect.CenterZ), new Vector3(rect.SizeX + 0.1f, clipH, rect.SizeZ + 0.1f));
    }

    private static void BuildAutoLiftBay(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect rect,
        float floorY,
        Material bayMat,
        Material liftRedMat,
        Material carMat,
        Material stripeMat)
    {
        // Visual dark epoxy bay pad + yellow border stripes
        CreateVisualBox(name + "_Pad", propsParent, new Vector3(rect.CenterX, floorY + 0.02f, rect.CenterZ), new Vector3(rect.SizeX + 2.4f, 0.03f, rect.SizeZ + 2.0f), bayMat);
        CreateVisualBox(name + "_StripeN", propsParent, new Vector3(rect.CenterX, floorY + 0.03f, rect.MaxZ + 0.9f), new Vector3(rect.SizeX + 2.2f, 0.03f, 0.22f), stripeMat);
        CreateVisualBox(name + "_StripeS", propsParent, new Vector3(rect.CenterX, floorY + 0.03f, rect.MinZ - 0.9f), new Vector3(rect.SizeX + 2.2f, 0.03f, 0.22f), stripeMat);

        // Low sedan chassis silhouette (1.35m tall cover, clean wrap-around loop)
        CreateBox(name + "_Chassis", geomParent, new Vector3(rect.CenterX, floorY + 0.68f, rect.CenterZ), new Vector3(rect.SizeX - 1.4f, 1.36f, rect.SizeZ - 0.6f), carMat, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox(name + "_Cabin", propsParent, new Vector3(rect.CenterX, floorY + 1.56f, rect.CenterZ), new Vector3((rect.SizeX - 1.4f) * 0.55f, 0.45f, rect.SizeZ - 1.0f), carMat);

        // Two-post red hydraulic lift uprights + overhead crossbar (visual upper crossbar, slim post colliders + anti-stand clip)
        for (int side = -1; side <= 1; side += 2)
        {
            float pz = rect.CenterZ + side * (rect.SizeZ * 0.5f + 0.25f);
            CreateVisualBox($"{name}_Post_{(side > 0 ? "N" : "S")}", propsParent, new Vector3(rect.CenterX, floorY + 2.3f, pz), new Vector3(0.45f, 4.6f, 0.45f), liftRedMat);
        }

        CreateVisualBox(name + "_Crossbar", propsParent, new Vector3(rect.CenterX, floorY + 4.55f, rect.CenterZ), new Vector3(0.38f, 0.32f, rect.SizeZ + 0.9f), liftRedMat);
    }

    private static void BuildBowlingLaneBank(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect deck,
        int laneCount,
        float floorY,
        Material mapleMat,
        Material gutterMat,
        Material fasciaMat,
        Material pinMat,
        Material steelMat)
    {
        // Flush visual maple lane surface + recessed dark pinsetter deck against South wall
        CreateVisualBox(name + "_Deck", propsParent, new Vector3(deck.CenterX, floorY + 0.02f, deck.CenterZ), new Vector3(deck.SizeX, 0.04f, deck.SizeZ), mapleMat);

        // Pinsetter housing flush against the South wall (Z = deck.MinZ..deck.MinZ + 2.4, full-height sealed fascia so zero perch)
        float pinHouseZ = deck.MinZ + 1.2f;
        CreateBox(name + "_PinsetterWall", geomParent, new Vector3(deck.CenterX, floorY + 3.5f, pinHouseZ), new Vector3(deck.SizeX, 7.0f, 2.4f), gutterMat, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox(name + "_NeonFascia", propsParent, new Vector3(deck.CenterX, floorY + 3.2f, pinHouseZ + 1.26f), new Vector3(deck.SizeX - 0.6f, 1.4f, 0.16f), fasciaMat);

        float laneStep = deck.SizeX / laneCount;
        for (int i = 0; i < laneCount; i++)
        {
            float lx = deck.MinX + (i + 0.5f) * laneStep;

            // Visual lane gutter divider
            if (i > 0)
            {
                float gx = deck.MinX + i * laneStep;
                CreateVisualBox($"{name}_Gutter_{i:00}", propsParent, new Vector3(gx, floorY + 0.04f, deck.CenterZ + 1.0f), new Vector3(0.32f, 0.06f, deck.SizeZ - 2.6f), gutterMat);
            }

            // Visual triangle of 3 bowling pins per lane (lightweight, merged by CombineVisualMeshesByMaterial)
            float pinZ = pinHouseZ + 1.85f;
            CreateVisualCylinder($"{name}_PinA_{i:00}", propsParent, new Vector3(lx, floorY + 0.28f, pinZ + 0.45f), new Vector3(0.18f, 0.28f, 0.18f), pinMat);
            CreateVisualCylinder($"{name}_PinB_{i:00}", propsParent, new Vector3(lx - 0.35f, floorY + 0.28f, pinZ), new Vector3(0.18f, 0.28f, 0.18f), pinMat);
            CreateVisualCylinder($"{name}_PinC_{i:00}", propsParent, new Vector3(lx + 0.35f, floorY + 0.28f, pinZ), new Vector3(0.18f, 0.28f, 0.18f), pinMat);

            // Low ball-return console every 2 lanes (0.95m tall waist-high cover, >= 5m spacing)
            if (i % 2 == 1)
            {
                float rx = deck.MinX + i * laneStep;
                CreateBox($"{name}_BallReturn_{i:00}", geomParent, new Vector3(rx, floorY + 0.48f, deck.MaxZ - 1.4f), new Vector3(0.75f, 0.96f, 2.4f), steelMat, LayerDefault, NavAreaNotWalkable);
            }
        }
    }

    private static void BuildSubRoomPartitionZ(
        Transform parent,
        string prefix,
        float wallX,
        float minZ,
        float maxZ,
        float floorY,
        float wallHeight,
        float door1Z,
        float door2Z,
        float doorWidth,
        Material wallMat,
        Material headerMat)
    {
        WallOpening[] openings =
        {
            new WallOpening(door1Z, doorWidth),
            new WallOpening(door2Z, doorWidth),
        };
        BuildMultiOpeningWallAlongZ(parent, prefix, wallX, minZ, maxZ, floorY, wallHeight, 0.55f, ExpansionDoorHeight, openings, wallMat, headerMat);
    }

    private static void BuildSubRoomPartitionX(
        Transform parent,
        string prefix,
        float wallZ,
        float minX,
        float maxX,
        float floorY,
        float wallHeight,
        float door1X,
        float door2X,
        float doorWidth,
        Material wallMat,
        Material headerMat)
    {
        WallOpening[] openings =
        {
            new WallOpening(door1X, doorWidth),
            new WallOpening(door2X, doorWidth),
        };
        BuildMultiOpeningWallAlongX(parent, prefix, wallZ, minX, maxX, floorY, wallHeight, 0.55f, ExpansionDoorHeight, openings, wallMat, headerMat);
    }
}
#endif
