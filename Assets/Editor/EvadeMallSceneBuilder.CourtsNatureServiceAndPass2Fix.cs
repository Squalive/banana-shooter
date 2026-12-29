#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Evade;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    public struct Pass4PlacementStats
    {
        public int WestCourtStorefronts;
        public int WestCourtSeatingPlantersKiosks;
        public int EastCourtStorefronts;
        public int EastCourtSeatingPlantersKiosks;
        public int BotanicalTrees;
        public int BotanicalFlowerBeds;
        public int BotanicalHedges;
        public int BotanicalVineClusters;
        public int BotanicalGlasshouseTrusses;
        public int BotanicalBenchesAndCafes;
        public int LoadingAndBohForklifts;
        public int LoadingAndBohPalletAndCrateStacks;
        public int LoadingAndBohShelvingUnits;
        public int LoadingAndBohDumpsters;
        public int LoadingAndBohPipeAndBollardRuns;
        public int FoodCourtReplacedTables;
        public int FoodCourtAddedTableSets;
        public int CoreDeptReplacedGondolas;
        public int CoreDeptAddedProps;
        public int EastAnchorReplacedGondolas;
        public int EastAnchorAddedProps;
        public int SupermarketAddedProps;
        public int NordicAddedVignettesAndCarts;
    }

    public static Pass4PlacementStats LastPass4Stats { get; private set; }

    private sealed class Pass4Materials
    {
        // WestCourt (Modern Tech & Design Gallery)
        public Material WestCobalt;
        public Material WestSlate;
        public Material WestCyanGlow;
        public Material WestUpholsteryBlue;

        // EastCourt (Heritage Grand Rotunda & Boutique)
        public Material EastCopper;
        public Material EastTerracotta;
        public Material EastEmerald;
        public Material EastBurgundy;
        public Material EastWarmGold;
        public Material EastLimestone;

        // BotanicalPlaza
        public Material IronGreen;
        public Material TrunkBark;
        public Material FoliageDeep;
        public Material FoliageMid;
        public Material FoliageBright;
        public Material SoilDark;
        public Material[] BlossomColors;
        public Material GlasshousePane;
        public Material GardenWood;

        // Industrial Loading & BOH
        public Material ForkliftYellow;
        public Material ForkliftDark;
        public Material CrateWood;
        public Material CardboardTan;
        public Material ShrinkWrapWhite;
        public Material DumpsterGreen;
        public Material DumpsterBlue;
        public Material PipeRed;
        public Material PipeYellow;
        public Material PipeBlue;
        public Material RackBlue;
        public Material RackOrange;

        // Pass-2 Retail Fixes
        public Material TableWalnut;
        public Material BirchLight;
        public Material[] ChairColors;
        public Material[] GarmentColors;
        public Material MannequinIvory;
        public Material FreezerCaseWhite;
        public Material[] ProduceColors;
        public Material SofaNavy;
        public Material SofaOchre;
        public Material SofaTerracotta;
        public Material RugSlate;
        public Material RugCream;
    }

    private static readonly string[] WestCourtShopNames =
    {
        "PIXEL STUDIO", "AUDIO LAB", "OPTIC GALLERY", "METRO BOOKS",
        "SYNTH COFFEE", "CAMERA VAULT", "VINYL WORKS", "DESIGN CO.",
        "MODULAR HOME", "CYBER TECH", "GLASS & STEEL", "ARC LIGHTING",
    };

    private static readonly string[] EastCourtShopNames =
    {
        "ROYAL JEWELERS", "ATELIER SILK", "GOLD LEAF TEA", "HERITAGE LEATHER",
        "VELVET PERFUME", "ARTISAN BAKERY", "ANTIQUE CLOCKS", "CROWN TAILOR",
        "BOTANICA FLORIST", "COPPER BISTRO", "SILK & CASHMERE", "GRAND CHOCOLATIER",
    };

    /// <summary>
    /// Content Pass 4: systematically furnishes WestCourt &amp; EastCourt (with distinct identities),
    /// BotanicalPlaza (trees, flower beds, hedges, vines, glasshouse framing), SouthLoadingHub &amp;
    /// BackOfHouse (forklifts, pallets, crates, shelving, dumpsters, pipes), AND resolves Round 5
    /// Pass-2 critique items (replacing placeholder blocks with open furniture/gondolas and ~3x grid fill).
    /// Does NOT touch NavMesh connectivity code.
    /// </summary>
    private static void BuildCourtsNatureServiceAndRetailFixesPass(
        Transform geometryParent,
        Transform propsParent,
        Transform signageParent,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        GameObject geomRoot = new GameObject("Pass4_Colliders");
        geomRoot.transform.SetParent(geometryParent, false);
        GameObject propsRoot = new GameObject("Pass4_Props");
        propsRoot.transform.SetParent(propsParent, false);
        GameObject signRoot = new GameObject("Pass4_Signage");
        signRoot.transform.SetParent(signageParent, false);

        Pass4Materials m = CreatePass4Materials(palette);
        Pass4PlacementStats stats = default;

        BuildWestCourtContentPass(geomRoot.transform, propsRoot.transform, signRoot.transform, palette, m, signFont, ref stats);
        BuildEastCourtContentPass(geomRoot.transform, propsRoot.transform, signRoot.transform, palette, m, signFont, ref stats);
        BuildBotanicalPlazaContentPass(geomRoot.transform, propsRoot.transform, palette, m, ref stats);
        BuildSouthLoadingAndBohContentPass(geomRoot.transform, propsRoot.transform, palette, m, ref stats);
        BuildPass2RetailFixesAndDensityFill(geomRoot.transform, propsRoot.transform, signRoot.transform, palette, m, signFont, ref stats);

        LastPass4Stats = stats;
        Debug.Log(
            "[EvadeMallSceneBuilder] Content Pass 4 placed counts: " +
            $"WestCourt(stores={stats.WestCourtStorefronts}, props={stats.WestCourtSeatingPlantersKiosks}) | " +
            $"EastCourt(stores={stats.EastCourtStorefronts}, props={stats.EastCourtSeatingPlantersKiosks}) | " +
            $"Botanical(trees={stats.BotanicalTrees}, flowerBeds={stats.BotanicalFlowerBeds}, hedges={stats.BotanicalHedges}, vines={stats.BotanicalVineClusters}, trusses={stats.BotanicalGlasshouseTrusses}, benches={stats.BotanicalBenchesAndCafes}) | " +
            $"Loading+BOH(forklifts={stats.LoadingAndBohForklifts}, palletsCrates={stats.LoadingAndBohPalletAndCrateStacks}, shelving={stats.LoadingAndBohShelvingUnits}, dumpsters={stats.LoadingAndBohDumpsters}, pipesBollards={stats.LoadingAndBohPipeAndBollardRuns}) | " +
            $"Pass2Fixes(FC_replaced={stats.FoodCourtReplacedTables}, FC_added={stats.FoodCourtAddedTableSets}, CoreDept_replaced={stats.CoreDeptReplacedGondolas}, CoreDept_added={stats.CoreDeptAddedProps}, Anchor_replaced={stats.EastAnchorReplacedGondolas}, Anchor_added={stats.EastAnchorAddedProps}, Market_added={stats.SupermarketAddedProps}, Nordic_added={stats.NordicAddedVignettesAndCarts})");
    }

    private static Pass4Materials CreatePass4Materials(MallPalette palette)
    {
        return new Pass4Materials
        {
            WestCobalt = CreateOrLoadMaterial("P4_WestCobalt", new Color(0.18f, 0.36f, 0.68f), 0.45f, 0.18f),
            WestSlate = CreateOrLoadMaterial("P4_WestSlate", new Color(0.32f, 0.36f, 0.42f), 0.35f, 0.12f),
            WestCyanGlow = CreateOrLoadMaterial("P4_WestCyanGlow", new Color(0.28f, 0.84f, 0.96f), 0.55f, 0.05f, new Color(0.18f, 0.58f, 0.72f)),
            WestUpholsteryBlue = CreateOrLoadMaterial("P4_WestUpholsteryBlue", new Color(0.22f, 0.44f, 0.66f), 0.20f, 0f),

            EastCopper = CreateOrLoadMaterial("P4_EastCopper", new Color(0.76f, 0.46f, 0.28f), 0.64f, 0.52f),
            EastTerracotta = CreateOrLoadMaterial("P4_EastTerracotta", new Color(0.74f, 0.38f, 0.26f), 0.26f, 0.02f),
            EastEmerald = CreateOrLoadMaterial("P4_EastEmerald", new Color(0.16f, 0.44f, 0.34f), 0.28f, 0.04f),
            EastBurgundy = CreateOrLoadMaterial("P4_EastBurgundy", new Color(0.56f, 0.16f, 0.22f), 0.30f, 0.04f),
            EastWarmGold = CreateOrLoadMaterial("P4_EastWarmGold", new Color(0.88f, 0.72f, 0.32f), 0.68f, 0.58f, new Color(0.26f, 0.20f, 0.06f)),
            EastLimestone = CreateOrLoadMaterial("P4_EastLimestone", new Color(0.84f, 0.79f, 0.70f), 0.24f, 0f),

            IronGreen = CreateOrLoadMaterial("P4_BotanIronGreen", new Color(0.18f, 0.36f, 0.28f), 0.42f, 0.38f),
            TrunkBark = CreateOrLoadMaterial("P4_BotanTrunkBark", new Color(0.38f, 0.27f, 0.18f), 0.12f, 0f),
            FoliageDeep = CreateOrLoadMaterial("P4_BotanFoliageDeep", new Color(0.16f, 0.38f, 0.20f), 0.14f, 0f),
            FoliageMid = CreateOrLoadMaterial("P4_BotanFoliageMid", new Color(0.24f, 0.50f, 0.24f), 0.16f, 0f),
            FoliageBright = CreateOrLoadMaterial("P4_BotanFoliageBright", new Color(0.36f, 0.62f, 0.28f), 0.18f, 0f),
            SoilDark = CreateOrLoadMaterial("P4_BotanSoilDark", new Color(0.26f, 0.20f, 0.15f), 0.08f, 0f),
            BlossomColors = new[]
            {
                CreateOrLoadMaterial("P4_FlowerRose", new Color(0.88f, 0.26f, 0.38f), 0.20f, 0f),
                CreateOrLoadMaterial("P4_FlowerMarigold", new Color(0.96f, 0.74f, 0.18f), 0.20f, 0f),
                CreateOrLoadMaterial("P4_FlowerLavender", new Color(0.64f, 0.46f, 0.86f), 0.20f, 0f),
                CreateOrLoadMaterial("P4_FlowerIvory", new Color(0.95f, 0.92f, 0.84f), 0.20f, 0f),
            },
            GlasshousePane = palette.RailingGlass,
            GardenWood = CreateOrLoadMaterial("P4_GardenWood", new Color(0.62f, 0.44f, 0.26f), 0.26f, 0f),

            ForkliftYellow = CreateOrLoadMaterial("P4_ForkliftYellow", new Color(0.94f, 0.72f, 0.12f), 0.48f, 0.22f),
            ForkliftDark = CreateOrLoadMaterial("P4_ForkliftDark", new Color(0.16f, 0.17f, 0.19f), 0.35f, 0.25f),
            CrateWood = CreateOrLoadMaterial("P4_CrateWood", new Color(0.72f, 0.56f, 0.36f), 0.18f, 0f),
            CardboardTan = CreateOrLoadMaterial("P4_CardboardTan", new Color(0.76f, 0.62f, 0.44f), 0.14f, 0f),
            ShrinkWrapWhite = CreateOrLoadMaterial("P4_ShrinkWrapWhite", new Color(0.90f, 0.91f, 0.93f), 0.56f, 0.02f),
            DumpsterGreen = CreateOrLoadMaterial("P4_DumpsterGreen", new Color(0.16f, 0.34f, 0.24f), 0.34f, 0.22f),
            DumpsterBlue = CreateOrLoadMaterial("P4_DumpsterBlue", new Color(0.16f, 0.28f, 0.44f), 0.34f, 0.22f),
            PipeRed = CreateOrLoadMaterial("P4_PipeRed", new Color(0.76f, 0.18f, 0.18f), 0.42f, 0.34f),
            PipeYellow = CreateOrLoadMaterial("P4_PipeYellow", new Color(0.88f, 0.72f, 0.16f), 0.42f, 0.30f),
            PipeBlue = CreateOrLoadMaterial("P4_PipeBlue", new Color(0.18f, 0.44f, 0.74f), 0.42f, 0.30f),
            RackBlue = CreateOrLoadMaterial("P4_RackBlue", new Color(0.16f, 0.34f, 0.58f), 0.42f, 0.35f),
            RackOrange = CreateOrLoadMaterial("P4_RackOrange", new Color(0.92f, 0.44f, 0.12f), 0.40f, 0.18f),

            TableWalnut = CreateOrLoadMaterial("P4_TableWalnut", new Color(0.54f, 0.38f, 0.24f), 0.38f, 0.02f),
            BirchLight = CreateOrLoadMaterial("P4_BirchLight", new Color(0.86f, 0.76f, 0.58f), 0.32f, 0.02f),
            ChairColors = new[]
            {
                CreateOrLoadMaterial("P4_ChairCoral", new Color(0.82f, 0.28f, 0.24f), 0.35f, 0.04f),
                CreateOrLoadMaterial("P4_ChairTeal", new Color(0.18f, 0.58f, 0.62f), 0.35f, 0.04f),
                CreateOrLoadMaterial("P4_ChairMustard", new Color(0.88f, 0.68f, 0.18f), 0.35f, 0.04f),
                CreateOrLoadMaterial("P4_ChairNavy", new Color(0.20f, 0.32f, 0.56f), 0.35f, 0.04f),
            },
            GarmentColors = new[]
            {
                CreateOrLoadMaterial("P4_GarmCrimson", new Color(0.76f, 0.20f, 0.24f), 0.18f, 0f),
                CreateOrLoadMaterial("P4_GarmNavy", new Color(0.18f, 0.28f, 0.52f), 0.18f, 0f),
                CreateOrLoadMaterial("P4_GarmTeal", new Color(0.18f, 0.56f, 0.54f), 0.18f, 0f),
                CreateOrLoadMaterial("P4_GarmMustard", new Color(0.86f, 0.68f, 0.22f), 0.18f, 0f),
                CreateOrLoadMaterial("P4_GarmIvory", new Color(0.92f, 0.90f, 0.85f), 0.18f, 0f),
                CreateOrLoadMaterial("P4_GarmPlum", new Color(0.54f, 0.24f, 0.46f), 0.18f, 0f),
            },
            MannequinIvory = CreateOrLoadMaterial("P4_MannequinIvory", new Color(0.90f, 0.87f, 0.82f), 0.42f, 0.02f),
            FreezerCaseWhite = CreateOrLoadMaterial("P4_FreezerCaseWhite", new Color(0.88f, 0.91f, 0.94f), 0.52f, 0.10f),
            ProduceColors = new[]
            {
                CreateOrLoadMaterial("P4_ProdAppleRed", new Color(0.84f, 0.18f, 0.18f), 0.50f, 0f),
                CreateOrLoadMaterial("P4_ProdOrange", new Color(0.95f, 0.52f, 0.12f), 0.45f, 0f),
                CreateOrLoadMaterial("P4_ProdLettuce", new Color(0.32f, 0.68f, 0.26f), 0.25f, 0f),
                CreateOrLoadMaterial("P4_ProdBanana", new Color(0.95f, 0.84f, 0.20f), 0.45f, 0f),
            },
            SofaNavy = CreateOrLoadMaterial("P4_SofaNavy", new Color(0.20f, 0.34f, 0.56f), 0.16f, 0f),
            SofaOchre = CreateOrLoadMaterial("P4_SofaOchre", new Color(0.84f, 0.62f, 0.20f), 0.16f, 0f),
            SofaTerracotta = CreateOrLoadMaterial("P4_SofaTerracotta", new Color(0.74f, 0.34f, 0.24f), 0.16f, 0f),
            RugSlate = CreateOrLoadMaterial("P4_RugSlate", new Color(0.30f, 0.34f, 0.40f), 0.10f, 0f),
            RugCream = CreateOrLoadMaterial("P4_RugCream", new Color(0.82f, 0.78f, 0.70f), 0.10f, 0f),
        };
    }

    // =========================================================================
    // 1A. WEST COURT: Modern Tech & Design Gallery Court (Cobalt / Slate / Cyan)
    //     X: -200..-128, Z: -30..60, void [-180..-148] x [-4..34], 3 floors
    // =========================================================================
    private static void BuildWestCourtContentPass(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        MallPalette palette,
        Pass4Materials m,
        TMP_FontAsset signFont,
        ref Pass4PlacementStats stats)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        Material[] westAwnings = { m.WestCobalt, palette.PlayDeckCyan, m.WestSlate, m.WestUpholsteryBlue };
        int shopIdx = 0;

        // A. Ground-floor signature landmarks: Modern Illuminated Clock Spire & Cascading Water Fountain
        // Clock spire rising cleanly from WestCourt_ClockKiosk (-164, 27)
        CreateVisualBox("P4_WClock_Shaft", propsParent, new Vector3(-164f, 4.9f, 27f), new Vector3(1.45f, 7.6f, 1.45f), m.WestSlate);
        CreateVisualBox("P4_WClock_GlowA", propsParent, new Vector3(-164f, 7.6f, 27f), new Vector3(1.62f, 1.45f, 1.62f), m.WestCyanGlow);
        CreateVisualBox("P4_WClock_Cap", propsParent, new Vector3(-164f, 9.0f, 27f), new Vector3(1.90f, 0.35f, 1.90f), palette.BrushedSteel);
        CreateVisualBox("P4_WClock_Spire", propsParent, new Vector3(-164f, 10.6f, 27f), new Vector3(0.32f, 3.0f, 0.32f), palette.BrushedSteel);
        // Fountain modern steel cascade sculpture on WestCourt_FountainBasin (-164, 3)
        CreateVisualBox("P4_WFountain_Water", propsParent, new Vector3(-164f, 0.88f, 3f), new Vector3(7.1f, 0.08f, 7.1f), m.WestCyanGlow);
        CreateVisualBox("P4_WFountain_ArchA", propsParent, new Vector3(-164f, 2.3f, 3f), new Vector3(0.36f, 2.6f, 3.2f), palette.BrushedSteel);
        CreateVisualBox("P4_WFountain_ArchB", propsParent, new Vector3(-164f, 2.3f, 3f), new Vector3(3.2f, 2.6f, 0.36f), palette.BrushedSteel);

        // Suspended Modern Geometric Ring Chandelier hanging from 23.5m skylight by 4 steel cables
        float chanY = 17.6f;
        CreateVisualBox("P4_WChan_BarN", propsParent, new Vector3(-164f, chanY, 21f), new Vector3(12f, 0.35f, 0.35f), m.WestCyanGlow);
        CreateVisualBox("P4_WChan_BarS", propsParent, new Vector3(-164f, chanY, 9f), new Vector3(12f, 0.35f, 0.35f), m.WestCyanGlow);
        CreateVisualBox("P4_WChan_BarW", propsParent, new Vector3(-170f, chanY, 15f), new Vector3(0.35f, 0.35f, 12f), palette.BrushedSteel);
        CreateVisualBox("P4_WChan_BarE", propsParent, new Vector3(-158f, chanY, 15f), new Vector3(0.35f, 0.35f, 12f), palette.BrushedSteel);
        float[] wcX = { -170f, -158f };
        float[] wcZ = { 9f, 21f };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                CreateVisualCylinder($"P4_WChan_Cable_{ix}_{iz}", propsParent, new Vector3(wcX[ix], 20.5f, wcZ[iz]), new Vector3(0.06f, 2.9f, 0.06f), palette.DarkTrim);
            }
        }

        // B. Storefronts on ALL 3 levels wrapping the WestCourt perimeter balconies + systematic seating/planters/kiosks
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // West exterior wall (X = -199.7, facing +X): 4 wide modern gallery bays
            float[] westWallZs = { -18f, 2f, 22f, 44f };
            for (int i = 0; i < westWallZs.Length; i++)
            {
                AddRichStorefrontBay(
                    propsParent, signParent, $"P4_WC_StoreW_F{f}_{i}",
                    alongX: false, wallFaceCoord: -199.65f, intoConcourseSign: 1f,
                    centerAlongWall: westWallZs[i], floorY: fy, width: 12.5f,
                    shuttered: ((i + f) % 4 == 3),
                    storeName: WestCourtShopNames[shopIdx++ % WestCourtShopNames.Length],
                    awningMat: westAwnings[(i + f) % westAwnings.Length],
                    glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
                stats.WestCourtStorefronts++;
            }

            // North wall (Z = 59.65, facing -Z, clear of door at X=-164) & South wall (Z = -29.65, facing +Z, clear of door at X=-164)
            float[] nsWallXs = { -186f, -142f };
            for (int i = 0; i < nsWallXs.Length; i++)
            {
                AddRichStorefrontBay(
                    propsParent, signParent, $"P4_WC_StoreN_F{f}_{i}",
                    alongX: true, wallFaceCoord: 59.65f, intoConcourseSign: -1f,
                    centerAlongWall: nsWallXs[i], floorY: fy, width: 12.0f,
                    shuttered: false,
                    storeName: WestCourtShopNames[shopIdx++ % WestCourtShopNames.Length],
                    awningMat: westAwnings[(i + f + 1) % westAwnings.Length],
                    glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
                stats.WestCourtStorefronts++;

                AddRichStorefrontBay(
                    propsParent, signParent, $"P4_WC_StoreS_F{f}_{i}",
                    alongX: true, wallFaceCoord: -29.65f, intoConcourseSign: 1f,
                    centerAlongWall: nsWallXs[i], floorY: fy, width: 12.0f,
                    shuttered: ((i + f) % 3 == 2),
                    storeName: WestCourtShopNames[shopIdx++ % WestCourtShopNames.Length],
                    awningMat: westAwnings[(i + f + 2) % westAwnings.Length],
                    glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
                stats.WestCourtStorefronts++;
            }

            // East wall between the two WestRing portals (X = -128.35, Z = 15.0, facing -X, clear of portals at Z=38 and Z=-8)
            AddRichStorefrontBay(
                propsParent, signParent, $"P4_WC_StoreE_F{f}",
                alongX: false, wallFaceCoord: -128.35f, intoConcourseSign: -1f,
                centerAlongWall: 15.0f, floorY: fy, width: 14.0f,
                shuttered: false,
                storeName: WestCourtShopNames[shopIdx++ % WestCourtShopNames.Length],
                awningMat: m.WestCobalt,
                glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
            stats.WestCourtStorefronts++;

            // Dress existing WestCourtGalleryPlanters with manicured multi-puff trees
            for (int i = 0; i < EvadeMallLayout.WestCourtGalleryPlanters.Length; i++)
            {
                EvadeMallRect gp = EvadeMallLayout.WestCourtGalleryPlanters[i];
                BuildCompactPottedTreeVisual(propsParent, $"P4_WC_GalTree_F{f}_{i}", new Vector3(gp.CenterX, fy + 0.92f, gp.CenterZ), 2.5f, m);
            }

            // Systematic balcony seating, modern slate planters & sleek glass-steel kiosks across all 3 floors
            Vector3[] loungeSpots =
            {
                new Vector3(-190f, fy, -4f),
                new Vector3(-190f, fy, 32f),
                new Vector3(-138f, fy, 0f),
                new Vector3(-138f, fy, 30f),
                new Vector3(-152f, fy, 46f),
                new Vector3(-152f, fy, -17f),
                new Vector3(-174f, fy, 52f),
                new Vector3(-174f, fy, -24f),
            };
            for (int i = 0; i < loungeSpots.Length; i++)
            {
                Vector3 sp = loungeSpots[i];
                if (!IsPass4SpotClear(sp.x, sp.z, f, 2.5f, 3.0f))
                {
                    continue;
                }

                // Alternate sleek modern cobalt lounge benches, slate tree planters, and glass tech kiosks
                int mode = (i + f) % 3;
                if (mode == 0)
                {
                    BuildModernLoungeBench(geomParent, propsParent, $"P4_WC_Bench_F{f}_{i}", sp, (sp.x < -164f ? 90f : -90f), m, palette);
                }
                else if (mode == 1)
                {
                    BuildArchitecturalPlanterWithTree(geomParent, propsParent, $"P4_WC_Planter_F{f}_{i}", sp, m.WestSlate, palette.BrushedSteel, m);
                }
                else
                {
                    BuildCourtKiosk(geomParent, propsParent, $"P4_WC_Kiosk_F{f}_{i}", sp, fy + 7.0f, m.WestSlate, m.WestCobalt, m.WestCyanGlow, palette);
                }

                stats.WestCourtSeatingPlantersKiosks++;
            }
        }
    }

    // =========================================================================
    // 1B. EAST COURT: Heritage Grand Rotunda & Boutique Promenade (Copper / Terracotta / Emerald)
    //     X: 128..200, Z: 60..150, void [148..180] x [86..124], 3 floors
    // =========================================================================
    private static void BuildEastCourtContentPass(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        MallPalette palette,
        Pass4Materials m,
        TMP_FontAsset signFont,
        ref Pass4PlacementStats stats)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        Material[] eastAwnings = { m.EastBurgundy, m.EastEmerald, m.EastCopper, m.EastTerracotta };
        int shopIdx = 0;

        // A. Ground-floor Grand Rotunda 8-Pillar Copper Gazebo Pavilion visibly supporting EastCourt_RotundaLantern (164, 105)
        Vector3 rotCenter = new Vector3(164f, 0f, 105f);
        for (int p = 0; p < 8; p++)
        {
            float angle = p * (Mathf.PI * 2f / 8f);
            float px = rotCenter.x + Mathf.Cos(angle) * 3.1f;
            float pz = rotCenter.z + Mathf.Sin(angle) * 3.1f;
            CreateVisualCylinder($"P4_EC_GazeboCol_{p}", propsParent, new Vector3(px, 3.45f, pz), new Vector3(0.32f, 2.35f, 0.32f), m.EastCopper);
            CreateVisualBox($"P4_EC_GazeboCap_{p}", propsParent, new Vector3(px, 5.45f, pz), new Vector3(0.55f, 0.24f, 0.55f), m.EastWarmGold);
        }

        // Tiered limestone & copper fountain bowl + glowing gold dome cap inside the rotunda
        CreateVisualCylinder("P4_EC_RotundaBowl1", propsParent, new Vector3(164f, 1.55f, 105f), new Vector3(3.4f, 0.42f, 3.4f), m.EastLimestone);
        CreateVisualCylinder("P4_EC_RotundaBowl2", propsParent, new Vector3(164f, 2.35f, 105f), new Vector3(1.8f, 0.38f, 1.8f), m.EastWarmGold);
        CreateVisualFoliagePuff("P4_EC_RotundaDome", propsParent, new Vector3(164f, 6.9f, 105f), new Vector3(5.6f, 2.4f, 5.6f), m.EastCopper);
        CreateVisualCylinder("P4_EC_RotundaFinial", propsParent, new Vector3(164f, 8.6f, 105f), new Vector3(0.28f, 0.8f, 0.28f), m.EastWarmGold);

        // Warm Brass-and-Gold Grand Chandelier suspended from 23.5m skylight by central + 4 angled rods
        CreateVisualCylinder("P4_EC_ChanHub", propsParent, new Vector3(164f, 17.8f, 105f), new Vector3(4.8f, 0.32f, 4.8f), m.EastWarmGold);
        CreateVisualCylinder("P4_EC_ChanInner", propsParent, new Vector3(164f, 16.9f, 105f), new Vector3(2.8f, 0.32f, 2.8f), m.EastCopper);
        CreateVisualCylinder("P4_EC_ChanRodC", propsParent, new Vector3(164f, 20.6f, 105f), new Vector3(0.14f, 2.85f, 0.14f), m.EastCopper);

        // B. Heritage Boutique Storefronts on ALL 3 levels + Bistro Cafes, Terracotta Urns & Copper Kiosks
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // East exterior wall (X = 199.65, facing -X): 4 warm heritage boutique bays
            float[] eastWallZs = { 74f, 94f, 114f, 134f };
            for (int i = 0; i < eastWallZs.Length; i++)
            {
                AddRichStorefrontBay(
                    propsParent, signParent, $"P4_EC_StoreE_F{f}_{i}",
                    alongX: false, wallFaceCoord: 199.65f, intoConcourseSign: -1f,
                    centerAlongWall: eastWallZs[i], floorY: fy, width: 12.5f,
                    shuttered: false,
                    storeName: EastCourtShopNames[shopIdx++ % EastCourtShopNames.Length],
                    awningMat: eastAwnings[(i + f) % eastAwnings.Length],
                    glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
                stats.EastCourtStorefronts++;
            }

            // North exterior wall (Z = 149.65, facing -Z): 3 continuous heritage storefronts (no door on North wall!)
            float[] northWallXs = { 142f, 164f, 186f };
            for (int i = 0; i < northWallXs.Length; i++)
            {
                AddRichStorefrontBay(
                    propsParent, signParent, $"P4_EC_StoreN_F{f}_{i}",
                    alongX: true, wallFaceCoord: 149.65f, intoConcourseSign: -1f,
                    centerAlongWall: northWallXs[i], floorY: fy, width: 12.5f,
                    shuttered: ((i + f) % 5 == 4),
                    storeName: EastCourtShopNames[shopIdx++ % EastCourtShopNames.Length],
                    awningMat: eastAwnings[(i + f + 2) % eastAwnings.Length],
                    glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
                stats.EastCourtStorefronts++;
            }

            // South wall flanking the EastAnchor doorway at X=164 (Z = 60.35, facing +Z)
            float[] southWallXs = { 142f, 186f };
            for (int i = 0; i < southWallXs.Length; i++)
            {
                AddRichStorefrontBay(
                    propsParent, signParent, $"P4_EC_StoreS_F{f}_{i}",
                    alongX: true, wallFaceCoord: 60.35f, intoConcourseSign: 1f,
                    centerAlongWall: southWallXs[i], floorY: fy, width: 12.0f,
                    shuttered: false,
                    storeName: EastCourtShopNames[shopIdx++ % EastCourtShopNames.Length],
                    awningMat: eastAwnings[(i + f + 1) % eastAwnings.Length],
                    glassMat: palette.RailingGlass, palette: palette, signFont: signFont);
                stats.EastCourtStorefronts++;
            }

            // Dress existing EastCourtGalleryPlanters with lush ornamental olive trees + blossoms
            for (int i = 0; i < EvadeMallLayout.EastCourtGalleryPlanters.Length; i++)
            {
                EvadeMallRect gp = EvadeMallLayout.EastCourtGalleryPlanters[i];
                BuildCompactPottedTreeVisual(propsParent, $"P4_EC_GalTree_F{f}_{i}", new Vector3(gp.CenterX, fy + 0.92f, gp.CenterZ), 2.7f, m);
            }

            // Systematic Bistro Cafe Tables, Terracotta Urn Planters & Copper-Roofed Florist/Patisserie Kiosks
            Vector3[] bistroSpots =
            {
                new Vector3(138f, fy, 86f),
                new Vector3(138f, fy, 114f),
                new Vector3(188f, fy, 96f),
                new Vector3(188f, fy, 108f),
                new Vector3(174f, fy, 74f),
                new Vector3(174f, fy, 136f),
                new Vector3(154f, fy, 66f),
                new Vector3(154f, fy, 143f),
                new Vector3(188f, fy, 68f),
            };
            for (int i = 0; i < bistroSpots.Length; i++)
            {
                Vector3 sp = bistroSpots[i];
                if (!IsPass4SpotClear(sp.x, sp.z, f, 2.5f, 3.0f))
                {
                    continue;
                }

                int mode = (i + f) % 3;
                if (mode == 0)
                {
                    BuildHeritageBistroSet(geomParent, propsParent, $"P4_EC_Bistro_F{f}_{i}", sp, m, palette);
                }
                else if (mode == 1)
                {
                    BuildTerracottaUrnTree(geomParent, propsParent, $"P4_EC_Urn_F{f}_{i}", sp, m);
                }
                else
                {
                    BuildCourtKiosk(geomParent, propsParent, $"P4_EC_Kiosk_F{f}_{i}", sp, fy + 7.0f, m.EastLimestone, m.EastCopper, m.EastWarmGold, palette);
                }

                stats.EastCourtSeatingPlantersKiosks++;
            }
        }
    }

    // =========================================================================
    // 2. BOTANICAL PLAZA (Real Trees, Flower Beds, Hedges, Vines, Glasshouse)
    //    X: 0..128, Z: 104..150, void [40..88] x [117..137], 3 floors
    // =========================================================================
    private static void BuildBotanicalPlazaContentPass(
        Transform geomParent,
        Transform propsParent,
        MallPalette palette,
        Pass4Materials m,
        ref Pass4PlacementStats stats)
    {
        // A. Victorian Glasshouse Conservatory Overhead Framing (Y = 20.5..23.2m over skylight void [40..88] x [117..137])
        float[] trussXs = { 40f, 48f, 56f, 64f, 72f, 80f, 88f };
        for (int i = 0; i < trussXs.Length; i++)
        {
            float tx = trussXs[i];
            // Pitched A-frame glasshouse rafters meeting at ridge Y=23.1, Z=127
            CreateVisualRotatedBox($"P4_BotanRafterS_{i}", propsParent, new Vector3(tx, 21.85f, 121.6f), new Vector3(0.32f, 0.42f, 11.4f), Quaternion.Euler(-13f, 0f, 0f), m.IronGreen);
            CreateVisualRotatedBox($"P4_BotanRafterN_{i}", propsParent, new Vector3(tx, 21.85f, 132.4f), new Vector3(0.32f, 0.42f, 11.4f), Quaternion.Euler(13f, 0f, 0f), m.IronGreen);
            CreateVisualBox($"P4_BotanTieBeam_{i}", propsParent, new Vector3(tx, 20.65f, 127.0f), new Vector3(0.24f, 0.28f, 21.2f), m.IronGreen);
            CreateVisualBox($"P4_BotanKingPost_{i}", propsParent, new Vector3(tx, 21.85f, 127.0f), new Vector3(0.22f, 2.35f, 0.22f), m.IronGreen);
            stats.BotanicalGlasshouseTrusses++;
        }

        // Longitudinal conservatory ridge beam, eave purlins & translucent glasshouse mullion ribs
        CreateVisualBox("P4_BotanRidgeBeam", propsParent, new Vector3(64f, 23.05f, 127.0f), new Vector3(49.5f, 0.42f, 0.36f), m.IronGreen);
        CreateVisualBox("P4_BotanPurlinS", propsParent, new Vector3(64f, 21.85f, 121.6f), new Vector3(49.0f, 0.24f, 0.24f), m.IronGreen);
        CreateVisualBox("P4_BotanPurlinN", propsParent, new Vector3(64f, 21.85f, 132.4f), new Vector3(49.0f, 0.24f, 0.24f), m.IronGreen);
        CreateVisualBox("P4_BotanGlassS", propsParent, new Vector3(64f, 22.15f, 121.6f), new Vector3(48.5f, 0.08f, 10.6f), m.GlasshousePane);
        CreateVisualBox("P4_BotanGlassN", propsParent, new Vector3(64f, 22.15f, 132.4f), new Vector3(48.5f, 0.08f, 10.6f), m.GlasshousePane);

        // B. Climbing Leafy Vines wrapping all 6 iron conservatory columns (Botan_Col_*) + draping off L2/L3 balcony edges!
        float[] colXs = { 40f, 64f, 88f };
        float[] colZs = { 116.4f, 137.6f };
        for (int ix = 0; ix < colXs.Length; ix++)
        {
            for (int iz = 0; iz < colZs.Length; iz++)
            {
                for (int vy = 0; vy < 10; vy++)
                {
                    float y = 1.6f + vy * 1.85f;
                    float ang = vy * 1.15f + ix;
                    Vector3 vp = new Vector3(colXs[ix] + Mathf.Cos(ang) * 0.56f, y, colZs[iz] + Mathf.Sin(ang) * 0.56f);
                    Material vMat = (vy % 2 == 0) ? m.FoliageMid : m.FoliageBright;
                    CreateVisualFoliagePuff($"P4_BotanColVine_{ix}_{iz}_{vy}", propsParent, vp, new Vector3(0.62f, 0.78f, 0.62f), vMat);
                }

                stats.BotanicalVineClusters++;
            }
        }

        // Draping balcony vines cascading down L2 (Y=7) & L3 (Y=14) void edges
        float[] vineXs = { 44f, 52f, 60f, 68f, 76f, 84f };
        float[] vineFloors = { EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int vf = 0; vf < vineFloors.Length; vf++)
        {
            for (int vx = 0; vx < vineXs.Length; vx++)
            {
                for (int side = 0; side < 2; side++)
                {
                    float vz = side == 0 ? 117.15f : 136.85f;
                    for (int drop = 0; drop < 3; drop++)
                    {
                        float vy = vineFloors[vf] - 0.35f - drop * 0.68f;
                        float sz = 0.72f - drop * 0.14f;
                        CreateVisualFoliagePuff($"P4_BotanBalcVine_{vf}_{vx}_{side}_{drop}", propsParent, new Vector3(vineXs[vx], vy, vz), new Vector3(sz, sz * 1.2f, sz), drop % 2 == 0 ? m.FoliageBright : m.FoliageMid);
                    }

                    stats.BotanicalVineClusters++;
                }
            }
        }

        // C. Real Multi-Part Conservatory Trees (tapered bark trunk, angled boughs & 6-puff lush canopy)
        // Ground-floor grand trees inside the koi beds + flanking the skylight plaza + gallery planters
        Vector3[] groundTreeSpots =
        {
            new Vector3(51.5f, 0.82f, 127.0f), new Vector3(57.5f, 0.82f, 127.0f),
            new Vector3(70.5f, 0.82f, 127.0f), new Vector3(76.5f, 0.82f, 127.0f),
            new Vector3(44.0f, 0f, 120.5f), new Vector3(44.0f, 0f, 133.5f),
            new Vector3(84.0f, 0f, 120.5f), new Vector3(84.0f, 0f, 133.5f),
            new Vector3(32.0f, 0f, 121.0f), new Vector3(32.0f, 0f, 133.0f),
            new Vector3(96.0f, 0f, 121.0f), new Vector3(96.0f, 0f, 133.0f),
            new Vector3(16.0f, 0.90f, 114.0f), new Vector3(16.0f, 0.90f, 141.0f),
            new Vector3(112.0f, 0.90f, 114.0f), new Vector3(112.0f, 0.90f, 141.0f),
            new Vector3(52.0f, 0f, 112.0f), new Vector3(76.0f, 0f, 112.0f),
        };
        for (int i = 0; i < groundTreeSpots.Length; i++)
        {
            Vector3 tp = groundTreeSpots[i];
            bool onExistingPlanter = tp.y > 0.2f;
            if (!onExistingPlanter && !IsPass4SpotClear(tp.x, tp.z, 0, 2.2f, 2.8f))
            {
                continue;
            }

            float trunkH = (tp.x > 42f && tp.x < 86f && tp.z > 118f && tp.z < 136f) ? 4.8f : 3.4f;
            BuildRealConservatoryTree(geomParent, propsParent, $"P4_BotanTree_GF_{i}", tp, trunkH, addCollider: !onExistingPlanter, m);
            stats.BotanicalTrees++;
        }

        // L2 & L3 Conservatory Gallery Trees (mounted cleanly in the 4 BotanicalGalleryPlanters + corner tubs)
        float[] upperFloors = { EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int uf = 0; uf < upperFloors.Length; uf++)
        {
            float fy = upperFloors[uf];
            for (int i = 0; i < EvadeMallLayout.BotanicalGalleryPlanters.Length; i++)
            {
                EvadeMallRect gp = EvadeMallLayout.BotanicalGalleryPlanters[i];
                BuildRealConservatoryTree(geomParent, propsParent, $"P4_BotanTree_F{uf + 1}_Gal_{i}", new Vector3(gp.CenterX, fy + 0.92f, gp.CenterZ), 2.8f, addCollider: false, m);
                stats.BotanicalTrees++;
            }

            Vector3[] extraBalcTrees =
            {
                new Vector3(32f, fy, 127f), new Vector3(96f, fy, 127f),
                new Vector3(52f, fy, 111f), new Vector3(76f, fy, 111f),
            };
            for (int i = 0; i < extraBalcTrees.Length; i++)
            {
                Vector3 tp = extraBalcTrees[i];
                if (IsPass4SpotClear(tp.x, tp.z, uf + 1, 2.4f, 2.8f))
                {
                    BuildRealConservatoryTree(geomParent, propsParent, $"P4_BotanTree_F{uf + 1}_Ex_{i}", tp, 2.6f, addCollider: true, m);
                    stats.BotanicalTrees++;
                }
            }
        }

        // D. Systematic Raised Flower Beds, Trimmed Boxwood Hedges & Garden Benches across ALL 3 Floors
        float[] allFloors = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < allFloors.Length; f++)
        {
            float fy = allFloors[f];

            // Raised flower beds along South promenade & West/East wings (clear of Z=104 doors at 36/92 and Z=143 ramps!)
            Vector3[] flowerSpots =
            {
                new Vector3(24f, fy, 110f), new Vector3(64f, fy, 110f), new Vector3(104f, fy, 110f),
                new Vector3(26f, fy, 134f), new Vector3(102f, fy, 134f),
                new Vector3(8f, fy, 118f), new Vector3(8f, fy, 136f),
                new Vector3(120f, fy, 118f), new Vector3(120f, fy, 136f),
            };
            for (int i = 0; i < flowerSpots.Length; i++)
            {
                Vector3 fp = flowerSpots[i];
                if (!IsPass4SpotClear(fp.x, fp.z, f, 2.2f, 2.6f))
                {
                    continue;
                }

                BuildRaisedFlowerBed(geomParent, propsParent, $"P4_BotanFlowerBed_F{f}_{i}", fp, 4.4f, 1.8f, i + f, m);
                stats.BotanicalFlowerBeds++;
            }

            // Trimmed Boxwood Hedge Rows framing walkways (1:1 matching colliders!)
            Vector3[] hedgeSpots =
            {
                new Vector3(48f, fy, 113.5f), new Vector3(80f, fy, 113.5f),
                new Vector3(26f, fy, 120f), new Vector3(102f, fy, 120f),
                new Vector3(14f, fy, 127f), new Vector3(114f, fy, 127f),
            };
            for (int i = 0; i < hedgeSpots.Length; i++)
            {
                Vector3 hp = hedgeSpots[i];
                if (!IsPass4SpotClear(hp.x, hp.z, f, 2.3f, 2.6f))
                {
                    continue;
                }

                bool alongZ = (i >= 4);
                BuildBoxwoodHedge(geomParent, propsParent, $"P4_BotanHedge_F{f}_{i}", hp, 4.2f, alongZ, m);
                stats.BotanicalHedges++;
            }

            // Wood-slat Park Benches & Garden Cafe Bistro Tables
            Vector3[] benchSpots =
            {
                new Vector3(58f, fy, 112.0f), new Vector3(70f, fy, 112.0f),
                new Vector3(30f, fy, 140.0f), new Vector3(98f, fy, 140.0f),
                new Vector3(20f, fy, 134.0f), new Vector3(108f, fy, 134.0f),
            };
            for (int i = 0; i < benchSpots.Length; i++)
            {
                Vector3 bp = benchSpots[i];
                if (!IsPass4SpotClear(bp.x, bp.z, f, 2.1f, 2.6f))
                {
                    continue;
                }

                if (i % 2 == 0)
                {
                    BuildGardenParkBench(geomParent, propsParent, $"P4_BotanBench_F{f}_{i}", bp, 0f, m);
                }
                else
                {
                    BuildHeritageBistroSet(geomParent, propsParent, $"P4_BotanCafe_F{f}_{i}", bp, m, palette);
                }

                stats.BotanicalBenchesAndCafes++;
            }
        }
    }

    // =========================================================================
    // 3. SOUTH LOADING HUB & BACK OF HOUSE (Forklifts, Pallets, Crates, Shelving, Dumpsters, Pipes)
    // =========================================================================
    private static void BuildSouthLoadingAndBohContentPass(
        Transform geomParent,
        Transform propsParent,
        MallPalette palette,
        Pass4Materials m,
        ref Pass4PlacementStats stats)
    {
        // --- A. SouthLoadingHub (X: 0..128, Z: -150..-104, 3 floors) ---
        float[] shFloors = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < shFloors.Length; f++)
        {
            float fy = shFloors[f];

            // 1. Replace the 4 SouthLoadingPalletIslands per floor with real slatted wooden pallet + crate/carton stacks!
            for (int i = 0; i < EvadeMallLayout.SouthLoadingPalletIslands.Length; i++)
            {
                EvadeMallRect pi = EvadeMallLayout.SouthLoadingPalletIslands[i];
                BuildPalletCrateClusterVisuals(propsParent, $"P4_SH_BasePallet_F{f}_{i}", new Vector3(pi.CenterX, fy, pi.CenterZ), pi.SizeX, pi.SizeZ, i + f, m);
                stats.LoadingAndBohPalletAndCrateStacks++;
            }

            // 2. 3 Composite Low-Poly Yellow Forklifts per floor (9 total in SouthLoadingHub, staged right in freight lanes & visible in Shot 23!)
            Vector3[] shForklifts =
            {
                new Vector3(56.0f, fy, -125.0f),
                new Vector3(72.0f, fy, -125.0f),
                new Vector3(31.0f, fy, -124.0f),
            };
            float[] shForkYaws = { 160f, -155f, 85f };
            for (int i = 0; i < shForklifts.Length; i++)
            {
                Vector3 fp = shForklifts[i];
                if (IsPass4SpotClear(fp.x, fp.z, f, 2.4f, 2.8f))
                {
                    BuildLowPolyForklift(geomParent, propsParent, $"P4_SH_Forklift_F{f}_{i}", fp, shForkYaws[i], m, palette);
                    stats.LoadingAndBohForklifts++;
                }
            }

            // 3. Heavy Industrial Dumpsters near South dock doors & corners (1:1 matching colliders!)
            Vector3[] shDumpsters =
            {
                new Vector3(8.5f, fy, -145.5f),
                new Vector3(119.5f, fy, -145.5f),
                new Vector3(64.0f, fy, -145.5f),
            };
            for (int i = 0; i < shDumpsters.Length; i++)
            {
                Vector3 dp = shDumpsters[i];
                if (IsPass4SpotClear(dp.x, dp.z, f, 2.2f, 2.5f))
                {
                    BuildIndustrialDumpster(geomParent, propsParent, $"P4_SH_Dumpster_F{f}_{i}", dp, 0f, i % 2 == 0 ? m.DumpsterGreen : m.DumpsterBlue, palette);
                    stats.LoadingAndBohDumpsters++;
                }
            }

            // 4. Systematic Grid of Extra Pallet/Crate Stacks + Industrial Open Steel Shelving Runs across SouthLoadingHub
            //    (strictly clear of ramps at Z=-137 X=36..54 / 74..92, Z=-104 doors at 36/92, dispatch rooms Z=-139, spawn 64,-127 & cam 23!)
            Vector3[] shExtraPallets =
            {
                new Vector3(24f, fy, -124f), new Vector3(44f, fy, -126f),
                new Vector3(84f, fy, -126f), new Vector3(104f, fy, -124f),
                new Vector3(18f, fy, -108.5f), new Vector3(58f, fy, -108.5f),
                new Vector3(70f, fy, -108.5f), new Vector3(110f, fy, -108.5f),
                new Vector3(49f, fy, -144.5f), new Vector3(79f, fy, -144.5f),
            };
            for (int i = 0; i < shExtraPallets.Length; i++)
            {
                Vector3 pp = shExtraPallets[i];
                if (!IsPass4SpotClear(pp.x, pp.z, f, 2.3f, 2.6f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P4_SH_PalletCol_F{f}_{i}", geomParent, pp + new Vector3(0f, 0.85f, 0f), new Vector3(4.2f, 1.70f, 2.4f));
                BuildPalletCrateClusterVisuals(propsParent, $"P4_SH_ExtraPallet_F{f}_{i}", pp, 4.2f, 2.4f, i * 3 + f, m);
                stats.LoadingAndBohPalletAndCrateStacks++;
            }

            // Open Industrial Steel Shelving Runs inside & beside Dispatch Offices + Perimeter Walls
            Vector3[] shShelves =
            {
                new Vector3(4.2f, fy, -114f), new Vector3(4.2f, fy, -138f),
                new Vector3(123.8f, fy, -114f), new Vector3(123.8f, fy, -138f),
                new Vector3(49f, fy, -134.5f), new Vector3(79f, fy, -134.5f),
            };
            for (int i = 0; i < shShelves.Length; i++)
            {
                Vector3 sp = shShelves[i];
                if (!IsPass4SpotClear(sp.x, sp.z, f, 2.1f, 2.4f))
                {
                    continue;
                }

                bool alongZ = i < 4;
                BuildIndustrialShelvingUnit(geomParent, propsParent, $"P4_SH_Shelf_F{f}_{i}", sp, 5.2f, alongZ, fy + 7.0f, m, palette);
                stats.LoadingAndBohShelvingUnits++;
            }

            // 5. Overhead Color-Coded Industrial Pipe Bundles + Dock Door Safety Bollards
            CreateVisualBox($"P4_SH_PipeRed_F{f}", propsParent, new Vector3(64f, fy + 6.25f, -120f), new Vector3(120f, 0.24f, 0.24f), m.PipeRed);
            CreateVisualBox($"P4_SH_PipeYel_F{f}", propsParent, new Vector3(64f, fy + 6.25f, -120.7f), new Vector3(120f, 0.22f, 0.22f), m.PipeYellow);
            CreateVisualBox($"P4_SH_PipeBlu_F{f}", propsParent, new Vector3(64f, fy + 6.25f, -132f), new Vector3(120f, 0.26f, 0.26f), m.PipeBlue);
            stats.LoadingAndBohPipeAndBollardRuns += 3;

            if (f == 0)
            {
                float[] dockXs = { 16f, 32f, 48f, 80f, 96f, 112f };
                for (int d = 0; d < dockXs.Length; d++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        CreateVisualCylinder($"P4_SH_Bollard_{d}_{side}", propsParent, new Vector3(dockXs[d] + side * 3.15f, 0.55f, -148.8f), new Vector3(0.24f, 0.55f, 0.24f), palette.GarageYellowStripe);
                    }

                    stats.LoadingAndBohPipeAndBollardRuns++;
                }
            }
        }

        // --- B. Core BackOfHouse Service Ring (West X:-108..-96, East X:96..108, North Z:78..88, South Z:-88..-78, 2 floors) ---
        // 1. Replace all 8 solid BOH_StockRack_* blocks (2.2x3.1x3.8) with back-to-back open steel shelving bays matching exact bounds
        Vector3[] bohExistingRacks =
        {
            new Vector3(-78f, 0f, 83f),
            new Vector3(-30f, 0f, 83f), new Vector3(30f, 0f, 83f), new Vector3(78f, 0f, 83f),
            new Vector3(-78f, 0f, -83f), new Vector3(78f, 0f, -83f),
            new Vector3(102f, 0f, -46f), new Vector3(-102f, 0f, 46f),
        };
        for (int i = 0; i < bohExistingRacks.Length; i++)
        {
            Vector3 p = bohExistingRacks[i];
            BuildIndustrialShelvingVisuals(propsParent, $"P4_BOH_OpenRack_{i}_L", p + new Vector3(-0.54f, 0f, 0f), 3.8f, alongZ: true, m, palette);
            BuildIndustrialShelvingVisuals(propsParent, $"P4_BOH_OpenRack_{i}_R", p + new Vector3(0.54f, 0f, 0f), 3.8f, alongZ: true, m, palette);
            stats.LoadingAndBohShelvingUnits++;
        }

        // 2. 3 Forklifts along the West & East Loading Docks (right in view of Shot 10 at (-102, 1.7, -18) looking +Z!)
        Vector3[] bohForklifts =
        {
            new Vector3(-104.2f, 0f, 12.0f),
            new Vector3(-104.2f, 0f, 32.0f),
            new Vector3(104.2f, 0f, -18.0f),
        };
        for (int i = 0; i < bohForklifts.Length; i++)
        {
            Vector3 fp = bohForklifts[i];
            if (IsPass4SpotClear(fp.x, fp.z, 0, 2.2f, 2.6f))
            {
                BuildLowPolyForklift(geomParent, propsParent, $"P4_BOH_Forklift_{i}", fp, i < 2 ? 15f : 165f, m, palette);
                stats.LoadingAndBohForklifts++;
            }
        }

        // 3. Heavy Dumpsters tucked along West & East Loading Docks (leaving >= 5.5m wide service runway!)
        Vector3[] bohDumpsters =
        {
            new Vector3(-105.6f, 0f, -10.5f),
            new Vector3(-105.6f, 0f, 21.5f),
            new Vector3(105.6f, 0f, 48.0f),
            new Vector3(54.0f, 0f, 85.8f),
        };
        for (int i = 0; i < bohDumpsters.Length; i++)
        {
            Vector3 dp = bohDumpsters[i];
            if (IsPass4SpotClear(dp.x, dp.z, 0, 2.1f, 2.4f))
            {
                BuildIndustrialDumpster(geomParent, propsParent, $"P4_BOH_Dumpster_{i}", dp, i < 3 ? 90f : 0f, i % 2 == 0 ? m.DumpsterGreen : m.DumpsterBlue, palette);
                stats.LoadingAndBohDumpsters++;
            }
        }

        // 4. Systematic BOH Pallet/Crate Stacks + Shelving along BOTH Ground & Upper Service Rings
        //    (strictly clear of X=+-108 CorePass openings at Z=-58/0/56, Z=+-88 openings at X=-68/0/68, and BOH ramps!)
        float[] bohFloors = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < bohFloors.Length; f++)
        {
            float fy = bohFloors[f];

            Vector3[] bohCrates =
            {
                new Vector3(-98.2f, fy, -12f), new Vector3(-98.2f, fy, 18f), new Vector3(-98.2f, fy, 36f),
                new Vector3(-105.5f, fy, -44f), new Vector3(-105.5f, fy, 68f),
                new Vector3(98.2f, fy, -34f), new Vector3(98.2f, fy, 10f), new Vector3(98.2f, fy, 42f),
                new Vector3(-52f, fy, 80.2f), new Vector3(18f, fy, 80.2f), new Vector3(52f, fy, 80.2f),
                new Vector3(-52f, fy, -80.2f), new Vector3(18f, fy, -80.2f), new Vector3(52f, fy, -80.2f),
            };
            for (int i = 0; i < bohCrates.Length; i++)
            {
                Vector3 cp = bohCrates[i];
                if (!IsPass4SpotClear(cp.x, cp.z, f, 2.2f, 2.4f))
                {
                    continue;
                }

                // Keep BOH West ramp (-102, -38..-20) & East ramp (102, 20..38) completely clear
                if (cp.x < -96f && cp.z > -41f && cp.z < -17f)
                {
                    continue;
                }

                if (cp.x > 96f && cp.z > 17f && cp.z < 41f)
                {
                    continue;
                }

                bool alongZ = Mathf.Abs(cp.x) > 95f;
                Vector3 colSz = alongZ ? new Vector3(1.9f, 1.65f, 3.6f) : new Vector3(3.6f, 1.65f, 1.9f);
                CreateInvisibleNavBlocker($"P4_BOH_CrateCol_F{f}_{i}", geomParent, cp + new Vector3(0f, 0.82f, 0f), colSz);
                BuildPalletCrateClusterVisuals(propsParent, $"P4_BOH_Crate_F{f}_{i}", cp, colSz.x, colSz.z, i + f * 5, m);
                stats.LoadingAndBohPalletAndCrateStacks++;
            }

            // Additional wall-mounted color-coded conduit/pipe racks along West & East BOH tunnels (visible in Shot 10!)
            CreateVisualBox($"P4_BOH_WallPipeW_Red_F{f}", propsParent, new Vector3(-96.55f, fy + 4.35f, 0f), new Vector3(0.22f, 0.22f, 152f), m.PipeRed);
            CreateVisualBox($"P4_BOH_WallPipeW_Yel_F{f}", propsParent, new Vector3(-96.55f, fy + 3.85f, 0f), new Vector3(0.22f, 0.22f, 152f), m.PipeYellow);
            CreateVisualBox($"P4_BOH_WallPipeE_Blu_F{f}", propsParent, new Vector3(96.55f, fy + 4.35f, 0f), new Vector3(0.22f, 0.22f, 152f), m.PipeBlue);
            stats.LoadingAndBohPipeAndBollardRuns += 3;
        }
    }

    // =========================================================================
    // 4. PASS 2 ROUND 5 CRITIQUE FIXES (Replace Placeholders + ~3x Grid Fill)
    // =========================================================================
    private static void BuildPass2RetailFixesAndDensityFill(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        MallPalette palette,
        Pass4Materials m,
        TMP_FontAsset signFont,
        ref Pass4PlacementStats stats)
    {
        // --- A. FOOD COURT: Replace 6 solid orange blocks with proper 6-seat wooden tables + ~3x dense grid! ---
        for (int i = 0; i < EvadeMallLayout.FoodCourtIslands.Length; i++)
        {
            EvadeMallRect r = EvadeMallLayout.FoodCourtIslands[i];
            BuildLongFoodCourtTableVisuals(propsParent, $"P4_FC_ReplacedTable_{i}", r, m.TableWalnut, m.ChairColors[i % m.ChairColors.Length], palette);
            stats.FoodCourtReplacedTables++;
        }

        // Tight systematic grid filling the vast Food Court floor (step 6.2m x 6.0m -> ~4.2m chase lanes!)
        float[] fcXs = { -24.5f, -18.5f, -12.5f, -6.5f, 0f, 6.5f, 12.5f, 18.5f, 24.5f };
        float[] fcZs = { -33.5f, -39.5f, -45.5f, -51.5f, -57.5f, -63.5f, -69.5f };
        int fcIdx = 0;
        for (int ix = 0; ix < fcXs.Length; ix++)
        {
            for (int iz = 0; iz < fcZs.Length; iz++)
            {
                float x = fcXs[ix];
                float z = fcZs[iz];

                // Keep FoodCourtIslands & Pass-2 table sets & camera 02 (0, 1.7, -34) clear!
                if (Mathf.Abs(x) < 3.6f && z > -38.5f)
                {
                    continue;
                }

                if (IsInsideExpandedRectArray(EvadeMallLayout.FoodCourtIslands, x, z, 2.3f))
                {
                    continue;
                }

                if (IsNearPass2FoodCourtTable(x, z))
                {
                    continue;
                }

                if (!IsPass4SpotClear(x, z, 0, 2.2f, 2.6f))
                {
                    continue;
                }

                BuildCompactDiningSet(geomParent, propsParent, $"P4_FC_GridTbl_{fcIdx}", new Vector3(x, 0f, z), m.TableWalnut, m.ChairColors[fcIdx % m.ChairColors.Length], palette);
                fcIdx++;
                stats.FoodCourtAddedTableSets++;
            }
        }

        // Add potted ficus trees & trash/tray stations framing the Food Court edges
        Vector3[] fcPlanters =
        {
            new Vector3(-22f, 0f, -31f), new Vector3(22f, 0f, -31f),
            new Vector3(-22f, 0f, -72f), new Vector3(22f, 0f, -72f),
        };
        for (int i = 0; i < fcPlanters.Length; i++)
        {
            if (IsPass4SpotClear(fcPlanters[i].x, fcPlanters[i].z, 0, 2.0f, 2.2f))
            {
                BuildArchitecturalPlanterWithTree(geomParent, propsParent, $"P4_FC_Tree_{i}", fcPlanters[i], m.EastLimestone, palette.VendorRedTrim, m);
                stats.FoodCourtAddedTableSets++;
            }
        }

        // --- B. CORE DEPARTMENT STORE: Replace 20 solid maroon blocks with open steel apparel gondolas + ~3x grid! ---
        float[] coreDeptFloors = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < coreDeptFloors.Length; f++)
        {
            float fy = coreDeptFloors[f];

            // Replace every DeptStoreRackIslands block with an open double-sided steel clothing gondola (zero buried goods!)
            for (int i = 0; i < EvadeMallLayout.DeptStoreRackIslands.Length; i++)
            {
                EvadeMallRect r = EvadeMallLayout.DeptStoreRackIslands[i];
                BuildOpenApparelGondolaVisuals(propsParent, $"P4_CoreDept_Gondola_F{f}_{i}", r, fy, isHomeFloor: (f == 1), m, palette);
                stats.CoreDeptReplacedGondolas++;
            }

            // Systematic dense grid of additional clothing racks, folded-apparel tables & sculpted mannequins
            float[] cdXs = { -88f, -79f, -70f, -60f, -51f, -42f };
            float[] cdZs = { 18f, 28f, 38f, 52f, 57f, 68f, 73f };
            int cdIdx = 0;
            for (int ix = 0; ix < cdXs.Length; ix++)
            {
                for (int iz = 0; iz < cdZs.Length; iz++)
                {
                    float x = cdXs[ix];
                    float z = cdZs[iz];

                    // Keep central escalator well ([-74..-56] x [39..53]), doors, columns, existing racks & camera 06 clear!
                    if (x > -76.5f && x < -53.5f && z > 36.5f && z < 55.5f)
                    {
                        continue;
                    }

                    if (Mathf.Abs(x - (-65f)) < 3.4f && z < 35f)
                    {
                        continue; // Keep Shot 06 sightline down center open
                    }

                    if (Mathf.Abs(x - (-52f)) < 5.2f && z < 20.5f)
                    {
                        continue; // Keep South entrance door open
                    }

                    if (Mathf.Abs(x - (-65f)) < 4.5f && z > 72f)
                    {
                        continue; // Keep North BOH door open
                    }

                    if (IsInsideExpandedRectArray(EvadeMallLayout.DeptStoreRackIslands, x, z, 2.2f)
                        || IsInsideExpandedRectArray(EvadeMallLayout.DeptStoreFittingRoomStrips, x, z, 2.2f))
                    {
                        continue;
                    }

                    if (IsNearCoreDeptColumn(x, z) || !IsPass4SpotClear(x, z, f, 2.2f, 2.6f))
                    {
                        continue;
                    }

                    int kind = (ix + iz + f) % 3;
                    if (kind == 0)
                    {
                        BuildOpenClothingRackProp(geomParent, propsParent, $"P4_CoreDept_Rack_F{f}_{cdIdx}", new Vector3(x, fy, z), m, palette, cdIdx);
                    }
                    else if (kind == 1)
                    {
                        BuildFoldedDisplayTableProp(geomParent, propsParent, $"P4_CoreDept_Table_F{f}_{cdIdx}", new Vector3(x, fy, z), m, cdIdx);
                    }
                    else
                    {
                        BuildSculptedMannequinProp(geomParent, propsParent, $"P4_CoreDept_Man_F{f}_{cdIdx}", new Vector3(x, fy, z), m, cdIdx);
                    }

                    cdIdx++;
                    stats.CoreDeptAddedProps++;
                }
            }
        }

        // --- C. EAST ANCHOR STORE: Replace 24 solid blocks with open walnut/steel boutique gondolas + ~3x grid! ---
        float[] expFloors = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < expFloors.Length; f++)
        {
            float fy = expFloors[f];

            for (int i = 0; i < EvadeMallLayout.EastAnchorDisplayIslands.Length; i++)
            {
                EvadeMallRect r = EvadeMallLayout.EastAnchorDisplayIslands[i];
                BuildOpenApparelGondolaVisuals(propsParent, $"P4_Anchor_Gondola_F{f}_{i}", r, fy, isHomeFloor: (f > 0), m, palette);
                stats.EastAnchorReplacedGondolas++;
            }

            // Systematic boutique grid across North, Mid, and South sales floors (clear of ramps, baffles, divider walls, counters & Shot 15!)
            float[] eaXs = { 136f, 146f, 155f, 164f, 173f, 180f, 192f };
            float[] eaZs = { -52f, -40f, -29f, -12f, 0f, 12f, 29f, 40f, 52f };
            int eaIdx = 0;
            for (int ix = 0; ix < eaXs.Length; ix++)
            {
                for (int iz = 0; iz < eaZs.Length; iz++)
                {
                    float x = eaXs[ix];
                    float z = eaZs[iz];

                    // Keep central criss-cross ramps (X:153..175, Z=-13..-7 & Z=7..13) & divider walls (Z=+-18, Z=+-24, X=184) clear
                    if (x > 152f && x < 176f && (Mathf.Abs(z - 10f) < 5.5f || Mathf.Abs(z - (-10f)) < 5.5f))
                    {
                        continue;
                    }

                    if (Mathf.Abs(z - 18f) < 3.2f || Mathf.Abs(z - (-18f)) < 3.2f || Mathf.Abs(x - 184f) < 3.2f)
                    {
                        continue;
                    }

                    if (x < 155f && (Mathf.Abs(z - 24f) < 3.2f || Mathf.Abs(z - (-24f)) < 3.2f))
                    {
                        continue; // Keep showroom baffles clear
                    }

                    if (IsInsideExpandedRectArray(EvadeMallLayout.EastAnchorDisplayIslands, x, z, 2.3f)
                        || IsInsideExpandedRectArray(EvadeMallLayout.EastAnchorCounters, x, z, 2.5f))
                    {
                        continue;
                    }

                    if (!IsPass4SpotClear(x, z, f, 2.3f, 3.0f))
                    {
                        continue;
                    }

                    int kind = (ix + iz + f) % 4;
                    if (kind == 0)
                    {
                        BuildOpenClothingRackProp(geomParent, propsParent, $"P4_Anchor_Rack_F{f}_{eaIdx}", new Vector3(x, fy, z), m, palette, eaIdx);
                    }
                    else if (kind == 1)
                    {
                        BuildFoldedDisplayTableProp(geomParent, propsParent, $"P4_Anchor_Tbl_F{f}_{eaIdx}", new Vector3(x, fy, z), m, eaIdx);
                    }
                    else if (kind == 2)
                    {
                        BuildSculptedMannequinProp(geomParent, propsParent, $"P4_Anchor_Man_F{f}_{eaIdx}", new Vector3(x, fy, z), m, eaIdx);
                    }
                    else
                    {
                        BuildNordicShowroomVignette(geomParent, propsParent, $"P4_Anchor_Vig_F{f}_{eaIdx}", new Vector3(x, fy, z), f + eaIdx, m, palette);
                    }

                    eaIdx++;
                    stats.EastAnchorAddedProps++;
                }
            }
        }

        // --- D. SUPERMARKET: Fill Foreground & Empty East Half (Produce Bins, Freezers, Carts, Extra 3D Gondolas) ---
        for (int f = 0; f < expFloors.Length; f++)
        {
            float fy = expFloors[f];

            // Refrigerated Glass-Door Freezer & Dairy Cases along North exterior wall (Z = 148.6)
            float[] freezerXs = { -116f, -98f, -76f, -54f, -32f, -14f };
            for (int i = 0; i < freezerXs.Length; i++)
            {
                float fx = freezerXs[i];
                if (!IsPass4SpotClear(fx, 148.4f, f, 2.2f, 2.4f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P4_Market_FreezerCol_F{f}_{i}", geomParent, new Vector3(fx, fy + 1.25f, 148.4f), new Vector3(7.2f, 2.5f, 1.4f));
                CreateInvisibleBlocker($"P4_Market_FreezerClip_F{f}_{i}", geomParent, new Vector3(fx, fy + 4.75f, 148.4f), new Vector3(7.2f, 4.5f, 1.4f));
                CreateVisualBox($"P4_Market_FreezerBody_F{f}_{i}", propsParent, new Vector3(fx, fy + 1.25f, 148.55f), new Vector3(7.1f, 2.45f, 1.2f), m.FreezerCaseWhite);
                for (int door = 0; door < 5; door++)
                {
                    float dx = fx - 2.6f + door * 1.3f;
                    CreateVisualBox($"P4_Market_FreezerGlass_F{f}_{i}_{door}", propsParent, new Vector3(dx, fy + 1.35f, 147.90f), new Vector3(1.12f, 1.75f, 0.08f), palette.RailingGlass);
                    CreateVisualBox($"P4_Market_FreezerGlow_F{f}_{i}_{door}", propsParent, new Vector3(dx, fy + 2.30f, 147.92f), new Vector3(1.10f, 0.14f, 0.10f), palette.LightFixtureEmissive);
                }

                stats.SupermarketAddedProps++;
            }

            // Systematic Grid of Slanted Produce Bins (packed with 3D colorful fruit/veg puffs!) across Foreground & East Half!
            float[] prodXs = { -82f, -72f, -62f, -52f, -40f, -28f, -10f };
            float[] prodZs = { 113f, 121f, 134f, 142f };
            int pIdx = 0;
            for (int ix = 0; ix < prodXs.Length; ix++)
            {
                for (int iz = 0; iz < prodZs.Length; iz++)
                {
                    float px = prodXs[ix];
                    float pz = prodZs[iz];

                    // Keep Supermarket ramps (Z=127, X=-80..-62 & -48..-30), doors (-92/104, -36/104, 0/127), checkouts & Shot 19 (-103, 110) clear!
                    if (pz > 122.5f && pz < 131.5f && ((px > -83f && px < -59f) || (px > -51f && px < -27f)))
                    {
                        continue;
                    }

                    if (pz < 115f && (Mathf.Abs(px - (-92f)) < 6.5f || Mathf.Abs(px - (-36f)) < 6.5f))
                    {
                        continue;
                    }

                    if (IsInsideExpandedRectArray(EvadeMallLayout.SupermarketGondolas, px, pz, 2.2f)
                        || IsInsideExpandedRectArray(EvadeMallLayout.SupermarketCheckoutLanes, px, pz, 2.4f)
                        || IsInsideExpandedRectArray(EvadeMallLayout.SupermarketDiningIslands, px, pz, 2.4f))
                    {
                        continue;
                    }

                    if (!IsPass4SpotClear(px, pz, f, 2.2f, 2.8f))
                    {
                        continue;
                    }

                    if ((ix + iz) % 3 == 0)
                    {
                        BuildProduceDisplayBin(geomParent, propsParent, $"P4_Market_Produce_F{f}_{pIdx}", new Vector3(px, fy, pz), m, pIdx);
                    }
                    else if ((ix + iz) % 3 == 1)
                    {
                        Build3DStockedMiniGondola(geomParent, propsParent, $"P4_Market_3DShelf_F{f}_{pIdx}", new Vector3(px, fy, pz), m, palette, pIdx);
                    }
                    else
                    {
                        BuildShoppingCartCluster(geomParent, propsParent, $"P4_Market_Carts_F{f}_{pIdx}", new Vector3(px, fy, pz), palette, m);
                    }

                    pIdx++;
                    stats.SupermarketAddedProps++;
                }
            }
        }

        // --- E. NORDIC WAREHOUSE: Prominent Nordic Furniture Showrooms in Central Promenade (visible in Shot 20!) + Carts ---
        for (int f = 0; f < expFloors.Length; f++)
        {
            float fy = expFloors[f];

            // Prominent Showroom Display Platforms flanking the wide central spine (X = -168 & -160? Keep 5m center aisle clear!)
            // Shot 20 is at (-164, 1.7, 84) looking at (-164, 2.8, 134): place rich Nordic sofa/rug/lamp/bookcase vignettes
            // at X = -169 and X = -159 (leaving a crisp 5.2m center chase spine X:-166.6..-161.4!) AND across Z = 128..140!
            Vector3[] nordicShowSpots =
            {
                new Vector3(-168.5f, fy, 98.0f), new Vector3(-159.5f, fy, 98.0f),
                new Vector3(-168.5f, fy, 112.0f), new Vector3(-159.5f, fy, 112.0f),
                new Vector3(-168.5f, fy, 126.0f), new Vector3(-159.5f, fy, 126.0f),
                new Vector3(-184.0f, fy, 131.0f), new Vector3(-144.0f, fy, 131.0f),
                new Vector3(-164.0f, fy, 136.0f),
                new Vector3(-184.0f, fy, 84.5f), new Vector3(-144.0f, fy, 84.5f),
            };
            for (int i = 0; i < nordicShowSpots.Length; i++)
            {
                Vector3 np = nordicShowSpots[i];
                if (!IsPass4SpotClear(np.x, np.z, f, 2.4f, 3.2f))
                {
                    continue;
                }

                if (i % 3 == 2)
                {
                    BuildNordicFlatbedCart(geomParent, propsParent, $"P4_Nordic_Cart_F{f}_{i}", np, m, palette);
                }
                else
                {
                    BuildNordicShowroomVignette(geomParent, propsParent, $"P4_Nordic_Vig_F{f}_{i}", np, i + f, m, palette);
                }

                stats.NordicAddedVignettesAndCarts++;
            }
        }
    }

    // =========================================================================
    // Composite Prop Helpers (1:1 Collider-Matched Visuals)
    // =========================================================================
    private static void BuildModernLoungeBench(Transform geomParent, Transform propsParent, string name, Vector3 pos, float yaw, Pass4Materials m, MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        bool alongZ = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.5f;
        Vector3 colSz = alongZ ? new Vector3(1.1f, 0.85f, 3.2f) : new Vector3(3.2f, 0.85f, 1.1f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.42f, 0f), colSz);

        CreateVisualRotatedBox(name + "_Frame", propsParent, pos + rot * new Vector3(0f, 0.22f, 0f), new Vector3(3.0f, 0.40f, 0.96f), rot, m.WestSlate);
        CreateVisualRotatedBox(name + "_Seat", propsParent, pos + rot * new Vector3(0f, 0.48f, 0f), new Vector3(2.92f, 0.16f, 0.90f), rot, m.WestUpholsteryBlue);
        CreateVisualRotatedBox(name + "_Back", propsParent, pos + rot * new Vector3(0f, 0.72f, -0.38f), new Vector3(2.40f, 0.36f, 0.16f), rot, m.WestCobalt);
        CreateVisualRotatedBox(name + "_Trim", propsParent, pos + rot * new Vector3(0f, 0.10f, 0.48f), new Vector3(2.90f, 0.08f, 0.06f), rot, m.WestCyanGlow);
    }

    private static void BuildArchitecturalPlanterWithTree(Transform geomParent, Transform propsParent, string name, Vector3 pos, Material boxMat, Material trimMat, Pass4Materials m)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.50f, 0f), new Vector3(2.2f, 1.0f, 2.2f));
        CreateVisualBox(name + "_Box", propsParent, pos + new Vector3(0f, 0.45f, 0f), new Vector3(2.1f, 0.90f, 2.1f), boxMat);
        CreateVisualBox(name + "_Lip", propsParent, pos + new Vector3(0f, 0.92f, 0f), new Vector3(2.22f, 0.10f, 2.22f), trimMat);
        CreateVisualBox(name + "_Soil", propsParent, pos + new Vector3(0f, 0.88f, 0f), new Vector3(1.85f, 0.06f, 1.85f), m.SoilDark);
        BuildCompactPottedTreeVisual(propsParent, name + "_Tree", pos + new Vector3(0f, 0.90f, 0f), 2.3f, m);
    }

    private static void BuildTerracottaUrnTree(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 1.1f, 1.6f));
        CreateVisualCylinder(name + "_Base", propsParent, pos + new Vector3(0f, 0.12f, 0f), new Vector3(1.35f, 0.12f, 1.35f), m.EastLimestone);
        CreateVisualCylinder(name + "_Urn", propsParent, pos + new Vector3(0f, 0.58f, 0f), new Vector3(1.25f, 0.42f, 1.25f), m.EastTerracotta);
        CreateVisualCylinder(name + "_Rim", propsParent, pos + new Vector3(0f, 1.02f, 0f), new Vector3(1.42f, 0.09f, 1.42f), m.EastCopper);
        BuildCompactPottedTreeVisual(propsParent, name + "_Tree", pos + new Vector3(0f, 1.02f, 0f), 2.2f, m);
        CreateVisualFoliagePuff(name + "_BloomA", propsParent, pos + new Vector3(0.42f, 1.18f, 0.25f), new Vector3(0.42f, 0.34f, 0.42f), m.BlossomColors[0]);
        CreateVisualFoliagePuff(name + "_BloomB", propsParent, pos + new Vector3(-0.38f, 1.18f, -0.25f), new Vector3(0.42f, 0.34f, 0.42f), m.BlossomColors[1]);
    }

    private static void BuildCompactPottedTreeVisual(Transform propsParent, string name, Vector3 basePos, float height, Pass4Materials m)
    {
        float trunkH = height * 0.56f;
        CreateVisualCylinder(name + "_Trunk", propsParent, basePos + new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.24f, trunkH * 0.5f, 0.24f), m.TrunkBark);
        Vector3 top = basePos + new Vector3(0f, trunkH + 0.45f, 0f);
        CreateVisualFoliagePuff(name + "_CanC", propsParent, top + new Vector3(0f, 0.35f, 0f), new Vector3(1.45f, 1.25f, 1.45f), m.FoliageMid);
        CreateVisualFoliagePuff(name + "_CanA", propsParent, top + new Vector3(0.55f, -0.05f, 0.35f), new Vector3(1.10f, 0.95f, 1.10f), m.FoliageBright);
        CreateVisualFoliagePuff(name + "_CanB", propsParent, top + new Vector3(-0.52f, -0.05f, -0.35f), new Vector3(1.10f, 0.95f, 1.10f), m.FoliageDeep);
    }

    private static void BuildRealConservatoryTree(Transform geomParent, Transform propsParent, string name, Vector3 basePos, float trunkH, bool addCollider, Pass4Materials m)
    {
        if (addCollider)
        {
            CreateInvisibleNavBlocker(name + "_Col", geomParent, basePos + new Vector3(0f, 0.65f, 0f), new Vector3(1.75f, 1.3f, 1.75f));
            CreateVisualCylinder(name + "_Planter", propsParent, basePos + new Vector3(0f, 0.32f, 0f), new Vector3(1.65f, 0.32f, 1.65f), m.EastLimestone);
            CreateVisualCylinder(name + "_Soil", propsParent, basePos + new Vector3(0f, 0.62f, 0f), new Vector3(1.45f, 0.05f, 1.45f), m.SoilDark);
        }

        float startY = addCollider ? 0.58f : 0f;
        CreateVisualCylinder(name + "_Trunk", propsParent, basePos + new Vector3(0f, startY + trunkH * 0.5f, 0f), new Vector3(0.38f, trunkH * 0.5f, 0.38f), m.TrunkBark);
        // 3 angled wooden boughs branching into the canopy
        Vector3 crownBase = basePos + new Vector3(0f, startY + trunkH * 0.78f, 0f);
        CreateVisualRotatedCylinder(name + "_BoughA", propsParent, crownBase + new Vector3(0.55f, 0.45f, 0.35f), new Vector3(0.18f, 0.75f, 0.18f), Quaternion.Euler(28f, 0f, -34f), m.TrunkBark);
        CreateVisualRotatedCylinder(name + "_BoughB", propsParent, crownBase + new Vector3(-0.55f, 0.45f, 0.35f), new Vector3(0.18f, 0.75f, 0.18f), Quaternion.Euler(28f, 0f, 34f), m.TrunkBark);
        CreateVisualRotatedCylinder(name + "_BoughC", propsParent, crownBase + new Vector3(0f, 0.45f, -0.60f), new Vector3(0.18f, 0.75f, 0.18f), Quaternion.Euler(-34f, 0f, 0f), m.TrunkBark);

        // Multi-cluster lush foliage canopy (6 overlapping low-poly spheres in 3 shades of green)
        Vector3 crown = basePos + new Vector3(0f, startY + trunkH + 0.55f, 0f);
        float s = trunkH > 4.0f ? 1.35f : 1.0f;
        CreateVisualFoliagePuff(name + "_LeafTop", propsParent, crown + new Vector3(0f, 0.85f * s, 0f), new Vector3(2.2f * s, 1.7f * s, 2.2f * s), m.FoliageBright);
        CreateVisualFoliagePuff(name + "_LeafMid", propsParent, crown, new Vector3(2.6f * s, 1.6f * s, 2.6f * s), m.FoliageMid);
        CreateVisualFoliagePuff(name + "_LeafNE", propsParent, crown + new Vector3(1.1f * s, 0.1f, 0.9f * s), new Vector3(1.7f * s, 1.35f * s, 1.7f * s), m.FoliageBright);
        CreateVisualFoliagePuff(name + "_LeafNW", propsParent, crown + new Vector3(-1.1f * s, 0.15f, 0.85f * s), new Vector3(1.7f * s, 1.35f * s, 1.7f * s), m.FoliageDeep);
        CreateVisualFoliagePuff(name + "_LeafSE", propsParent, crown + new Vector3(1.0f * s, -0.05f, -0.95f * s), new Vector3(1.7f * s, 1.3f * s, 1.7f * s), m.FoliageDeep);
        CreateVisualFoliagePuff(name + "_LeafSW", propsParent, crown + new Vector3(-1.05f * s, -0.05f, -0.95f * s), new Vector3(1.7f * s, 1.3f * s, 1.7f * s), m.FoliageMid);
    }

    private static void BuildRaisedFlowerBed(Transform geomParent, Transform propsParent, string name, Vector3 pos, float sizeX, float sizeZ, int seed, Pass4Materials m)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.38f, 0f), new Vector3(sizeX, 0.76f, sizeZ));
        CreateVisualBox(name + "_Curb", propsParent, pos + new Vector3(0f, 0.28f, 0f), new Vector3(sizeX, 0.56f, sizeZ), m.EastLimestone);
        CreateVisualBox(name + "_Soil", propsParent, pos + new Vector3(0f, 0.56f, 0f), new Vector3(sizeX - 0.30f, 0.08f, sizeZ - 0.30f), m.SoilDark);

        int cols = Mathf.Max(3, Mathf.FloorToInt((sizeX - 0.5f) / 0.72f));
        for (int c = 0; c < cols; c++)
        {
            float fx = pos.x - (sizeX * 0.5f - 0.55f) + c * ((sizeX - 1.1f) / Mathf.Max(1, cols - 1));
            for (int r = -1; r <= 1; r += 2)
            {
                float fz = pos.z + r * (sizeZ * 0.22f);
                CreateVisualFoliagePuff($"{name}_Bush_{c}_{r}", propsParent, new Vector3(fx, pos.y + 0.70f, fz), new Vector3(0.58f, 0.36f, 0.58f), (c + r) % 2 == 0 ? m.FoliageMid : m.FoliageBright);
                CreateVisualFoliagePuff($"{name}_Bloom_{c}_{r}", propsParent, new Vector3(fx, pos.y + 0.90f, fz), new Vector3(0.36f, 0.24f, 0.36f), m.BlossomColors[(seed + c + (r > 0 ? 1 : 0)) % m.BlossomColors.Length]);
            }
        }
    }

    private static void BuildBoxwoodHedge(Transform geomParent, Transform propsParent, string name, Vector3 pos, float length, bool alongZ, Pass4Materials m)
    {
        Vector3 colSz = alongZ ? new Vector3(1.05f, 1.05f, length) : new Vector3(length, 1.05f, 1.05f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.52f, 0f), colSz);
        CreateVisualBox(name + "_Curb", propsParent, pos + new Vector3(0f, 0.14f, 0f), alongZ ? new Vector3(1.05f, 0.28f, length) : new Vector3(length, 0.28f, 1.05f), m.EastLimestone);
        CreateVisualBox(name + "_Core", propsParent, pos + new Vector3(0f, 0.64f, 0f), alongZ ? new Vector3(0.86f, 0.78f, length - 0.16f) : new Vector3(length - 0.16f, 0.78f, 0.86f), m.FoliageDeep);

        int puffs = Mathf.Max(4, Mathf.RoundToInt(length / 0.85f));
        for (int i = 0; i < puffs; i++)
        {
            float d = Mathf.Lerp(-length * 0.42f, length * 0.42f, i / (float)(puffs - 1));
            Vector3 pp = pos + (alongZ ? new Vector3(0f, 0.96f, d) : new Vector3(d, 0.96f, 0f));
            CreateVisualFoliagePuff($"{name}_Top_{i}", propsParent, pp, new Vector3(0.92f, 0.54f, 0.92f), i % 2 == 0 ? m.FoliageMid : m.FoliageBright);
        }
    }

    private static void BuildGardenParkBench(Transform geomParent, Transform propsParent, string name, Vector3 pos, float yaw, Pass4Materials m)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.46f, 0f), new Vector3(2.4f, 0.92f, 0.90f));
        CreateVisualRotatedBox(name + "_Seat", propsParent, pos + rot * new Vector3(0f, 0.45f, 0.04f), new Vector3(2.25f, 0.10f, 0.52f), rot, m.GardenWood);
        CreateVisualRotatedBox(name + "_Back", propsParent, pos + rot * new Vector3(0f, 0.76f, -0.22f), new Vector3(2.25f, 0.34f, 0.10f), rot * Quaternion.Euler(-12f, 0f, 0f), m.GardenWood);
        for (int side = -1; side <= 1; side += 2)
        {
            CreateVisualRotatedBox($"{name}_Arm_{side}", propsParent, pos + rot * new Vector3(side * 1.06f, 0.36f, 0f), new Vector3(0.12f, 0.72f, 0.64f), rot, m.IronGreen);
        }
    }

    private static void BuildCourtKiosk(Transform geomParent, Transform propsParent, string name, Vector3 pos, float ceilingY, Material baseMat, Material trimMat, Material accentMat, MallPalette palette)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 1.55f, 0f), new Vector3(3.6f, 3.1f, 2.4f));
        float clipH = Mathf.Max(0.8f, ceilingY - (pos.y + 3.1f));
        CreateInvisibleBlocker(name + "_Clip", geomParent, pos + new Vector3(0f, 3.1f + clipH * 0.5f, 0f), new Vector3(3.6f, clipH, 2.4f));

        CreateVisualBox(name + "_Base", propsParent, pos + new Vector3(0f, 0.52f, 0f), new Vector3(3.45f, 1.04f, 2.25f), baseMat);
        CreateVisualBox(name + "_Counter", propsParent, pos + new Vector3(0f, 1.08f, 0f), new Vector3(3.60f, 0.10f, 2.40f), trimMat);
        CreateVisualBox(name + "_GlassCase", propsParent, pos + new Vector3(0f, 1.46f, 0f), new Vector3(2.85f, 0.66f, 1.75f), palette.RailingGlass);
        CreateVisualBox(name + "_Canopy", propsParent, pos + new Vector3(0f, 2.86f, 0f), new Vector3(3.75f, 0.32f, 2.55f), trimMat);
        CreateVisualBox(name + "_Accent", propsParent, pos + new Vector3(0f, 3.06f, 0f), new Vector3(3.82f, 0.12f, 2.62f), accentMat);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                CreateVisualCylinder($"{name}_Post_{sx}_{sz}", propsParent, pos + new Vector3(sx * 1.55f, 1.95f, sz * 0.95f), new Vector3(0.12f, 0.88f, 0.12f), palette.BrushedSteel);
            }
        }
    }

    private static void BuildHeritageBistroSet(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, MallPalette palette)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.45f, 0f), new Vector3(2.3f, 0.90f, 2.3f));
        CreateVisualCylinder(name + "_Ped", propsParent, pos + new Vector3(0f, 0.38f, 0f), new Vector3(0.18f, 0.38f, 0.18f), m.EastCopper);
        CreateVisualCylinder(name + "_Top", propsParent, pos + new Vector3(0f, 0.78f, 0f), new Vector3(1.18f, 0.05f, 1.18f), m.TableWalnut);
        CreateVisualCylinder(name + "_Lamp", propsParent, pos + new Vector3(0f, 0.96f, 0f), new Vector3(0.18f, 0.16f, 0.18f), m.EastWarmGold);

        Vector3[] offs = { new Vector3(0f, 0f, 0.86f), new Vector3(0f, 0f, -0.86f), new Vector3(0.86f, 0f, 0f), new Vector3(-0.86f, 0f, 0f) };
        float[] yaws = { 180f, 0f, -90f, 90f };
        for (int c = 0; c < 4; c++)
        {
            Quaternion rot = Quaternion.Euler(0f, yaws[c], 0f);
            Vector3 cp = pos + offs[c];
            CreateVisualRotatedBox($"{name}_ChLeg_{c}", propsParent, cp + new Vector3(0f, 0.22f, 0f), new Vector3(0.42f, 0.44f, 0.42f), rot, palette.DarkTrim);
            CreateVisualRotatedBox($"{name}_ChSeat_{c}", propsParent, cp + new Vector3(0f, 0.46f, 0f), new Vector3(0.48f, 0.08f, 0.48f), rot, (c % 2 == 0) ? m.EastEmerald : m.EastTerracotta);
            CreateVisualRotatedBox($"{name}_ChBack_{c}", propsParent, cp + rot * new Vector3(0f, 0.68f, -0.22f), new Vector3(0.46f, 0.40f, 0.08f), rot, (c % 2 == 0) ? m.EastEmerald : m.EastTerracotta);
        }
    }

    private static void BuildLowPolyForklift(Transform geomParent, Transform propsParent, string name, Vector3 pos, float yaw, Pass4Materials m, MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        bool alongX = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.5f;
        Vector3 colSz = alongX ? new Vector3(3.4f, 2.25f, 1.55f) : new Vector3(1.55f, 2.25f, 3.4f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 1.12f, 0f), colSz);

        // Yellow counterweight body + rear weight + operator seat
        CreateVisualRotatedBox(name + "_Body", propsParent, pos + rot * new Vector3(0f, 0.68f, -0.30f), new Vector3(1.32f, 0.72f, 1.95f), rot, m.ForkliftYellow);
        CreateVisualRotatedBox(name + "_Weight", propsParent, pos + rot * new Vector3(0f, 0.78f, -1.18f), new Vector3(1.36f, 0.88f, 0.48f), rot, m.ForkliftDark);
        CreateVisualRotatedBox(name + "_Seat", propsParent, pos + rot * new Vector3(0f, 1.24f, -0.45f), new Vector3(0.56f, 0.44f, 0.52f), rot, m.ForkliftDark);

        // 4-post safety roll-cage & overhead roof guard + amber beacon
        CreateVisualRotatedBox(name + "_Roof", propsParent, pos + rot * new Vector3(0f, 2.15f, -0.22f), new Vector3(1.26f, 0.12f, 1.48f), rot, m.ForkliftDark);
        CreateVisualRotatedCylinder(name + "_Beacon", propsParent, pos + rot * new Vector3(0f, 2.30f, -0.78f), new Vector3(0.18f, 0.12f, 0.18f), rot, palette.EmergencyAmberEmissive);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            CreateVisualRotatedBox($"{name}_CageF_{sx}", propsParent, pos + rot * new Vector3(sx * 0.58f, 1.58f, 0.45f), new Vector3(0.10f, 1.12f, 0.10f), rot, m.ForkliftDark);
            CreateVisualRotatedBox($"{name}_CageR_{sx}", propsParent, pos + rot * new Vector3(sx * 0.58f, 1.58f, -0.88f), new Vector3(0.10f, 1.12f, 0.10f), rot, m.ForkliftDark);
        }

        // Twin vertical steel lift mast rails + steel forks + loaded wooden crate
        for (int side = -1; side <= 1; side += 2)
        {
            CreateVisualRotatedBox($"{name}_Mast_{side}", propsParent, pos + rot * new Vector3(side * 0.42f, 1.38f, 0.80f), new Vector3(0.14f, 2.35f, 0.18f), rot, m.ForkliftDark);
            CreateVisualRotatedBox($"{name}_Fork_{side}", propsParent, pos + rot * new Vector3(side * 0.36f, 0.22f, 1.38f), new Vector3(0.14f, 0.08f, 1.18f), rot, palette.BrushedSteel);
        }

        // Loaded pallet + cardboard box sitting on forks
        CreateVisualRotatedBox(name + "_LoadPal", propsParent, pos + rot * new Vector3(0f, 0.34f, 1.42f), new Vector3(1.18f, 0.16f, 1.12f), rot, m.CrateWood);
        CreateVisualRotatedBox(name + "_LoadBox", propsParent, pos + rot * new Vector3(0f, 0.82f, 1.42f), new Vector3(1.06f, 0.80f, 1.00f), rot, m.CardboardTan);

        // 4 chunky industrial wheels
        Quaternion wRot = rot * Quaternion.Euler(0f, 0f, 90f);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            CreateVisualRotatedCylinder($"{name}_WheelF_{sx}", propsParent, pos + rot * new Vector3(sx * 0.68f, 0.34f, 0.42f), new Vector3(0.68f, 0.14f, 0.68f), wRot, m.ForkliftDark);
            CreateVisualRotatedCylinder($"{name}_WheelR_{sx}", propsParent, pos + rot * new Vector3(sx * 0.66f, 0.28f, -0.92f), new Vector3(0.56f, 0.13f, 0.56f), wRot, m.ForkliftDark);
        }
    }

    private static void BuildPalletCrateClusterVisuals(Transform propsParent, string name, Vector3 pos, float sizeX, float sizeZ, int seed, Pass4Materials m)
    {
        int countX = Mathf.Max(1, Mathf.RoundToInt(sizeX / 1.65f));
        int countZ = Mathf.Max(1, Mathf.RoundToInt(sizeZ / 1.40f));
        float stepX = sizeX / countX;
        float stepZ = sizeZ / countZ;

        for (int ix = 0; ix < countX; ix++)
        {
            for (int iz = 0; iz < countZ; iz++)
            {
                float px = pos.x - sizeX * 0.5f + (ix + 0.5f) * stepX;
                float pz = pos.z - sizeZ * 0.5f + (iz + 0.5f) * stepZ;
                float pw = Mathf.Max(0.95f, stepX - 0.16f);
                float pd = Mathf.Max(0.95f, stepZ - 0.16f);
                string tag = $"{name}_{ix}_{iz}";

                // Slatted wooden pallet base (runners + top deck)
                CreateVisualBox(tag + "_RunL", propsParent, new Vector3(px - pw * 0.42f, pos.y + 0.06f, pz), new Vector3(0.14f, 0.12f, pd), m.CrateWood);
                CreateVisualBox(tag + "_RunR", propsParent, new Vector3(px + pw * 0.42f, pos.y + 0.06f, pz), new Vector3(0.14f, 0.12f, pd), m.CrateWood);
                CreateVisualBox(tag + "_Deck", propsParent, new Vector3(px, pos.y + 0.14f, pz), new Vector3(pw, 0.06f, pd), m.CrateWood);

                int style = (seed + ix * 2 + iz) % 3;
                if (style == 0)
                {
                    // Framed wooden shipping crate with diagonal brace
                    CreateVisualBox(tag + "_Crate", propsParent, new Vector3(px, pos.y + 0.72f, pz), new Vector3(pw * 0.90f, 1.08f, pd * 0.88f), m.CrateWood);
                    CreateVisualRotatedBox(tag + "_Brace", propsParent, new Vector3(px, pos.y + 0.72f, pz + pd * 0.45f), new Vector3(pw * 0.96f, 0.12f, 0.06f), Quaternion.Euler(0f, 0f, 34f), m.TableWalnut);
                }
                else if (style == 1)
                {
                    // Stacked cardboard cartons
                    CreateVisualBox(tag + "_BoxA", propsParent, new Vector3(px - pw * 0.22f, pos.y + 0.52f, pz), new Vector3(pw * 0.44f, 0.68f, pd * 0.84f), m.CardboardTan);
                    CreateVisualBox(tag + "_BoxB", propsParent, new Vector3(px + pw * 0.22f, pos.y + 0.48f, pz), new Vector3(pw * 0.42f, 0.60f, pd * 0.82f), m.CrateWood);
                    CreateVisualBox(tag + "_BoxTop", propsParent, new Vector3(px, pos.y + 1.12f, pz), new Vector3(pw * 0.74f, 0.54f, pd * 0.74f), m.CardboardTan);
                }
                else
                {
                    // Shrink-wrapped white industrial freight cube + top carton
                    CreateVisualBox(tag + "_Wrap", propsParent, new Vector3(px, pos.y + 0.78f, pz), new Vector3(pw * 0.88f, 1.20f, pd * 0.86f), m.ShrinkWrapWhite);
                    CreateVisualBox(tag + "_TopCap", propsParent, new Vector3(px, pos.y + 1.50f, pz), new Vector3(pw * 0.58f, 0.24f, pd * 0.58f), m.CardboardTan);
                }
            }
        }
    }

    private static void BuildIndustrialShelvingUnit(Transform geomParent, Transform propsParent, string name, Vector3 pos, float length, bool alongZ, float ceilingY, Pass4Materials m, MallPalette palette)
    {
        Vector3 colSz = alongZ ? new Vector3(1.15f, 2.95f, length) : new Vector3(length, 2.95f, 1.15f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 1.48f, 0f), colSz);
        float clipH = Mathf.Max(0.8f, ceilingY - (pos.y + 2.95f));
        CreateInvisibleBlocker(name + "_Clip", geomParent, pos + new Vector3(0f, 2.95f + clipH * 0.5f, 0f), new Vector3(colSz.x, clipH, colSz.z));
        BuildIndustrialShelvingVisuals(propsParent, name, pos, length, alongZ, m, palette);
    }

    private static void BuildIndustrialShelvingVisuals(Transform propsParent, string name, Vector3 pos, float length, bool alongZ, Pass4Materials m, MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, alongZ ? 0f : 90f, 0f);
        const float h = 2.95f;
        const float d = 1.05f;

        for (int p = 0; p < 3; p++)
        {
            float lz = Mathf.Lerp(-length * 0.48f, length * 0.48f, p * 0.5f);
            CreateVisualRotatedBox($"{name}_PostL_{p}", propsParent, pos + rot * new Vector3(-d * 0.46f, h * 0.5f, lz), new Vector3(0.12f, h, 0.12f), rot, m.RackBlue);
            CreateVisualRotatedBox($"{name}_PostR_{p}", propsParent, pos + rot * new Vector3(d * 0.46f, h * 0.5f, lz), new Vector3(0.12f, h, 0.12f), rot, m.RackBlue);
        }

        float[] tierYs = { 0.85f, 1.85f, 2.82f };
        for (int t = 0; t < tierYs.Length; t++)
        {
            CreateVisualRotatedBox($"{name}_Beam_{t}", propsParent, pos + rot * new Vector3(0f, tierYs[t], 0f), new Vector3(d, 0.10f, length), rot, m.RackOrange);
            for (int b = 0; b < 3; b++)
            {
                float bz = Mathf.Lerp(-length * 0.34f, length * 0.34f, b * 0.5f);
                Material boxMat = (b + t) % 3 == 0 ? m.CardboardTan : ((b + t) % 3 == 1 ? m.ShrinkWrapWhite : m.CrateWood);
                CreateVisualRotatedBox($"{name}_Cargo_{t}_{b}", propsParent, pos + rot * new Vector3(0f, tierYs[t] + 0.38f, bz), new Vector3(0.84f, 0.62f, length * 0.26f), rot, boxMat);
            }
        }
    }

    private static void BuildIndustrialDumpster(Transform geomParent, Transform propsParent, string name, Vector3 pos, float yaw, Material bodyMat, MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        bool alongZ = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.5f;
        Vector3 colSz = alongZ ? new Vector3(1.65f, 1.55f, 2.55f) : new Vector3(2.55f, 1.55f, 1.65f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.78f, 0f), colSz);

        CreateVisualRotatedBox(name + "_Tub", propsParent, pos + rot * new Vector3(0f, 0.72f, 0f), new Vector3(2.40f, 1.28f, 1.52f), rot, bodyMat);
        CreateVisualRotatedBox(name + "_Rim", propsParent, pos + rot * new Vector3(0f, 1.38f, 0f), new Vector3(2.52f, 0.10f, 1.62f), rot, bodyMat);
        CreateVisualRotatedBox(name + "_LidL", propsParent, pos + rot * new Vector3(-0.60f, 1.48f, 0f), new Vector3(1.16f, 0.12f, 1.56f), rot * Quaternion.Euler(6f, 0f, 0f), palette.DarkTrim);
        CreateVisualRotatedBox(name + "_LidR", propsParent, pos + rot * new Vector3(0.60f, 1.48f, 0f), new Vector3(1.16f, 0.12f, 1.56f), rot * Quaternion.Euler(6f, 0f, 0f), palette.DarkTrim);
        // Side fork pockets
        CreateVisualRotatedBox(name + "_PocketL", propsParent, pos + rot * new Vector3(-1.26f, 0.78f, 0f), new Vector3(0.16f, 0.24f, 0.52f), rot, palette.DarkTrim);
        CreateVisualRotatedBox(name + "_PocketR", propsParent, pos + rot * new Vector3(1.26f, 0.78f, 0f), new Vector3(0.16f, 0.24f, 0.52f), rot, palette.DarkTrim);
    }

    private static void BuildLongFoodCourtTableVisuals(Transform propsParent, string name, EvadeMallRect r, Material woodMat, Material chairMat, MallPalette palette)
    {
        // Proper long wooden dining table on brushed-steel pedestal legs (replaces giant solid orange block!)
        float tableW = r.SizeX - 0.35f;
        float tableD = 1.28f;
        CreateVisualBox(name + "_Top", propsParent, new Vector3(r.CenterX, 0.76f, r.CenterZ), new Vector3(tableW, 0.08f, tableD), woodMat);
        CreateVisualCylinder(name + "_LegL", propsParent, new Vector3(r.CenterX - tableW * 0.32f, 0.37f, r.CenterZ), new Vector3(0.18f, 0.37f, 0.18f), palette.BrushedSteel);
        CreateVisualCylinder(name + "_LegR", propsParent, new Vector3(r.CenterX + tableW * 0.32f, 0.37f, r.CenterZ), new Vector3(0.18f, 0.37f, 0.18f), palette.BrushedSteel);
        CreateVisualBox(name + "_BaseBar", propsParent, new Vector3(r.CenterX, 0.04f, r.CenterZ), new Vector3(tableW * 0.76f, 0.06f, 0.72f), palette.DarkTrim);

        // 6 properly seated chairs (3 per long side, clearly outside table rim — zero overlap!) + trays & cups
        for (int c = 0; c < 3; c++)
        {
            float cx = r.CenterX + (c - 1) * 1.15f;
            for (int side = -1; side <= 1; side += 2)
            {
                float cz = r.CenterZ + side * 1.08f;
                CreateVisualBox($"{name}_ChLeg_{c}_{side}", propsParent, new Vector3(cx, 0.22f, cz), new Vector3(0.42f, 0.44f, 0.42f), palette.DarkTrim);
                CreateVisualBox($"{name}_ChSeat_{c}_{side}", propsParent, new Vector3(cx, 0.46f, cz), new Vector3(0.50f, 0.08f, 0.50f), chairMat);
                CreateVisualBox($"{name}_ChBack_{c}_{side}", propsParent, new Vector3(cx, 0.72f, cz + side * 0.22f), new Vector3(0.48f, 0.44f, 0.08f), chairMat);
                // Meal tray & cup on tabletop
                CreateVisualBox($"{name}_Tray_{c}_{side}", propsParent, new Vector3(cx, 0.82f, r.CenterZ + side * 0.34f), new Vector3(0.42f, 0.03f, 0.30f), palette.VendorRedTrim);
                CreateVisualCylinder($"{name}_Cup_{c}_{side}", propsParent, new Vector3(cx + 0.14f, 0.89f, r.CenterZ + side * 0.34f), new Vector3(0.09f, 0.07f, 0.09f), palette.WallPlaster);
            }
        }
    }

    private static void BuildCompactDiningSet(Transform geomParent, Transform propsParent, string name, Vector3 pos, Material woodMat, Material chairMat, MallPalette palette)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.90f, 2.2f));
        CreateVisualCylinder(name + "_Ped", propsParent, pos + new Vector3(0f, 0.37f, 0f), new Vector3(0.16f, 0.37f, 0.16f), palette.BrushedSteel);
        CreateVisualBox(name + "_Top", propsParent, pos + new Vector3(0f, 0.76f, 0f), new Vector3(1.25f, 0.07f, 1.25f), woodMat);
        CreateVisualBox(name + "_Tray", propsParent, pos + new Vector3(0.16f, 0.81f, -0.14f), new Vector3(0.40f, 0.03f, 0.28f), palette.VendorRedTrim);

        Vector3[] offs = { new Vector3(0f, 0f, 0.86f), new Vector3(0f, 0f, -0.86f), new Vector3(0.86f, 0f, 0f), new Vector3(-0.86f, 0f, 0f) };
        float[] yaws = { 180f, 0f, -90f, 90f };
        for (int c = 0; c < 4; c++)
        {
            Quaternion rot = Quaternion.Euler(0f, yaws[c], 0f);
            Vector3 cp = pos + offs[c];
            CreateVisualRotatedBox($"{name}_Leg_{c}", propsParent, cp + new Vector3(0f, 0.22f, 0f), new Vector3(0.40f, 0.44f, 0.40f), rot, palette.DarkTrim);
            CreateVisualRotatedBox($"{name}_Seat_{c}", propsParent, cp + new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.08f, 0.46f), rot, chairMat);
            CreateVisualRotatedBox($"{name}_Back_{c}", propsParent, cp + rot * new Vector3(0f, 0.70f, -0.20f), new Vector3(0.44f, 0.42f, 0.08f), rot, chairMat);
        }
    }

    private static void BuildOpenApparelGondolaVisuals(Transform propsParent, string name, EvadeMallRect r, float fy, bool isHomeFloor, Pass4Materials m, MallPalette palette)
    {
        // Open brushed-steel double-sided gondola (NO solid maroon monolith — 100% open & stocked!)
        CreateVisualBox(name + "_Base", propsParent, new Vector3(r.CenterX, fy + 0.14f, r.CenterZ), new Vector3(r.SizeX, 0.28f, r.SizeZ), m.TableWalnut);
        CreateVisualBox(name + "_Spine", propsParent, new Vector3(r.CenterX, fy + 1.05f, r.CenterZ), new Vector3(r.SizeX - 0.30f, 1.70f, 0.16f), m.BirchLight);
        CreateVisualBox(name + "_TopShelf", propsParent, new Vector3(r.CenterX, fy + 1.92f, r.CenterZ), new Vector3(r.SizeX, 0.08f, r.SizeZ * 0.76f), m.TableWalnut);

        // Twin end frames + horizontal hang bars on both long faces
        CreateVisualBox(name + "_EndW", propsParent, new Vector3(r.MinX + 0.10f, fy + 1.00f, r.CenterZ), new Vector3(0.12f, 1.88f, r.SizeZ * 0.88f), palette.BrushedSteel);
        CreateVisualBox(name + "_EndE", propsParent, new Vector3(r.MaxX - 0.10f, fy + 1.00f, r.CenterZ), new Vector3(0.12f, 1.88f, r.SizeZ * 0.88f), palette.BrushedSteel);

        int slots = Mathf.Max(6, Mathf.FloorToInt((r.SizeX - 0.6f) / 0.72f));
        for (int side = -1; side <= 1; side += 2)
        {
            float barZ = r.CenterZ + side * (r.SizeZ * 0.32f);
            CreateVisualBox($"{name}_Bar_{side}", propsParent, new Vector3(r.CenterX, fy + 1.56f, barZ), new Vector3(r.SizeX - 0.30f, 0.06f, 0.06f), palette.BrushedSteel);
            if (isHomeFloor)
            {
                CreateVisualBox($"{name}_MidShelf_{side}", propsParent, new Vector3(r.CenterX, fy + 0.96f, barZ), new Vector3(r.SizeX - 0.32f, 0.06f, 0.62f), m.BirchLight);
            }

            for (int k = 0; k < slots; k++)
            {
                float gx = r.MinX + 0.45f + k * ((r.SizeX - 0.90f) / Mathf.Max(1, slots - 1));
                Material gm = m.GarmentColors[(k + (side > 0 ? 2 : 0)) % m.GarmentColors.Length];
                if (isHomeFloor)
                {
                    CreateVisualBox($"{name}_HomeA_{side}_{k}", propsParent, new Vector3(gx, fy + 0.56f, barZ), new Vector3(0.52f, 0.48f, 0.52f), gm);
                    CreateVisualBox($"{name}_HomeB_{side}_{k}", propsParent, new Vector3(gx, fy + 1.24f, barZ), new Vector3(0.46f, 0.44f, 0.46f), m.GarmentColors[(k + 3) % m.GarmentColors.Length]);
                }
                else
                {
                    // Hanging shirts/jackets clearly visible outside the open spine
                    CreateVisualBox($"{name}_Hang_{side}_{k}", propsParent, new Vector3(gx, fy + 1.12f, barZ), new Vector3(0.48f, 0.82f, 0.36f), gm);
                }
            }
        }

        // Folded sweater stacks sitting prominently on TOP of the open gondola shelf (above y = 1.96m!)
        int topStacks = Mathf.Max(4, Mathf.FloorToInt(r.SizeX / 1.4f));
        for (int t = 0; t < topStacks; t++)
        {
            float tx = r.MinX + 0.85f + t * ((r.SizeX - 1.70f) / Mathf.Max(1, topStacks - 1));
            CreateVisualBox($"{name}_TopStack_{t}", propsParent, new Vector3(tx, fy + 2.12f, r.CenterZ), new Vector3(0.68f, 0.32f, 0.58f), m.GarmentColors[(t + 1) % m.GarmentColors.Length]);
        }
    }

    private static void BuildOpenClothingRackProp(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, MallPalette palette, int seed)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.82f, 0f), new Vector3(2.4f, 1.64f, 0.90f));
        CreateVisualBox(name + "_FootL", propsParent, pos + new Vector3(-1.12f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 0.80f), palette.BrushedSteel);
        CreateVisualBox(name + "_FootR", propsParent, pos + new Vector3(1.12f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 0.80f), palette.BrushedSteel);
        CreateVisualBox(name + "_PostL", propsParent, pos + new Vector3(-1.12f, 0.82f, 0f), new Vector3(0.08f, 1.56f, 0.08f), palette.BrushedSteel);
        CreateVisualBox(name + "_PostR", propsParent, pos + new Vector3(1.12f, 0.82f, 0f), new Vector3(0.08f, 1.56f, 0.08f), palette.BrushedSteel);
        CreateVisualBox(name + "_Bar", propsParent, pos + new Vector3(0f, 1.58f, 0f), new Vector3(2.32f, 0.07f, 0.07f), palette.BrushedSteel);
        for (int i = 0; i < 6; i++)
        {
            float gx = pos.x - 0.88f + i * 0.35f;
            CreateVisualBox($"{name}_Shirt_{i}", propsParent, new Vector3(gx, pos.y + 1.10f, pos.z), new Vector3(0.26f, 0.88f, 0.56f), m.GarmentColors[(seed + i) % m.GarmentColors.Length]);
        }
    }

    private static void BuildFoldedDisplayTableProp(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, int seed)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.56f, 0f), new Vector3(2.4f, 1.12f, 1.4f));
        CreateVisualBox(name + "_Base", propsParent, pos + new Vector3(0f, 0.40f, 0f), new Vector3(2.15f, 0.80f, 1.15f), m.TableWalnut);
        CreateVisualBox(name + "_Top", propsParent, pos + new Vector3(0f, 0.84f, 0f), new Vector3(2.35f, 0.08f, 1.35f), m.BirchLight);
        for (int i = 0; i < 3; i++)
        {
            float sx = pos.x - 0.72f + i * 0.72f;
            CreateVisualBox($"{name}_StackA_{i}", propsParent, new Vector3(sx, pos.y + 1.04f, pos.z - 0.28f), new Vector3(0.54f, 0.32f, 0.48f), m.GarmentColors[(seed + i) % m.GarmentColors.Length]);
            CreateVisualBox($"{name}_StackB_{i}", propsParent, new Vector3(sx, pos.y + 1.00f, pos.z + 0.28f), new Vector3(0.54f, 0.24f, 0.48f), m.GarmentColors[(seed + i + 2) % m.GarmentColors.Length]);
        }
    }

    private static void BuildSculptedMannequinProp(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, int seed)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 1.05f, 0f), new Vector3(1.25f, 2.10f, 1.25f));
        CreateVisualBox(name + "_Plinth", propsParent, pos + new Vector3(0f, 0.24f, 0f), new Vector3(1.20f, 0.48f, 1.20f), m.BirchLight);
        // Sculpted multi-part mannequin (legs, hips, dressed torso, shoulders, neck, low-poly head)
        CreateVisualCylinder(name + "_LegL", propsParent, pos + new Vector3(-0.14f, 0.88f, 0f), new Vector3(0.14f, 0.40f, 0.14f), m.MannequinIvory);
        CreateVisualCylinder(name + "_LegR", propsParent, pos + new Vector3(0.14f, 0.88f, 0f), new Vector3(0.14f, 0.40f, 0.14f), m.MannequinIvory);
        CreateVisualBox(name + "_Torso", propsParent, pos + new Vector3(0f, 1.54f, 0f), new Vector3(0.46f, 0.62f, 0.28f), m.GarmentColors[seed % m.GarmentColors.Length]);
        CreateVisualCylinder(name + "_ArmL", propsParent, pos + new Vector3(-0.29f, 1.52f, 0f), new Vector3(0.11f, 0.28f, 0.11f), m.GarmentColors[seed % m.GarmentColors.Length]);
        CreateVisualCylinder(name + "_ArmR", propsParent, pos + new Vector3(0.29f, 1.52f, 0f), new Vector3(0.11f, 0.28f, 0.11f), m.GarmentColors[seed % m.GarmentColors.Length]);
        CreateVisualFoliagePuff(name + "_Head", propsParent, pos + new Vector3(0f, 2.02f, 0f), new Vector3(0.26f, 0.30f, 0.26f), m.MannequinIvory);
    }

    private static void BuildProduceDisplayBin(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, int seed)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.56f, 0f), new Vector3(2.8f, 1.12f, 1.8f));
        CreateVisualBox(name + "_Base", propsParent, pos + new Vector3(0f, 0.42f, 0f), new Vector3(2.65f, 0.84f, 1.65f), m.TableWalnut);
        CreateVisualBox(name + "_Rim", propsParent, pos + new Vector3(0f, 0.88f, 0f), new Vector3(2.76f, 0.12f, 1.76f), m.BirchLight);
        for (int ix = 0; ix < 4; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                float fx = pos.x - 0.96f + ix * 0.64f;
                float fz = pos.z + (iz == 0 ? -0.36f : 0.36f);
                CreateVisualFoliagePuff($"{name}_Fruit_{ix}_{iz}", propsParent, new Vector3(fx, pos.y + 1.04f, fz), new Vector3(0.54f, 0.34f, 0.54f), m.ProduceColors[(seed + ix + iz) % m.ProduceColors.Length]);
            }
        }
    }

    private static void Build3DStockedMiniGondola(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, MallPalette palette, int seed)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.92f, 0f), new Vector3(3.2f, 1.84f, 1.35f));
        CreateVisualBox(name + "_Spine", propsParent, pos + new Vector3(0f, 0.92f, 0f), new Vector3(3.1f, 1.82f, 0.18f), m.FreezerCaseWhite);
        float[] sy = { 0.20f, 0.82f, 1.44f };
        for (int t = 0; t < sy.Length; t++)
        {
            CreateVisualBox($"{name}_Shelf_{t}", propsParent, pos + new Vector3(0f, sy[t], 0f), new Vector3(3.15f, 0.06f, 1.28f), palette.BrushedSteel);
            for (int k = 0; k < 5; k++)
            {
                float bx = pos.x - 1.20f + k * 0.60f;
                Material cm = m.GarmentColors[(seed + t * 2 + k) % m.GarmentColors.Length];
                CreateVisualBox($"{name}_ItemN_{t}_{k}", propsParent, new Vector3(bx, pos.y + sy[t] + 0.26f, pos.z + 0.36f), new Vector3(0.46f, 0.44f, 0.40f), cm);
                CreateVisualBox($"{name}_ItemS_{t}_{k}", propsParent, new Vector3(bx, pos.y + sy[t] + 0.26f, pos.z - 0.36f), new Vector3(0.46f, 0.44f, 0.40f), m.ProduceColors[(seed + k) % m.ProduceColors.Length]);
            }
        }
    }

    private static void BuildShoppingCartCluster(Transform geomParent, Transform propsParent, string name, Vector3 pos, MallPalette palette, Pass4Materials m)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.52f, 0f), new Vector3(2.4f, 1.04f, 1.1f));
        for (int c = 0; c < 3; c++)
        {
            float cx = pos.x - 0.65f + c * 0.65f;
            CreateVisualBox($"{name}_Basket_{c}", propsParent, new Vector3(cx, pos.y + 0.68f, pos.z), new Vector3(0.62f, 0.46f, 0.86f), palette.BrushedSteel);
            CreateVisualBox($"{name}_Handle_{c}", propsParent, new Vector3(cx, pos.y + 0.96f, pos.z - 0.42f), new Vector3(0.66f, 0.08f, 0.08f), m.ChairColors[0]);
            CreateVisualBox($"{name}_Frame_{c}", propsParent, new Vector3(cx, pos.y + 0.24f, pos.z), new Vector3(0.54f, 0.40f, 0.78f), palette.DarkTrim);
        }
    }

    private static void BuildNordicShowroomVignette(Transform geomParent, Transform propsParent, string name, Vector3 pos, int seed, Pass4Materials m, MallPalette palette)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.55f, 0f), new Vector3(3.4f, 1.10f, 2.8f));
        // Patterned rug + L-shaped Nordic sofa + birch coffee table + arched floor lamp + birch bookcase
        CreateVisualBox(name + "_Rug", propsParent, pos + new Vector3(0f, 0.03f, 0f), new Vector3(3.35f, 0.04f, 2.75f), (seed % 2 == 0) ? m.RugSlate : m.RugCream);
        Material sofaMat = (seed % 3 == 0) ? m.SofaNavy : ((seed % 3 == 1) ? m.SofaOchre : m.SofaTerracotta);
        CreateVisualBox(name + "_SofaSeat", propsParent, pos + new Vector3(0f, 0.34f, -0.78f), new Vector3(2.55f, 0.44f, 0.92f), sofaMat);
        CreateVisualBox(name + "_SofaBack", propsParent, pos + new Vector3(0f, 0.74f, -1.16f), new Vector3(2.55f, 0.58f, 0.22f), sofaMat);
        CreateVisualBox(name + "_SofaArmL", propsParent, pos + new Vector3(-1.20f, 0.52f, -0.78f), new Vector3(0.22f, 0.50f, 0.92f), sofaMat);
        CreateVisualBox(name + "_SofaArmR", propsParent, pos + new Vector3(1.20f, 0.52f, -0.78f), new Vector3(0.22f, 0.50f, 0.92f), sofaMat);
        // Chaise wing
        CreateVisualBox(name + "_Chaise", propsParent, pos + new Vector3(0.84f, 0.34f, -0.05f), new Vector3(0.88f, 0.42f, 0.90f), sofaMat);
        // Birch coffee table + floor lamp
        CreateVisualBox(name + "_CoffeeTbl", propsParent, pos + new Vector3(-0.35f, 0.36f, 0.46f), new Vector3(1.25f, 0.10f, 0.72f), m.BirchLight);
        CreateVisualBox(name + "_CoffeeLeg", propsParent, pos + new Vector3(-0.35f, 0.18f, 0.46f), new Vector3(1.05f, 0.32f, 0.52f), palette.DarkTrim);
        CreateVisualCylinder(name + "_LampPole", propsParent, pos + new Vector3(-1.32f, 0.96f, 0.85f), new Vector3(0.06f, 0.96f, 0.06f), palette.BrushedSteel);
        CreateVisualCylinder(name + "_LampShade", propsParent, pos + new Vector3(-1.32f, 1.88f, 0.85f), new Vector3(0.46f, 0.22f, 0.46f), m.EastWarmGold);
    }

    private static void BuildNordicFlatbedCart(Transform geomParent, Transform propsParent, string name, Vector3 pos, Pass4Materials m, MallPalette palette)
    {
        CreateInvisibleNavBlocker(name + "_Col", geomParent, pos + new Vector3(0f, 0.65f, 0f), new Vector3(2.1f, 1.30f, 1.1f));
        CreateVisualBox(name + "_Deck", propsParent, pos + new Vector3(0f, 0.24f, 0f), new Vector3(1.95f, 0.12f, 0.96f), m.RackBlue);
        CreateVisualBox(name + "_Handle", propsParent, pos + new Vector3(-0.92f, 0.68f, 0f), new Vector3(0.08f, 0.88f, 0.92f), m.ForkliftYellow);
        CreateVisualBox(name + "_FlatPackA", propsParent, pos + new Vector3(0.06f, 0.48f, 0f), new Vector3(1.70f, 0.32f, 0.86f), m.CardboardTan);
        CreateVisualBox(name + "_FlatPackB", propsParent, pos + new Vector3(0.08f, 0.80f, 0f), new Vector3(1.52f, 0.28f, 0.78f), m.BirchLight);
    }

    // =========================================================================
    // Tight Spatial Exclusion Guard (Spawns, Ramps, Cameras)
    // =========================================================================
    private static readonly Vector3[] Pass4CameraKeepouts =
    {
        new Vector3(0f, 0f, -34f),         // 02 FoodCourt
        new Vector3(-65f, 0f, 27.5f),      // 06 CoreDept
        new Vector3(-102f, 0f, -18f),      // 10 BOH
        new Vector3(162f, 0f, 42f),        // 15 EastAnchor
        new Vector3(-164f, 0f, 15f),       // 16 WestCourt
        new Vector3(140f, 0f, 84f),        // 17 EastCourt
        new Vector3(-103f, 0f, 110f),      // 19 Supermarket
        new Vector3(-164f, 0f, 84f),       // 20 NordicWarehouse
        new Vector3(36f, 0f, 112f),        // 21 BotanicalPlaza
        new Vector3(64f, 0f, -114f),       // 23 SouthLoadingHub
    };

    private static bool IsPass4SpotClear(float x, float z, int floorIndex, float spawnMargin, float camMargin)
    {
        float floorY = floorIndex == 0 ? EvadeMallLayout.GroundFloorY : (floorIndex == 1 ? EvadeMallLayout.UpperFloorY : EvadeMallLayout.ThirdFloorY);
        float spawnSq = spawnMargin * spawnMargin;
        float camSq = camMargin * camMargin;

        if (!IsClearOfSpawnArray(EvadeMallLayout.PlayerSpawns, x, z, floorIndex, spawnSq)
            || !IsClearOfSpawnArray(EvadeMallLayout.ChaserSpawns, x, z, floorIndex, spawnSq)
            || !IsClearOfSpawnArray(EvadeMallLayout.ExpansionPlayerSpawns, x, z, floorIndex, spawnSq)
            || !IsClearOfSpawnArray(EvadeMallLayout.ExpansionChaserSpawns, x, z, floorIndex, spawnSq))
        {
            return false;
        }

        for (int i = 0; i < Pass4CameraKeepouts.Length; i++)
        {
            Vector3 c = Pass4CameraKeepouts[i];
            if (Mathf.Abs(c.y - floorY) > 2.5f)
            {
                continue;
            }

            float dx = x - c.x;
            float dz = z - c.z;
            if (dx * dx + dz * dz < camSq)
            {
                return false;
            }
        }

        // Keep all ExpansionRamps & landings clear on connected floors
        for (int i = 0; i < EvadeMallLayout.ExpansionRamps.Length; i++)
        {
            EvadeMallRampDef r = EvadeMallLayout.ExpansionRamps[i];
            if (floorY < r.BottomY - 1.5f || floorY > r.TopY + 1.5f)
            {
                continue;
            }

            float minX = Mathf.Min(r.StartX, r.EndX) - (r.Width * 0.5f + 2.2f);
            float maxX = Mathf.Max(r.StartX, r.EndX) + (r.Width * 0.5f + 2.2f);
            float minZ = Mathf.Min(r.StartZ, r.EndZ) - (r.Width * 0.5f + 2.2f);
            float maxZ = Mathf.Max(r.StartZ, r.EndZ) + (r.Width * 0.5f + 2.2f);
            if (x >= minX && x <= maxX && z >= minZ && z <= maxZ)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsInsideExpandedRectArray(EvadeMallRect[] rects, float x, float z, float margin)
    {
        for (int i = 0; i < rects.Length; i++)
        {
            EvadeMallRect r = rects[i];
            if (x >= r.MinX - margin && x <= r.MaxX + margin && z >= r.MinZ - margin && z <= r.MaxZ + margin)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNearPass2FoodCourtTable(float x, float z)
    {
        float[] p2Xs = { -19f, -10.5f, 0f, 10.5f, 19f };
        float[] p2Zs = { -35f, -43.5f, -52.5f, -61.5f, -70f };
        for (int ix = 0; ix < p2Xs.Length; ix++)
        {
            for (int iz = 0; iz < p2Zs.Length; iz++)
            {
                if (Mathf.Abs(x - p2Xs[ix]) < 2.8f && Mathf.Abs(z - p2Zs[iz]) < 2.8f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsNearCoreDeptColumn(float x, float z)
    {
        float[] cx = { -84f, -74.8f, -55.2f, -46f };
        float[] cz = { 28f, 56f, 70f };
        for (int ix = 0; ix < cx.Length; ix++)
        {
            for (int iz = 0; iz < cz.Length; iz++)
            {
                if (Mathf.Abs(x - cx[ix]) < 2.1f && Mathf.Abs(z - cz[iz]) < 2.1f)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
#endif
