#if UNITY_EDITOR
using System;
using Evade;
using TMPro;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private static readonly string[] FictionalMallStoreNames =
    {
        "SOLAR SHOES",
        "ORBIT BOOKS",
        "VELVET VIDEO",
        "PEAK COFFEE",
        "NEON THREADS",
        "CYBER RECORDS",
        "MARBLE JEWELERS",
        "RETRO SPORTS",
        "TROPIC JUICE",
        "QUARTZ WATCHES",
        "CLOUD BAKERY",
        "METRO OPTICS",
        "CREST APPAREL",
        "PULSE AUDIO",
        "NOVA TOYS",
        "ECHO STATIONERY",
        "DRIFT SURF",
        "HARBOR LINENS",
        "APEX SNEAKERS",
        "FLORA HOME",
        "TERRA LUGGAGE",
        "KINETIC GEAR",
        "GILDED GIFTS",
        "PRISM BEAUTY",
        "GLACIER GELATO",
        "STARLIGHT GAMES",
        "COPPER KITCHEN",
        "SUMMIT OUTDOOR",
    };

    /// <summary>
    /// Content Pass: populates Central Atrium, Core Concourses (North/West/East), and all 4 Ring Concourses
    /// (L1-L3) with continuous rich storefront bays, escalator step/balustrade overlays, mall benches + bins,
    /// rounded-foliage planters, kiosk vitrine upgrades, ceiling light strips, hanging banners, and wall-edge debris.
    /// Does NOT touch lighting or NavMesh configuration.
    /// </summary>
    private static void BuildConcourseAndAtriumContentPass(
        Transform geometryParent,
        Transform propsParent,
        Transform signageParent,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        GameObject geomRoot = new GameObject("ContentPass_Colliders");
        geomRoot.transform.SetParent(geometryParent, false);
        GameObject propsRoot = new GameObject("ContentPass_Props");
        propsRoot.transform.SetParent(propsParent, false);
        GameObject signRoot = new GameObject("ContentPass_Signage");
        signRoot.transform.SetParent(signageParent, false);

        Material awningTeal = CreateOrLoadMaterial("Content_AwningTeal", new Color(0.18f, 0.56f, 0.58f), 0.35f, 0.05f);
        Material awningCoral = CreateOrLoadMaterial("Content_AwningCoral", new Color(0.76f, 0.35f, 0.28f), 0.35f, 0.05f);
        Material awningGold = CreateOrLoadMaterial("Content_AwningGold", new Color(0.74f, 0.56f, 0.22f), 0.35f, 0.05f);
        Material awningPlum = CreateOrLoadMaterial("Content_AwningPlum", new Color(0.46f, 0.28f, 0.58f), 0.35f, 0.05f);
        Material[] awningMats = { awningTeal, awningCoral, awningGold, awningPlum };

        Material storeGlass = CreateOrLoadMaterial("B2_RingStoreGlass", new Color(0.40f, 0.48f, 0.56f), 0.55f, 0.15f);
        Material foliageDark = CreateOrLoadMaterial("Content_FoliageDeep", new Color(0.18f, 0.40f, 0.20f), 0.22f, 0f);
        Material foliageBright = CreateOrLoadMaterial("Content_FoliageBright", new Color(0.26f, 0.50f, 0.24f), 0.25f, 0f);

        System.Random rng = new System.Random(20260401);
        int storeIdx = 0;

        // 1. Escalator visual overlays on all 4 Atrium escalators + all 8 Ring Concourse escalators
        for (int i = 0; i < 4 && i < EvadeMallLayout.AllRamps.Length; i++)
        {
            AddEscalatorOverlay(propsRoot.transform, EvadeMallLayout.AllRamps[i], palette);
        }

        for (int i = 0; i < 8 && i < EvadeMallLayout.ExpansionRamps.Length; i++)
        {
            AddEscalatorOverlay(propsRoot.transform, EvadeMallLayout.ExpansionRamps[i], palette);
        }

        // 2. Storefront signboards on the 12 Core Concourse storefronts
        AddCoreStorefrontSignboards(propsRoot.transform, signRoot.transform, palette, signFont);

        // 3. Central Atrium dressing (L1 & L2)
        DressCentralAtrium(geomRoot.transform, propsRoot.transform, rng, awningMats, foliageDark, foliageBright, palette);

        // 4. Core Concourses dressing (North, West, East - L1 & L2)
        DressCoreConcourses(geomRoot.transform, propsRoot.transform, rng, awningMats, foliageDark, foliageBright, palette);

        // 5. All 4 Ring Concourses (L1, L2, L3): rich storefront bays + benches/bins + rounded planters + kiosks + lights + banners + debris
        DressAllFourRingConcourses(
            geomRoot.transform,
            propsRoot.transform,
            signRoot.transform,
            rng,
            ref storeIdx,
            awningMats,
            storeGlass,
            foliageDark,
            foliageBright,
            palette,
            signFont);
    }

    private static void AddCoreStorefrontSignboards(
        Transform propsParent,
        Transform signageParent,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        for (int i = 0; i < EvadeMallLayout.Storefronts.Length; i++)
        {
            EvadeMallStorefrontDef store = EvadeMallLayout.Storefronts[i];
            EvadeMallRect b = store.Bounds;
            bool isNorthWingStore = b.MinZ >= 28f;

            float wallHeight = store.FloorIndex == 0 ? 6.4f : 7.0f;
            float signY = store.FloorY + wallHeight - 0.92f;
            float signW = Mathf.Clamp((isNorthWingStore ? b.SizeZ : b.SizeX) - 3.5f, 4.5f, 9.0f);
            float signH = 0.85f;

            Vector3 backingPos;
            Vector3 backingScale;
            Vector3 txtPos;
            float yaw;

            if (isNorthWingStore)
            {
                bool isWestSide = b.CenterX < 0f;
                float frontWallX = isWestSide ? b.MaxX : b.MinX;
                float signDir = isWestSide ? 1f : -1f;
                backingPos = new Vector3(frontWallX + signDir * 0.48f, signY, b.CenterZ);
                backingScale = new Vector3(0.16f, signH, signW);
                txtPos = new Vector3(frontWallX + signDir * 0.58f, signY, b.CenterZ);
                yaw = isWestSide ? -90f : 90f;
            }
            else
            {
                bool isNorthSide = b.CenterZ > 0f;
                float frontWallZ = isNorthSide ? b.MinZ : b.MaxZ;
                float signDir = isNorthSide ? -1f : 1f;
                backingPos = new Vector3(b.CenterX, signY, frontWallZ + signDir * 0.48f);
                backingScale = new Vector3(signW, signH, 0.16f);
                txtPos = new Vector3(b.CenterX, signY, frontWallZ + signDir * 0.58f);
                yaw = isNorthSide ? 0f : 180f;
            }

            string cleanName = store.Name.Replace(" ", "_").Replace("&", "And");
            CreateVisualBox($"CoreStoreSignBacking_{i}_{cleanName}", propsParent, backingPos, backingScale, palette.SignBackingDark);

            GameObject textGo = new GameObject($"CoreStoreSignText_{i}_{cleanName}");
            textGo.transform.SetParent(signageParent, false);
            textGo.transform.position = txtPos;
            textGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            if (signFont != null)
            {
                tmp.font = signFont;
            }

            tmp.text = store.Name.ToUpperInvariant();
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 3.0f;
            tmp.fontSizeMax = 5.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            tmp.rectTransform.sizeDelta = new Vector2(signW - 0.5f, signH - 0.14f);
        }
    }

    private static void DressCentralAtrium(
        Transform geomParent,
        Transform propsParent,
        System.Random rng,
        Material[] awningMats,
        Material foliageDark,
        Material foliageBright,
        MallPalette palette)
    {
        // Ground-floor perimeter benches + bins + rounded planters around Atrium plaza (leaving wide center around fountain & escalators)
        Vector3[] atriumBenchesL1 =
        {
            new Vector3(-16f, 0f, 9f),
            new Vector3(16f, 0f, 9f),
            new Vector3(-16f, 0f, -9f),
            new Vector3(16f, 0f, -9f),
            new Vector3(-29f, 0f, 22f),
            new Vector3(29f, 0f, 22f),
            new Vector3(-29f, 0f, -22f),
            new Vector3(29f, 0f, -22f),
        };

        for (int i = 0; i < atriumBenchesL1.Length; i++)
        {
            Vector3 p = atriumBenchesL1[i];
            if (IsPropClearOfNavigationAndSpawns(p.x, p.z, EvadeMallLayout.GroundFloorY, 1.8f, 1.0f))
            {
                AddMallBenchCluster(geomParent, propsParent, $"AtriumBench_L1_{i:00}", p, alongX: true, EvadeMallLayout.GroundFloorY, addTrashBin: i % 2 == 0, palette);
            }
        }

        // Rounded foliage toppers on the 4 existing Atrium planter islands (purely visual canopy puffs)
        for (int i = 0; i < EvadeMallLayout.AtriumPlanterIslands.Length; i++)
        {
            EvadeMallRect p = EvadeMallLayout.AtriumPlanterIslands[i];
            Material fMat = i % 2 == 0 ? foliageDark : foliageBright;
            CreateVisualCylinder($"AtriumPlanterStem_{i}", propsParent, new Vector3(p.CenterX, 1.55f, p.CenterZ), new Vector3(0.28f, 0.72f, 0.28f), palette.PalletWood);
            CreateVisualFoliagePuff($"AtriumPlanterPuffMain_{i}", propsParent, new Vector3(p.CenterX, 2.55f, p.CenterZ), new Vector3(1.55f, 1.20f, 1.55f), fMat);
            CreateVisualFoliagePuff($"AtriumPlanterPuffA_{i}", propsParent, new Vector3(p.CenterX - 0.85f, 2.10f, p.CenterZ + 0.45f), new Vector3(1.05f, 0.88f, 1.05f), foliageBright);
            CreateVisualFoliagePuff($"AtriumPlanterPuffB_{i}", propsParent, new Vector3(p.CenterX + 0.85f, 2.15f, p.CenterZ - 0.45f), new Vector3(1.00f, 0.84f, 1.00f), foliageDark);
        }

        // Upper-floor mezzanine walkway benches + corner rounded planters
        Vector3[] atriumBenchesL2 =
        {
            new Vector3(-28f, 0f, 11f),
            new Vector3(28f, 0f, 11f),
            new Vector3(-28f, 0f, -11f),
            new Vector3(28f, 0f, -11f),
            new Vector3(-12f, 0f, 23.5f),
            new Vector3(12f, 0f, 23.5f),
            new Vector3(-12f, 0f, -23.5f),
            new Vector3(12f, 0f, -23.5f),
        };

        for (int i = 0; i < atriumBenchesL2.Length; i++)
        {
            Vector3 p = atriumBenchesL2[i];
            bool alongX = Mathf.Abs(p.z) > 18f;
            if (IsPropClearOfNavigationAndSpawns(p.x, p.z, EvadeMallLayout.UpperFloorY, alongX ? 1.8f : 0.9f, alongX ? 0.9f : 1.8f))
            {
                AddMallBenchCluster(geomParent, propsParent, $"AtriumBench_L2_{i:00}", p, alongX, EvadeMallLayout.UpperFloorY, addTrashBin: i % 2 == 1, palette);
            }
        }

        // Atrium hanging banners around upper skylight ring (high overhead, purely visual)
        float[] bannerXs = { -20f, 0f, 20f };
        for (int i = 0; i < bannerXs.Length; i++)
        {
            Material matN = awningMats[i % awningMats.Length];
            Material matS = awningMats[(i + 2) % awningMats.Length];
            AddHangingBanner(propsParent, $"AtriumBanner_N_{i}", new Vector3(bannerXs[i], 0f, 18.5f), faceAlongX: false, EvadeMallLayout.UpperFloorY, EvadeMallLayout.AtriumCeilingY, matN, palette);
            AddHangingBanner(propsParent, $"AtriumBanner_S_{i}", new Vector3(bannerXs[i], 0f, -18.5f), faceAlongX: false, EvadeMallLayout.UpperFloorY, EvadeMallLayout.AtriumCeilingY, matS, palette);
        }

        // Subtle edge debris near Atrium corners (visual only)
        Vector3[] atriumDebris =
        {
            new Vector3(-31.5f, 0f, 25.0f),
            new Vector3(31.5f, 0f, -25.0f),
            new Vector3(-31.5f, 0f, -25.0f),
        };
        for (int i = 0; i < atriumDebris.Length; i++)
        {
            AddScatteredDebrisCluster(propsParent, $"AtriumDebris_{i}", atriumDebris[i], EvadeMallLayout.GroundFloorY, rng, palette);
        }
    }

    private static void DressCoreConcourses(
        Transform geomParent,
        Transform propsParent,
        System.Random rng,
        Material[] awningMats,
        Material foliageDark,
        Material foliageBright,
        MallPalette palette)
    {
        // Upgrade existing freestanding Core Concourse kiosks with glass display vitrines & steel stanchions
        for (int i = 0; i < EvadeMallLayout.ConcourseKiosks.Length; i++)
        {
            AddKioskDisplayUpgrade(propsParent, $"CoreKioskUp_{i:00}", EvadeMallLayout.ConcourseKiosks[i], EvadeMallLayout.GroundFloorY, awningMats[i % awningMats.Length], palette);
        }

        // North Concourse (X in [-14..14], Z in [28..78]): benches/planters along X = +-11.4m (keeps >= 19m central lane!)
        float[] northZs = { 36f, 48f, 60f, 72f };
        for (int i = 0; i < northZs.Length; i++)
        {
            float z = northZs[i];
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 11.4f;
                if (IsPropClearOfNavigationAndSpawns(x, z, EvadeMallLayout.GroundFloorY, 1.1f, 1.8f))
                {
                    if ((i + (side > 0 ? 1 : 0)) % 2 == 0)
                    {
                        AddMallBenchCluster(geomParent, propsParent, $"NorthConcBench_L1_{i}_{(side > 0 ? "E" : "W")}", new Vector3(x, 0f, z), alongX: false, EvadeMallLayout.GroundFloorY, addTrashBin: true, palette);
                    }
                    else
                    {
                        AddMallRoundedPlanter(geomParent, propsParent, $"NorthConcPlanter_L1_{i}_{(side > 0 ? "E" : "W")}", new Vector3(x, 0f, z), EvadeMallLayout.GroundFloorY, 1.8f, 2.2f, palette, i % 2 == 0 ? foliageDark : foliageBright);
                    }
                }
            }

            // Ceiling light strips & hanging banners along North Concourse vault
            AddCeilingLightStrip(propsParent, $"NorthConcLight_{i}", new Vector3(0f, EvadeMallLayout.ConcourseVaultCeilingY - 0.12f, z), 7.5f, alongX: false, palette);
            if (i % 2 == 0)
            {
                AddHangingBanner(propsParent, $"NorthConcBanner_{i}", new Vector3(0f, 0f, z + 4f), faceAlongX: false, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ConcourseVaultCeilingY, awningMats[i % awningMats.Length], palette);
            }
        }

        // West & East Concourses (X in [-96..-34] and [34..96], Z in [-10..10]): props along Z = +-7.6m (keeps >= 12m central lane!)
        float[] wingXs = { -88f, -74f, -60f, -46f, 46f, 60f, 74f, 88f };
        for (int i = 0; i < wingXs.Length; i++)
        {
            float x = wingXs[i];
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 7.6f;
                if (IsPropClearOfNavigationAndSpawns(x, z, EvadeMallLayout.GroundFloorY, 1.8f, 1.0f))
                {
                    if ((i + (side > 0 ? 1 : 0)) % 2 == 0)
                    {
                        AddMallBenchCluster(geomParent, propsParent, $"WEConcBench_L1_{i}_{(side > 0 ? "N" : "S")}", new Vector3(x, 0f, z), alongX: true, EvadeMallLayout.GroundFloorY, addTrashBin: i % 2 == 0, palette);
                    }
                    else
                    {
                        AddMallRoundedPlanter(geomParent, propsParent, $"WEConcPlanter_L1_{i}_{(side > 0 ? "N" : "S")}", new Vector3(x, 0f, z), EvadeMallLayout.GroundFloorY, 2.0f, 1.6f, palette, i % 2 == 0 ? foliageBright : foliageDark);
                    }
                }
            }

            AddCeilingLightStrip(propsParent, $"WEConcLight_{i}", new Vector3(x, EvadeMallLayout.ConcourseVaultCeilingY - 0.12f, 0f), 8.0f, alongX: true, palette);
            if (i % 2 == 0)
            {
                AddHangingBanner(propsParent, $"WEConcBanner_{i}", new Vector3(x, 0f, 0f), faceAlongX: true, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ConcourseVaultCeilingY, awningMats[i % awningMats.Length], palette);
            }
        }

        // Subtle wall-edge debris in Core Concourses
        Vector3[] coreDebris =
        {
            new Vector3(-12.8f, 0f, 42f),
            new Vector3(12.8f, 0f, 66f),
            new Vector3(-80f, 0f, 8.8f),
            new Vector3(80f, 0f, -8.8f),
        };
        for (int i = 0; i < coreDebris.Length; i++)
        {
            AddScatteredDebrisCluster(propsParent, $"CoreConcDebris_{i}", coreDebris[i], EvadeMallLayout.GroundFloorY, rng, palette);
        }
    }

    private static void DressAllFourRingConcourses(
        Transform geomParent,
        Transform propsParent,
        Transform signageParent,
        System.Random rng,
        ref int storeIdx,
        Material[] awningMats,
        Material storeGlass,
        Material foliageDark,
        Material foliageBright,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        // Solid storefront centers strictly clear of ALL core openings & outer ring openings (>= 2.2m gap from every doorway!)
        // North/South inner wall (Z=+-88.56) openings: X = -68, 0, 68 (width 10m -> +-5m)
        float[] nsInnerBays = { -96f, -83f, -49f, -34f, -18f, 18f, 34f, 49f, 83f, 96f };
        // North/South outer wall (Z=+-103.54) openings: X = -92, -36, 36, 92 (width 12m -> +-6m)
        float[] nsOuterBays = { -114f, -72f, -56f, -16f, 0f, 16f, 56f, 72f, 114f };

        // West inner wall (X=-108.56) openings: Z = -58, 0, 56 (width 10m -> +-5m)
        float[] wInnerBays = { -77f, -41f, -25f, 25f, 41f, 75f };
        // West outer wall (X=-127.54) openings: Z = -96, -72, -46, -8, 38, 74, 96
        float[] wOuterBays = { -84f, -59f, -27f, 15f, 56f, 85f };

        // East inner wall (X=108.56) openings: Z = -56, 0, 58 (width 10m -> +-5m)
        float[] eInnerBays = { -75f, -41f, -25f, 25f, 41f, 77f };
        // East outer wall (X=127.54) openings: Z = -96, -74, -40, 40, 74, 96
        float[] eOuterBays = { -85f, -57f, -18f, 0f, 18f, 57f, 85f };

        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };

        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];
            float ceilY = fy + 6.9f;

            // --- NORTH RING CONCOURSE (Z in [88..104], center Z = 96) ---
            PlaceRingStorefrontRow(propsParent, signageParent, $"NorthRing_In_F{f}", alongX: true, EvadeMallLayout.CoreHalfDepthZ + 0.56f, 1f, nsInnerBays, fy, 11.2f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            PlaceRingStorefrontRow(propsParent, signageParent, $"NorthRing_Out_F{f}", alongX: true, EvadeMallLayout.RingOuterNorthZ - 0.46f, -1f, nsOuterBays, fy, 11.2f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            DressRingCorridorAxisX(geomParent, propsParent, $"NorthRing_F{f}", 96f, fy, ceilY, EvadeMallLayout.RingConcourseNorthKiosks, rng, awningMats, foliageDark, foliageBright, palette);

            // --- SOUTH RING CONCOURSE (Z in [-104..-88], center Z = -96) ---
            PlaceRingStorefrontRow(propsParent, signageParent, $"SouthRing_In_F{f}", alongX: true, -(EvadeMallLayout.CoreHalfDepthZ + 0.56f), -1f, nsInnerBays, fy, 11.2f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            PlaceRingStorefrontRow(propsParent, signageParent, $"SouthRing_Out_F{f}", alongX: true, EvadeMallLayout.RingOuterSouthZ + 0.46f, 1f, nsOuterBays, fy, 11.2f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            DressRingCorridorAxisX(geomParent, propsParent, $"SouthRing_F{f}", -96f, fy, ceilY, EvadeMallLayout.RingConcourseSouthKiosks, rng, awningMats, foliageDark, foliageBright, palette);

            // --- WEST RING CONCOURSE (X in [-128..-108], center X = -118) ---
            PlaceRingStorefrontRow(propsParent, signageParent, $"WestRing_In_F{f}", alongX: false, -(EvadeMallLayout.CoreHalfWidthX + 0.56f), -1f, wInnerBays, fy, 11.0f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            PlaceRingStorefrontRow(propsParent, signageParent, $"WestRing_Out_F{f}", alongX: false, EvadeMallLayout.RingOuterWestX + 0.46f, 1f, wOuterBays, fy, 10.6f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            DressRingCorridorAxisZ(geomParent, propsParent, $"WestRing_F{f}", -118f, fy, ceilY, EvadeMallLayout.RingConcourseWestKiosks, rng, awningMats, foliageDark, foliageBright, palette);

            // --- EAST RING CONCOURSE (X in [108..128], center X = 118) ---
            PlaceRingStorefrontRow(propsParent, signageParent, $"EastRing_In_F{f}", alongX: false, EvadeMallLayout.CoreHalfWidthX + 0.56f, 1f, eInnerBays, fy, 11.0f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            PlaceRingStorefrontRow(propsParent, signageParent, $"EastRing_Out_F{f}", alongX: false, EvadeMallLayout.RingOuterEastX - 0.46f, -1f, eOuterBays, fy, 10.6f, ref storeIdx, awningMats, storeGlass, palette, signFont);
            DressRingCorridorAxisZ(geomParent, propsParent, $"EastRing_F{f}", 118f, fy, ceilY, EvadeMallLayout.RingConcourseEastKiosks, rng, awningMats, foliageDark, foliageBright, palette);
        }
    }

    private static void PlaceRingStorefrontRow(
        Transform propsParent,
        Transform signageParent,
        string prefix,
        bool alongX,
        float wallCoord,
        float intoConcourseSign,
        float[] centers,
        float floorY,
        float width,
        ref int storeIdx,
        Material[] awningMats,
        Material storeGlass,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        for (int i = 0; i < centers.Length; i++)
        {
            string storeName = FictionalMallStoreNames[storeIdx % FictionalMallStoreNames.Length];
            Material awningMat = awningMats[storeIdx % awningMats.Length];
            bool shuttered = storeIdx % 3 == 0;
            storeIdx++;

            AddRichStorefrontBay(
                propsParent,
                signageParent,
                $"{prefix}_Bay_{i:00}",
                alongX,
                wallCoord,
                intoConcourseSign,
                centers[i],
                floorY,
                width,
                shuttered,
                storeName,
                awningMat,
                storeGlass,
                palette,
                signFont);
        }
    }

    private static void DressRingCorridorAxisX(
        Transform geomParent,
        Transform propsParent,
        string prefix,
        float centerZ,
        float floorY,
        float ceilingY,
        EvadeMallRect[] kiosks,
        System.Random rng,
        Material[] awningMats,
        Material foliageDark,
        Material foliageBright,
        MallPalette palette)
    {
        // Upgrade existing ring kiosks with display vitrines & stanchions
        for (int i = 0; i < kiosks.Length; i++)
        {
            if (i % 2 == 0)
            {
                AddKioskDisplayUpgrade(propsParent, $"{prefix}_KioskUp_{i}", kiosks[i], floorY, awningMats[i % awningMats.Length], palette);
            }
        }

        // Benches + bins & rounded-foliage planters every ~14m along wall edges (Z = centerZ +- 5.4m, keeping >= 8.2m center lane!)
        int step = 0;
        for (float x = -104f; x <= 104f; x += 14f)
        {
            float zEdge = centerZ + (step % 2 == 0 ? 5.4f : -5.4f);
            if (IsPropClearOfNavigationAndSpawns(x, zEdge, floorY, 1.8f, 1.0f))
            {
                if (step % 2 == 0)
                {
                    AddMallBenchCluster(geomParent, propsParent, $"{prefix}_Bench_{step:00}", new Vector3(x, 0f, zEdge), alongX: true, floorY, addTrashBin: step % 4 == 0, palette);
                }
                else
                {
                    AddMallRoundedPlanter(geomParent, propsParent, $"{prefix}_Planter_{step:00}", new Vector3(x, 0f, zEdge), floorY, 1.9f, 1.5f, palette, step % 3 == 0 ? foliageBright : foliageDark);
                }
            }

            // Ceiling light strips every 14m + hanging banners every 28m
            AddCeilingLightStrip(propsParent, $"{prefix}_CeilLight_{step:00}", new Vector3(x, ceilingY - 0.14f, centerZ), 6.5f, alongX: true, palette);
            if (step % 2 == 0)
            {
                AddHangingBanner(propsParent, $"{prefix}_Banner_{step:00}", new Vector3(x, 0f, centerZ), faceAlongX: true, floorY, ceilingY, awningMats[step % awningMats.Length], palette);
            }

            // Subtle wall-edge debris every ~42m (visual only)
            if (step % 3 == 1)
            {
                float dz = centerZ + (step % 2 == 0 ? -6.6f : 6.6f);
                AddScatteredDebrisCluster(propsParent, $"{prefix}_Debris_{step:00}", new Vector3(x + 2.0f, 0f, dz), floorY, rng, palette);
            }

            step++;
        }
    }

    private static void DressRingCorridorAxisZ(
        Transform geomParent,
        Transform propsParent,
        string prefix,
        float centerX,
        float floorY,
        float ceilingY,
        EvadeMallRect[] kiosks,
        System.Random rng,
        Material[] awningMats,
        Material foliageDark,
        Material foliageBright,
        MallPalette palette)
    {
        for (int i = 0; i < kiosks.Length; i++)
        {
            if (i % 2 == 0)
            {
                AddKioskDisplayUpgrade(propsParent, $"{prefix}_KioskUp_{i}", kiosks[i], floorY, awningMats[i % awningMats.Length], palette);
            }
        }

        // Benches + bins & rounded-foliage planters every ~14m along wall edges (X = centerX +- 6.8m, keeping >= 11m center lane!)
        int step = 0;
        for (float z = -82f; z <= 82f; z += 14f)
        {
            float xEdge = centerX + (step % 2 == 0 ? 6.8f : -6.8f);
            if (IsPropClearOfNavigationAndSpawns(xEdge, z, floorY, 1.0f, 1.8f))
            {
                if (step % 2 == 0)
                {
                    AddMallBenchCluster(geomParent, propsParent, $"{prefix}_Bench_{step:00}", new Vector3(xEdge, 0f, z), alongX: false, floorY, addTrashBin: step % 4 == 0, palette);
                }
                else
                {
                    AddMallRoundedPlanter(geomParent, propsParent, $"{prefix}_Planter_{step:00}", new Vector3(xEdge, 0f, z), floorY, 1.5f, 1.9f, palette, step % 3 == 0 ? foliageBright : foliageDark);
                }
            }

            AddCeilingLightStrip(propsParent, $"{prefix}_CeilLight_{step:00}", new Vector3(centerX, ceilingY - 0.14f, z), 6.5f, alongX: false, palette);
            if (step % 2 == 0)
            {
                AddHangingBanner(propsParent, $"{prefix}_Banner_{step:00}", new Vector3(centerX, 0f, z), faceAlongX: false, floorY, ceilingY, awningMats[step % awningMats.Length], palette);
            }

            if (step % 3 == 1)
            {
                float dx = centerX + (step % 2 == 0 ? -8.2f : 8.2f);
                AddScatteredDebrisCluster(propsParent, $"{prefix}_Debris_{step:00}", new Vector3(dx, 0f, z + 2.0f), floorY, rng, palette);
            }

            step++;
        }
    }

    /// <summary>
    /// Strict collision/clearance guard ensuring NO added bench or planter ever blocks a spawn point,
    /// escalator landing, kiosk walkway, or doorway opening.
    /// </summary>
    private static bool IsPropClearOfNavigationAndSpawns(float x, float z, float floorY, float halfX, float halfZ)
    {
        const float spawnClearance = 4.2f;
        const float rampClearance = 4.5f;
        const float kioskClearance = 2.2f;
        const float doorClearance = 3.6f;

        if (!IsClearOfSpawnArray(EvadeMallLayout.PlayerSpawns, x, z, floorY, spawnClearance)
            || !IsClearOfSpawnArray(EvadeMallLayout.ExpansionPlayerSpawns, x, z, floorY, spawnClearance)
            || !IsClearOfSpawnArray(EvadeMallLayout.ChaserSpawns, x, z, floorY, spawnClearance)
            || !IsClearOfSpawnArray(EvadeMallLayout.ExpansionChaserSpawns, x, z, floorY, spawnClearance))
        {
            return false;
        }

        if (!IsClearOfRampArray(EvadeMallLayout.AllRamps, x, z, floorY, halfX, halfZ, rampClearance)
            || !IsClearOfRampArray(EvadeMallLayout.ExpansionRamps, x, z, floorY, halfX, halfZ, rampClearance))
        {
            return false;
        }

        if (!IsClearOfRectArray(EvadeMallLayout.ConcourseKiosks, x, z, halfX, halfZ, kioskClearance)
            || !IsClearOfRectArray(EvadeMallLayout.AtriumPlanterIslands, x, z, halfX, halfZ, kioskClearance)
            || !IsClearOfRectArray(EvadeMallLayout.RingConcourseNorthKiosks, x, z, halfX, halfZ, kioskClearance)
            || !IsClearOfRectArray(EvadeMallLayout.RingConcourseSouthKiosks, x, z, halfX, halfZ, kioskClearance)
            || !IsClearOfRectArray(EvadeMallLayout.RingConcourseWestKiosks, x, z, halfX, halfZ, kioskClearance)
            || !IsClearOfRectArray(EvadeMallLayout.RingConcourseEastKiosks, x, z, halfX, halfZ, kioskClearance))
        {
            return false;
        }

        // Keep clear of Ring Concourse doorway thresholds along inner & outer boundary walls
        if (Mathf.Abs(Mathf.Abs(z) - EvadeMallLayout.CoreHalfDepthZ) < 4.5f)
        {
            for (int i = 0; i < EvadeMallLayout.CoreNorthSouthPassageX.Length; i++)
            {
                if (Mathf.Abs(x - EvadeMallLayout.CoreNorthSouthPassageX[i]) < 5.0f + doorClearance)
                {
                    return false;
                }
            }
        }

        if (Mathf.Abs(Mathf.Abs(z) - EvadeMallLayout.RingOuterNorthZ) < 4.5f)
        {
            float[] nsOuterDoors = { -92f, -36f, 36f, 92f };
            for (int i = 0; i < nsOuterDoors.Length; i++)
            {
                if (Mathf.Abs(x - nsOuterDoors[i]) < 6.0f + doorClearance)
                {
                    return false;
                }
            }
        }

        if (Mathf.Abs(Mathf.Abs(x) - EvadeMallLayout.CoreHalfWidthX) < 4.5f)
        {
            float[] weDoors = x < 0f ? EvadeMallLayout.CoreWestEastPassageZWest : EvadeMallLayout.CoreWestEastPassageZEast;
            for (int i = 0; i < weDoors.Length; i++)
            {
                if (Mathf.Abs(z - weDoors[i]) < 5.0f + doorClearance)
                {
                    return false;
                }
            }
        }

        if (Mathf.Abs(Mathf.Abs(x) - EvadeMallLayout.RingOuterEastX) < 4.5f)
        {
            float[] weOuterDoors = x < 0f
                ? new[] { -127f, -96f, -72f, -46f, -8f, 38f, 74f, 96f, 127f }
                : new[] { -127f, -96f, -74f, -40f, 40f, 74f, 96f, 127f };
            for (int i = 0; i < weOuterDoors.Length; i++)
            {
                if (Mathf.Abs(z - weOuterDoors[i]) < 6.0f + doorClearance)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsClearOfSpawnArray(EvadeMallSpawnDef[] spawns, float x, float z, float floorY, float minDist)
    {
        float minSq = minDist * minDist;
        for (int i = 0; i < spawns.Length; i++)
        {
            if (Mathf.Abs(spawns[i].Y - floorY) > 2.8f)
            {
                continue;
            }

            float dx = x - spawns[i].X;
            float dz = z - spawns[i].Z;
            if (dx * dx + dz * dz < minSq)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsClearOfRampArray(
        EvadeMallRampDef[] ramps,
        float x,
        float z,
        float floorY,
        float halfX,
        float halfZ,
        float pad)
    {
        for (int i = 0; i < ramps.Length; i++)
        {
            EvadeMallRampDef r = ramps[i];
            if (floorY < r.BottomY - 2.0f || floorY > r.TopY + 2.0f)
            {
                continue;
            }

            float minX = Mathf.Min(r.StartX, r.EndX) - r.Width * 0.5f - pad - halfX;
            float maxX = Mathf.Max(r.StartX, r.EndX) + r.Width * 0.5f + pad + halfX;
            float minZ = Mathf.Min(r.StartZ, r.EndZ) - r.Width * 0.5f - pad - halfZ;
            float maxZ = Mathf.Max(r.StartZ, r.EndZ) + r.Width * 0.5f + pad + halfZ;
            if (x >= minX && x <= maxX && z >= minZ && z <= maxZ)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsClearOfRectArray(
        EvadeMallRect[] rects,
        float x,
        float z,
        float halfX,
        float halfZ,
        float pad)
    {
        for (int i = 0; i < rects.Length; i++)
        {
            EvadeMallRect r = rects[i];
            if (x >= r.MinX - pad - halfX && x <= r.MaxX + pad + halfX
                && z >= r.MinZ - pad - halfZ && z <= r.MaxZ + pad + halfZ)
            {
                return false;
            }
        }

        return true;
    }
}
#endif
