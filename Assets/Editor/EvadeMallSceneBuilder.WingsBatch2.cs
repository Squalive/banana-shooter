#if UNITY_EDITOR
using System;
using Evade;
using TMPro;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private struct WingsBatch2Palette
    {
        // Ring Concourse storefronts & kiosks
        public Material RingAwningTeal;
        public Material RingAwningCoral;
        public Material RingStoreGlass;
        public Material RingTerrazzoTrim;
        // WestCourt (cool slate/blue-steel) & EastCourt (warm limestone/copper)
        public Material WestSlate;
        public Material WestSteelBlue;
        public Material EastLimestone;
        public Material EastCopper;
        // KidsPlayZone (primary foam & tubes)
        public Material KidsFoamBlue;
        public Material KidsFoamOrange;
        public Material KidsTubeRed;
        // BotanicalPlaza (greenhouse iron, stone, moss/foliage, dry pond)
        public Material BotanIronGreen;
        public Material BotanLimestone;
        public Material BotanMoss;
        public Material BotanDryPond;
        // SouthLoadingHub (shipping containers & freight)
        public Material FreightRustRed;
        public Material FreightBlue;
        public Material FreightConcrete;
    }

    private static WingsBatch2Palette CreateOrLoadWingsBatch2Palette()
    {
        return new WingsBatch2Palette
        {
            RingAwningTeal = CreateOrLoadMaterial("B2_RingAwningTeal", new Color(0.30f, 0.66f, 0.72f), 0.24f, 0.06f),
            RingAwningCoral = CreateOrLoadMaterial("B2_RingAwningCoral", new Color(0.86f, 0.48f, 0.44f), 0.24f, 0.04f),
            RingStoreGlass = CreateOrLoadMaterial("B2_RingStoreGlass", new Color(0.40f, 0.48f, 0.56f), 0.55f, 0.15f),
            RingTerrazzoTrim = CreateOrLoadMaterial("B2_RingTerrazzoTrim", new Color(0.74f, 0.70f, 0.64f), 0.26f, 0.04f),

            WestSlate = CreateOrLoadMaterial("B2_WestSlate", new Color(0.58f, 0.64f, 0.72f), 0.24f, 0.08f),
            WestSteelBlue = CreateOrLoadMaterial("B2_WestSteelBlue", new Color(0.40f, 0.64f, 0.80f), 0.40f, 0.40f),
            EastLimestone = CreateOrLoadMaterial("B2_EastLimestone", new Color(0.84f, 0.78f, 0.68f), 0.22f, 0.04f),
            EastCopper = CreateOrLoadMaterial("B2_EastCopper", new Color(0.76f, 0.52f, 0.36f), 0.50f, 0.58f),

            KidsFoamBlue = CreateOrLoadMaterial("B2_KidsFoamBlue", new Color(0.32f, 0.68f, 0.96f), 0.20f, 0.02f),
            KidsFoamOrange = CreateOrLoadMaterial("B2_KidsFoamOrange", new Color(0.98f, 0.64f, 0.28f), 0.20f, 0.02f),
            KidsTubeRed = CreateOrLoadMaterial("B2_KidsTubeRed", new Color(0.94f, 0.36f, 0.38f), 0.30f, 0.08f),

            BotanIronGreen = CreateOrLoadMaterial("B2_BotanIronGreen", new Color(0.38f, 0.58f, 0.46f), 0.32f, 0.40f),
            BotanLimestone = CreateOrLoadMaterial("B2_BotanLimestone", new Color(0.80f, 0.78f, 0.70f), 0.18f, 0.02f),
            BotanMoss = CreateOrLoadMaterial("B2_BotanMoss", new Color(0.36f, 0.62f, 0.36f), 0.12f, 0.0f),
            BotanDryPond = CreateOrLoadMaterial("B2_BotanDryPond", new Color(0.48f, 0.60f, 0.64f), 0.32f, 0.04f),

            FreightRustRed = CreateOrLoadMaterial("B2_FreightRustRed", new Color(0.72f, 0.38f, 0.34f), 0.20f, 0.28f),
            FreightBlue = CreateOrLoadMaterial("B2_FreightBlue", new Color(0.38f, 0.54f, 0.72f), 0.20f, 0.28f),
            FreightConcrete = CreateOrLoadMaterial("B2_FreightConcrete", new Color(0.64f, 0.64f, 0.63f), 0.14f, 0.02f),
        };
    }

    private static void BuildWingsBatch2Zones(Transform geometryParent, Transform propsParent, MallPalette palette)
    {
        WingsBatch2Palette b2 = CreateOrLoadWingsBatch2Palette();

        // 1. All 4 Ring Concourse wings via one shared helper (storefronts on BOTH inner & outer walls)
        BuildRingConcourseWing(geometryParent, propsParent, "NorthRing", EvadeMallLayout.RingConcourseNorthKiosks, walkInIndex: 1, alongX: true, innerWallCoord: EvadeMallLayout.CoreHalfDepthZ + 0.56f, innerWallDir: 1f, innerFacadeCenters: new[] { -88f, -34f, 34f, 88f }, outerWallCoord: EvadeMallLayout.RingOuterNorthZ - 0.46f, outerWallDir: -1f, outerFacadeCenters: new[] { -64f, -14f, 14f, 64f }, palette, b2);
        BuildRingConcourseWing(geometryParent, propsParent, "SouthRing", EvadeMallLayout.RingConcourseSouthKiosks, walkInIndex: 2, alongX: true, innerWallCoord: -(EvadeMallLayout.CoreHalfDepthZ + 0.56f), innerWallDir: -1f, innerFacadeCenters: new[] { -88f, -34f, 34f, 88f }, outerWallCoord: EvadeMallLayout.RingOuterSouthZ + 0.46f, outerWallDir: 1f, outerFacadeCenters: new[] { -64f, -14f, 14f, 64f }, palette, b2);
        BuildRingConcourseWing(geometryParent, propsParent, "WestRing", EvadeMallLayout.RingConcourseWestKiosks, walkInIndex: 0, alongX: false, innerWallCoord: -(EvadeMallLayout.CoreHalfWidthX + 0.56f), innerWallDir: -1f, innerFacadeCenters: new[] { -74f, -28f, 28f, 74f }, outerWallCoord: EvadeMallLayout.RingOuterWestX + 0.46f, outerWallDir: 1f, outerFacadeCenters: new[] { -26f, 16f, 57f }, palette, b2);
        BuildRingConcourseWing(geometryParent, propsParent, "EastRing", EvadeMallLayout.RingConcourseEastKiosks, walkInIndex: 3, alongX: false, innerWallCoord: EvadeMallLayout.CoreHalfWidthX + 0.56f, innerWallDir: 1f, innerFacadeCenters: new[] { -74f, -28f, 28f, 74f }, outerWallCoord: EvadeMallLayout.RingOuterEastX - 0.46f, outerWallDir: -1f, outerFacadeCenters: new[] { -16f, 16f, 57f }, palette, b2);

        // 2. Remaining 5 landmark / themed wings
        BuildWestCourtZone(geometryParent, propsParent, palette, b2);
        BuildEastCourtZone(geometryParent, propsParent, palette, b2);
        BuildKidsPlayZone(geometryParent, propsParent, palette, b2);
        BuildBotanicalPlazaZone(geometryParent, propsParent, palette, b2);
        BuildSouthLoadingHubZone(geometryParent, propsParent, palette, b2);
    }

    private static void BuildExpansionGrapplePods(Transform grappleParent, MallPalette palette)
    {
        // Overhead steel trusses spanning each of the 4 vaulted 23.5m expansion skylight voids (with anti-stand clips)
        BuildGrappleTrussZ(grappleParent, "ExpTruss_WestCourt_W", -170f, -4f, 34f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);
        BuildGrappleTrussZ(grappleParent, "ExpTruss_WestCourt_E", -158f, -4f, 34f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);
        BuildGrappleTrussZ(grappleParent, "ExpTruss_EastCourt_W", 158f, 86f, 124f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);
        BuildGrappleTrussZ(grappleParent, "ExpTruss_EastCourt_E", 170f, 86f, 124f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);
        BuildGrappleTrussZ(grappleParent, "ExpTruss_KidsPlay_W", -170f, -112f, -68f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);
        BuildGrappleTrussZ(grappleParent, "ExpTruss_KidsPlay_E", -158f, -112f, -68f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);
        BuildGrappleTrussX(grappleParent, "ExpTruss_Botanical_C", 40f, 88f, 127f, 21.5f, EvadeMallLayout.ExpansionVaultCeilingY, palette);

        for (int i = 0; i < EvadeMallLayout.ExpansionGrapplePods.Length; i++)
        {
            EvadeMallGrapplePodDef pod = EvadeMallLayout.ExpansionGrapplePods[i];
            float rodBottom = pod.Y + 0.45f;
            float rodHeight = Mathf.Max(0.4f, pod.TrussY - rodBottom);
            CreateBox($"{pod.Name}_Rod", grappleParent, new Vector3(pod.X, rodBottom + rodHeight * 0.5f, pod.Z), new Vector3(0.32f, rodHeight, 0.32f), palette.DarkTrim, LayerDefault, NavAreaNotWalkable);

            GameObject podGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            podGo.name = pod.Name;
            podGo.transform.SetParent(grappleParent, false);
            podGo.transform.position = new Vector3(pod.X, pod.Y, pod.Z);
            podGo.transform.localScale = Vector3.one * 1.15f;
            podGo.layer = LayerGrapple;
            MeshRenderer mr = podGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = palette.GrapplePodEmissive;
            }

            CreateInvisibleBlocker($"{pod.Name}_AntiStand", grappleParent, new Vector3(pod.X, pod.Y + 0.85f, pod.Z), new Vector3(1.1f, 0.9f, 1.1f));
        }
    }

    private static void BuildWingsBatch2Signage(Transform signageParent, MallPalette palette, TMP_FontAsset signFont)
    {
        for (int i = 0; i < EvadeMallLayout.WingsBatch2Signs.Length; i++)
        {
            BuildSignFromDef(signageParent, EvadeMallLayout.WingsBatch2Signs[i], palette, signFont);
        }
    }

    // =========================================================================
    // 1. Shared Ring Concourse Builder (all 4 wings: N, S, W, E)
    // =========================================================================
    private static void BuildRingConcourseWing(
        Transform geometryParent,
        Transform propsParent,
        string wingName,
        EvadeMallRect[] kiosks,
        int walkInIndex,
        bool alongX,
        float innerWallCoord,
        float innerWallDir,
        float[] innerFacadeCenters,
        float outerWallCoord,
        float outerWallDir,
        float[] outerFacadeCenters,
        MallPalette palette,
        WingsBatch2Palette b2)
    {
        GameObject geom = new GameObject($"Zone_{wingName}");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject($"Props_{wingName}");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // Center-line kiosks, planters & 1 walk-in 2-exit inline booth per wing
            for (int i = 0; i < kiosks.Length; i++)
            {
                EvadeMallRect k = kiosks[i];
                Material awningMat = (i + f) % 2 == 0 ? b2.RingAwningTeal : b2.RingAwningCoral;
                if (i == walkInIndex)
                {
                    BuildWalkInKioskBooth(geom.transform, props.transform, $"{wingName}_WalkIn_F{f}", k, alongX, fy, b2.RingTerrazzoTrim, awningMat, palette.DarkTrim);
                }
                else if (i % 2 == 0)
                {
                    // Low freestanding mall kiosk with overhead canopy (visual canopy high at 4.6m, no climbable roof)
                    BuildAisleRow(geom.transform, props.transform, $"{wingName}_Kiosk_F{f}_{i}", k, fy, height: 1.15f, b2.RingTerrazzoTrim, awningMat, palette.BrushedSteel);
                    CreateVisualBox($"{wingName}_KioskCanopy_F{f}_{i}", props.transform, new Vector3(k.CenterX, fy + 4.8f, k.CenterZ), new Vector3(k.SizeX + 0.6f, 0.35f, k.SizeZ + 0.6f), awningMat);
                }
                else
                {
                    // Low terrazzo planter bench island (0.85m cover + visual foliage)
                    BuildAisleRow(geom.transform, props.transform, $"{wingName}_Planter_F{f}_{i}", k, fy, height: 0.85f, palette.PlanterBase, b2.BotanMoss, b2.RingTerrazzoTrim);
                }
            }

            // Protruding shuttered & glazed storefront facades with projecting awnings on BOTH inner and outer walls
            BuildRingStorefrontFacades(props.transform, $"{wingName}_InnerStore_F{f}", alongX, innerWallCoord, innerWallDir, innerFacadeCenters, fy, f, palette, b2);
            BuildRingStorefrontFacades(props.transform, $"{wingName}_OuterStore_F{f}", alongX, outerWallCoord, outerWallDir, outerFacadeCenters, fy, f + 1, palette, b2);
        }
    }

    private static void BuildRingStorefrontFacades(
        Transform propsParent,
        string prefix,
        bool alongX,
        float wallCoord,
        float intoConcourseSign,
        float[] centers,
        float floorY,
        int paritySeed,
        MallPalette palette,
        WingsBatch2Palette b2)
    {
        const float storeWidth = 14.0f;
        float awningCoord = wallCoord + intoConcourseSign * 0.34f;
        float pilasterCoord = wallCoord + intoConcourseSign * 0.14f;

        for (int s = 0; s < centers.Length; s++)
        {
            float c = centers[s];
            bool shuttered = (s + paritySeed) % 2 == 0;
            Material paneMat = shuttered ? palette.StoreGrateMetal : b2.RingStoreGlass;
            Material bandMat = (s + paritySeed) % 2 == 0 ? b2.RingAwningTeal : b2.RingAwningCoral;

            Vector3 panePos = alongX ? new Vector3(c, floorY + 2.15f, wallCoord) : new Vector3(wallCoord, floorY + 2.15f, c);
            Vector3 paneScale = alongX ? new Vector3(storeWidth, 4.1f, 0.32f) : new Vector3(0.32f, 4.1f, storeWidth);
            Vector3 bandPos = alongX ? new Vector3(c, floorY + 4.75f, awningCoord) : new Vector3(awningCoord, floorY + 4.75f, c);
            Vector3 bandScale = alongX ? new Vector3(storeWidth + 1.0f, 1.05f, 0.85f) : new Vector3(0.85f, 1.05f, storeWidth + 1.0f);

            CreateVisualBox($"{prefix}_{s}_Pane", propsParent, panePos, paneScale, paneMat);
            CreateVisualBox($"{prefix}_{s}_Header", propsParent, bandPos, bandScale, bandMat);

            for (int side = -1; side <= 1; side += 2)
            {
                float pc = c + side * (storeWidth * 0.5f + 0.25f);
                Vector3 pilPos = alongX ? new Vector3(pc, floorY + 2.55f, pilasterCoord) : new Vector3(pilasterCoord, floorY + 2.55f, pc);
                Vector3 pilScale = alongX ? new Vector3(0.55f, 5.1f, 0.45f) : new Vector3(0.45f, 5.1f, 0.55f);
                CreateVisualBox($"{prefix}_{s}_Pil{(side > 0 ? "B" : "A")}", propsParent, pilPos, pilScale, palette.BrushedSteel);
            }
        }
    }

    private static void BuildWalkInKioskBooth(
        Transform geomParent,
        Transform propsParent,
        string name,
        EvadeMallRect r,
        bool alongX,
        float floorY,
        Material wallMat,
        Material awningMat,
        Material trimMat)
    {
        // Two flanking end piers creating a wide walk-through 2-exit inline shop with overhead soffit + anti-stand clip
        const float boothH = 2.8f;
        const float pierThickness = 0.6f;
        if (alongX)
        {
            CreateBox(name + "_PierW", geomParent, new Vector3(r.MinX + pierThickness * 0.5f, floorY + boothH * 0.5f, r.CenterZ), new Vector3(pierThickness, boothH, r.SizeZ), wallMat, LayerDefault, NavAreaNotWalkable);
            CreateBox(name + "_PierE", geomParent, new Vector3(r.MaxX - pierThickness * 0.5f, floorY + boothH * 0.5f, r.CenterZ), new Vector3(pierThickness, boothH, r.SizeZ), wallMat, LayerDefault, NavAreaNotWalkable);
        }
        else
        {
            CreateBox(name + "_PierS", geomParent, new Vector3(r.CenterX, floorY + boothH * 0.5f, r.MinZ + pierThickness * 0.5f), new Vector3(r.SizeX, boothH, pierThickness), wallMat, LayerDefault, NavAreaNotWalkable);
            CreateBox(name + "_PierN", geomParent, new Vector3(r.CenterX, floorY + boothH * 0.5f, r.MaxZ - pierThickness * 0.5f), new Vector3(r.SizeX, boothH, pierThickness), wallMat, LayerDefault, NavAreaNotWalkable);
        }

        // Overhead booth fascia + anti-stand clip up to ceiling so nobody can perch on top of the booth
        CreateVisualBox(name + "_Fascia", propsParent, new Vector3(r.CenterX, floorY + boothH + 0.35f, r.CenterZ), new Vector3(r.SizeX + 0.3f, 0.7f, r.SizeZ + 0.3f), awningMat);
        CreateVisualBox(name + "_Trim", propsParent, new Vector3(r.CenterX, floorY + boothH + 0.75f, r.CenterZ), new Vector3(r.SizeX + 0.4f, 0.14f, r.SizeZ + 0.4f), trimMat);
        float clipBottom = floorY + boothH;
        float clipH = 7.0f - boothH;
        CreateInvisibleBlocker(name + "_AntiStand", geomParent, new Vector3(r.CenterX, clipBottom + clipH * 0.5f, r.CenterZ), new Vector3(r.SizeX + 0.2f, clipH, r.SizeZ + 0.2f));
    }

    // =========================================================================
    // 2. WestCourt (X: -200..-128, Z: -30..60, void [-180..-148] x [-4..34])
    // =========================================================================
    private static void BuildWestCourtZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch2Palette b2)
    {
        GameObject geom = new GameObject("Zone_WestCourt");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_WestCourt");
        props.transform.SetParent(propsParent, false);

        BuildSkylightCourtColumns(geom.transform, props.transform, "WestCourt", EvadeMallLayout.ExpansionSkylightVoids[0], EvadeMallLayout.ExpansionVaultCeilingY, b2.WestSlate, b2.WestSteelBlue);

        // Ground-floor twin landmarks flanking the central spawn plaza at (-164, 15)
        // South dry tiered fountain
        EvadeMallRect ftn = EvadeMallLayout.WestCourtCenterpieces[0];
        BuildAisleRow(geom.transform, props.transform, "WestCourt_FountainBasin", ftn, EvadeMallLayout.GroundFloorY, height: 0.95f, b2.WestSlate, b2.BotanDryPond, b2.WestSteelBlue);
        CreateVisualBox("WestCourt_FountainTier", props.transform, new Vector3(ftn.CenterX, 1.35f, ftn.CenterZ), new Vector3(3.4f, 0.75f, 3.4f), b2.WestSlate);

        // North sculptural clock/directory kiosk (low 1.15m base + slim full-height visual spire)
        EvadeMallRect kiosk = EvadeMallLayout.WestCourtCenterpieces[1];
        BuildCounterIsland(geom.transform, props.transform, "WestCourt_ClockKiosk", kiosk, EvadeMallLayout.GroundFloorY, b2.WestSlate, b2.WestSteelBlue, palette.BrushedSteel);

        // Gallery planter/bench islands on all 3 floors
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            for (int i = 0; i < EvadeMallLayout.WestCourtGalleryPlanters.Length; i++)
            {
                BuildAisleRow(geom.transform, props.transform, $"WestCourt_Planter_F{f}_{i}", EvadeMallLayout.WestCourtGalleryPlanters[i], floorYs[f], height: 0.95f, b2.WestSlate, b2.BotanMoss, b2.WestSteelBlue);
            }
        }
    }

    // =========================================================================
    // 3. EastCourt (X: 128..200, Z: 60..150, void [148..180] x [86..124])
    // =========================================================================
    private static void BuildEastCourtZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch2Palette b2)
    {
        GameObject geom = new GameObject("Zone_EastCourt");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_EastCourt");
        props.transform.SetParent(propsParent, false);

        BuildSkylightCourtColumns(geom.transform, props.transform, "EastCourt", EvadeMallLayout.ExpansionSkylightVoids[2], EvadeMallLayout.ExpansionVaultCeilingY, b2.EastLimestone, b2.EastCopper);

        // Ground-floor grand central directory rotunda & dry fountain basin at (164, 105)
        EvadeMallRect rotunda = EvadeMallLayout.EastCourtCenterpieces[0];
        BuildAisleRow(geom.transform, props.transform, "EastCourt_RotundaBase", rotunda, EvadeMallLayout.GroundFloorY, height: 1.15f, b2.EastLimestone, b2.BotanDryPond, b2.EastCopper);
        CreateVisualBox("EastCourt_RotundaLantern", props.transform, new Vector3(rotunda.CenterX, 5.8f, rotunda.CenterZ), new Vector3(6.5f, 0.9f, 6.5f), b2.EastCopper);

        // Gallery planter islands on all 3 floors (clear of spawns)
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            for (int i = 0; i < EvadeMallLayout.EastCourtGalleryPlanters.Length; i++)
            {
                BuildAisleRow(geom.transform, props.transform, $"EastCourt_Planter_F{f}_{i}", EvadeMallLayout.EastCourtGalleryPlanters[i], floorYs[f], height: 0.95f, b2.EastLimestone, b2.BotanMoss, b2.EastCopper);
            }
        }
    }

    // =========================================================================
    // 4. KidsPlayZone (X: -200..-128, Z: -150..-30, void [-180..-148] x [-112..-68])
    // =========================================================================
    private static void BuildKidsPlayZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch2Palette b2)
    {
        GameObject geom = new GameObject("Zone_KidsPlayZone");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_KidsPlayZone");
        props.transform.SetParent(propsParent, false);

        // Patchwork foam mat visual floor under the open play court
        CreateVisualBox("KidsPlay_FoamFloor", props.transform, new Vector3(-164f, 0.02f, -90f), new Vector3(32f, 0.04f, 44f), b2.KidsFoamBlue);

        // Giant 3-Tier Climbable Play Structure (LayerGround + NavAreaWalkable => 100% bot-reachable!)
        // Tier 1: Mid-Deck at Y = 3.5m (14 x 14m, bright cyan)
        CreateBox("KidsPlay_MidDeck", geom.transform, new Vector3(-164f, EvadeMallLayout.MidSubLevelY - 0.25f, -90f), new Vector3(14f, 0.5f, 14f), palette.PlayDeckCyan, LayerGround, NavAreaWalkable);

        // Tier 2: Upper Skybridge Deck at Y = 10.5m (12 x 8m, bright magenta)
        CreateBox("KidsPlay_UpperBridge", geom.transform, new Vector3(-164f, EvadeMallLayout.GarageTopDeckY - 0.25f, -90f), new Vector3(12f, 0.5f, 8f), palette.PlayDeckMagenta, LayerGround, NavAreaWalkable);

        // All 6 bot-navigable ramps connecting Ground <-> 3.5m <-> L2 (7.0m) <-> 10.5m <-> L3 (14.0m)
        for (int i = 0; i < EvadeMallLayout.KidsPlayStructureRamps.Length; i++)
        {
            BuildRampFromDef(geom.transform, EvadeMallLayout.KidsPlayStructureRamps[i], palette);
        }

        // 4 Bright vertical play-tower support tubes (full height 0..14.5m framing the structure)
        Vector2[] towerPosts =
        {
            new Vector2(-170.5f, -83.5f),
            new Vector2(-157.5f, -83.5f),
            new Vector2(-170.5f, -96.5f),
            new Vector2(-157.5f, -96.5f),
        };
        for (int i = 0; i < towerPosts.Length; i++)
        {
            CreateVisualCylinder($"KidsPlay_Tube_{i:00}", props.transform, new Vector3(towerPosts[i].x, 7.2f, towerPosts[i].y), new Vector3(0.75f, 7.2f, 0.75f), i % 2 == 0 ? b2.KidsTubeRed : palette.PlayDeckYellow);
        }

        // Low soft-play foam cover islands on North & South balconies across all 3 floors
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            for (int i = 0; i < EvadeMallLayout.KidsPlayBalconyBlocks.Length; i++)
            {
                BuildAisleRow(geom.transform, props.transform, $"KidsPlay_FoamBlock_F{f}_{i}", EvadeMallLayout.KidsPlayBalconyBlocks[i], floorYs[f], height: 1.05f, i % 2 == 0 ? b2.KidsFoamOrange : b2.KidsFoamBlue, palette.PlayDeckYellow, b2.KidsTubeRed);
            }
        }
    }

    // =========================================================================
    // 5. BotanicalPlaza (X: 0..128, Z: 104..150, void [40..88] x [117..137])
    // =========================================================================
    private static void BuildBotanicalPlazaZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch2Palette b2)
    {
        GameObject geom = new GameObject("Zone_BotanicalPlaza");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_BotanicalPlaza");
        props.transform.SetParent(propsParent, false);

        // Conservatory green-iron arch columns framing the 48x20m skylight void
        float[] archXs = { 40f, 64f, 88f };
        float[] archZs = { 116.4f, 137.6f };
        float vaultH = EvadeMallLayout.ExpansionVaultCeilingY;
        for (int ix = 0; ix < archXs.Length; ix++)
        {
            for (int iz = 0; iz < archZs.Length; iz++)
            {
                CreateBox($"Botan_Col_{ix}_{iz}", geom.transform, new Vector3(archXs[ix], vaultH * 0.5f, archZs[iz]), new Vector3(0.9f, vaultH, 0.9f), b2.BotanIronGreen, LayerDefault, NavAreaNotWalkable);
            }

            // Overhead conservatory arch rib spanning Z across the skylight
            CreateVisualBox($"Botan_ArchRib_{ix}", props.transform, new Vector3(archXs[ix], vaultH - 0.8f, 127f), new Vector3(0.55f, 0.75f, 22f), b2.BotanIronGreen);
        }

        // Ground-floor split dry koi pond & stepped limestone garden beds (6m central bridge through X=64)
        for (int i = 0; i < EvadeMallLayout.BotanicalGroundGardens.Length; i++)
        {
            EvadeMallRect g = EvadeMallLayout.BotanicalGroundGardens[i];
            BuildAisleRow(geom.transform, props.transform, $"Botan_KoiBed_{i:00}", g, EvadeMallLayout.GroundFloorY, height: 0.85f, b2.BotanLimestone, b2.BotanDryPond, b2.BotanIronGreen);
            CreateVisualBox($"Botan_Foliage_{i:00}", props.transform, new Vector3(g.CenterX, 1.35f, g.CenterZ), new Vector3(g.SizeX * 0.5f, 0.9f, g.SizeZ * 0.5f), b2.BotanMoss);
        }

        // West & East terraced planter beds + open garden cafe counters on all 3 floors
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            for (int i = 0; i < EvadeMallLayout.BotanicalGalleryPlanters.Length; i++)
            {
                BuildAisleRow(geom.transform, props.transform, $"Botan_Planter_F{f}_{i:00}", EvadeMallLayout.BotanicalGalleryPlanters[i], fy, height: 0.95f, b2.BotanLimestone, b2.BotanMoss, b2.BotanIronGreen);
            }

            // Open garden cafe counter on West & East north-edge alcoves (zero enclosing walls -> zero dead ends)
            BuildCounterIsland(geom.transform, props.transform, $"Botan_CafeW_F{f}", new EvadeMallRect(24f, 36f, 143.5f, 145.5f), fy, b2.BotanLimestone, b2.BotanIronGreen, b2.BotanMoss);
            BuildCounterIsland(geom.transform, props.transform, $"Botan_CafeE_F{f}", new EvadeMallRect(92f, 104f, 143.5f, 145.5f), fy, b2.BotanLimestone, b2.BotanIronGreen, b2.BotanMoss);
        }
    }

    // =========================================================================
    // 6. SouthLoadingHub (X: 0..128, Z: -150..-104, 3 floors)
    // =========================================================================
    private static void BuildSouthLoadingHubZone(Transform geometryParent, Transform propsParent, MallPalette palette, WingsBatch2Palette b2)
    {
        GameObject geom = new GameObject("Zone_SouthLoadingHub");
        geom.transform.SetParent(geometryParent, false);
        GameObject props = new GameObject("Props_SouthLoadingHub");
        props.transform.SetParent(propsParent, false);

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // 2 Corrugated shipping containers (2.8m tall sightline breakers with anti-stand ceiling clips => zero cheese perches)
            for (int i = 0; i < EvadeMallLayout.SouthLoadingContainers.Length; i++)
            {
                EvadeMallRect c = EvadeMallLayout.SouthLoadingContainers[i];
                Material mat = i % 2 == 0 ? b2.FreightRustRed : b2.FreightBlue;
                const float ch = 2.8f;
                CreateBox($"SouthHub_Container_F{f}_{i:00}", geom.transform, new Vector3(c.CenterX, fy + ch * 0.5f, c.CenterZ), new Vector3(c.SizeX, ch, c.SizeZ), mat, LayerDefault, NavAreaNotWalkable);
                CreateVisualBox($"SouthHub_ContainerStripe_F{f}_{i:00}", props.transform, new Vector3(c.CenterX, fy + ch - 0.35f, c.CenterZ), new Vector3(c.SizeX + 0.12f, 0.25f, c.SizeZ + 0.12f), palette.GarageYellowStripe);
                CreateInvisibleBlocker($"SouthHub_ContainerClip_F{f}_{i:00}", geom.transform, new Vector3(c.CenterX, fy + ch + (7.0f - ch) * 0.5f, c.CenterZ), new Vector3(c.SizeX + 0.1f, 7.0f - ch, c.SizeZ + 0.1f));
            }

            // 2 Open-ended South Dispatch & Freight Office sub-rooms (each with 2 wide 6m doors)
            BuildSubRoomPartitionX(geom.transform, $"SouthHub_DispatchW_F{f}", -139f, 38f, 60f, fy, 7.0f, 43f, 55f, 6.0f, b2.FreightConcrete, palette.GarageYellowStripe);
            BuildSubRoomPartitionX(geom.transform, $"SouthHub_DispatchE_F{f}", -139f, 68f, 90f, fy, 7.0f, 73f, 85f, 6.0f, b2.FreightConcrete, palette.GarageYellowStripe);

            // 4 Low freight pallet staging islands (clear of Z=-104 doors & central spawn at 64,-127)
            for (int i = 0; i < EvadeMallLayout.SouthLoadingPalletIslands.Length; i++)
            {
                BuildAisleRow(geom.transform, props.transform, $"SouthHub_Pallet_F{f}_{i:00}", EvadeMallLayout.SouthLoadingPalletIslands[i], fy, height: 1.2f, palette.PalletWood, b2.FreightConcrete, palette.GarageYellowStripe);
            }

            // 6 Flush visual semi-trailer dock doors along the South exterior wall (ground floor only)
            if (f == 0)
            {
                float[] dockXs = { 16f, 32f, 48f, 80f, 96f, 112f };
                for (int d = 0; d < dockXs.Length; d++)
                {
                    CreateVisualBox($"SouthHub_DockDoor_F{f}_{d:00}", props.transform, new Vector3(dockXs[d], fy + 2.4f, -149.55f), new Vector3(5.6f, 4.6f, 0.3f), palette.LoadingDockDoor);
                    CreateVisualBox($"SouthHub_DockStripe_F{f}_{d:00}", props.transform, new Vector3(dockXs[d], fy + 4.85f, -149.45f), new Vector3(6.0f, 0.32f, 0.36f), palette.GarageYellowStripe);
                }
            }
        }
    }

    private static void BuildSkylightCourtColumns(
        Transform geomParent,
        Transform propsParent,
        string prefix,
        EvadeMallRect voidRect,
        float ceilingY,
        Material colMat,
        Material capMat)
    {
        float[] xs = { voidRect.MinX - 1.0f, voidRect.MaxX + 1.0f };
        float[] zs = { voidRect.MinZ - 1.0f, voidRect.MaxZ + 1.0f };
        for (int ix = 0; ix < xs.Length; ix++)
        {
            for (int iz = 0; iz < zs.Length; iz++)
            {
                CreateBox($"{prefix}_Col_{ix}_{iz}", geomParent, new Vector3(xs[ix], ceilingY * 0.5f, zs[iz]), new Vector3(1.1f, ceilingY, 1.1f), colMat, LayerDefault, NavAreaNotWalkable);
                CreateVisualBox($"{prefix}_ColCap_{ix}_{iz}", propsParent, new Vector3(xs[ix], ceilingY - 0.7f, zs[iz]), new Vector3(2.2f, 0.65f, 2.2f), capMat);
            }
        }
    }
}
#endif
