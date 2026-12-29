#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Evade;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private const string TexGroceryStockPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_GroceryStock.png";
    private const string TexFoodMenuPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_FoodMenu.png";

    private static readonly string[] FoodCourtStallNames =
    {
        "BURGER PALACE",
        "TOKYO RAMEN",
        "SOLAR PIZZA",
        "TACO EXPRESS",
        "WOK & ROLL",
        "SWEET CREPES",
    };

    private static readonly string[] DeptSignLabels =
    {
        "MENSWEAR",
        "WOMENSWEAR",
        "FOOTWEAR",
        "HOME & LINENS",
        "COSMETICS",
        "ELECTRONICS",
    };

    /// <summary>
    /// Content Pass 2: densely furnishes Food Court, Core Department Store, East Anchor Store,
    /// Supermarket, and NordicWarehouse with unmistakable composite props, stocked shelving textures,
    /// open steel pallet racks, showroom furniture, and partial sub-area dividing walls.
    /// Does NOT touch lighting or NavMesh connectivity code.
    /// </summary>
    private static void BuildRetailZonesContentPass(
        Transform geometryParent,
        Transform propsParent,
        Transform signageParent,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        GameObject geomRoot = new GameObject("RetailContentPass_Colliders");
        geomRoot.transform.SetParent(geometryParent, false);
        GameObject propsRoot = new GameObject("RetailContentPass_Props");
        propsRoot.transform.SetParent(propsParent, false);
        GameObject signRoot = new GameObject("RetailContentPass_Signage");
        signRoot.transform.SetParent(signageParent, false);

        // Procedural colorful product & menu-board textures (generated at build time, no committed binaries)
        Texture2D groceryStockTex = GenerateOrLoadProceduralTexture(TexGroceryStockPath, 256, BuildGroceryStockPixels);
        Texture2D foodMenuTex = GenerateOrLoadProceduralTexture(TexFoodMenuPath, 256, BuildFoodMenuPixels);

        Material groceryStockMat = CreateOrLoadMaterial("Retail_GroceryStock", Color.white, 0.25f, 0.02f);
        AssignTextureToMaterial(groceryStockMat, groceryStockTex);

        Material foodMenuMat = CreateOrLoadMaterial("Retail_FoodMenuBoard", Color.white, 0.30f, 0f, new Color(0.75f, 0.72f, 0.65f));
        AssignTextureToMaterial(foodMenuMat, foodMenuTex);

        Material chairRed = CreateOrLoadMaterial("Retail_ChairRed", new Color(0.78f, 0.22f, 0.20f), 0.35f, 0.05f);
        Material chairTeal = CreateOrLoadMaterial("Retail_ChairTeal", new Color(0.18f, 0.56f, 0.60f), 0.35f, 0.05f);
        Material chairMustard = CreateOrLoadMaterial("Retail_ChairMustard", new Color(0.84f, 0.64f, 0.18f), 0.35f, 0.05f);
        Material tableWood = CreateOrLoadMaterial("Retail_TableWood", new Color(0.74f, 0.58f, 0.40f), 0.30f, 0.02f);

        Material[] garmentMats =
        {
            CreateOrLoadMaterial("Retail_GarmentNavy", new Color(0.18f, 0.26f, 0.48f), 0.15f, 0f),
            CreateOrLoadMaterial("Retail_GarmentBurgundy", new Color(0.62f, 0.18f, 0.24f), 0.15f, 0f),
            CreateOrLoadMaterial("Retail_GarmentCream", new Color(0.86f, 0.82f, 0.74f), 0.15f, 0f),
            CreateOrLoadMaterial("Retail_GarmentOlive", new Color(0.30f, 0.44f, 0.28f), 0.15f, 0f),
            CreateOrLoadMaterial("Retail_GarmentCoral", new Color(0.82f, 0.38f, 0.32f), 0.15f, 0f),
            CreateOrLoadMaterial("Retail_GarmentMustard", new Color(0.80f, 0.62f, 0.20f), 0.15f, 0f),
        };

        Material mannequinMat = CreateOrLoadMaterial("Retail_MannequinWhite", new Color(0.90f, 0.88f, 0.85f), 0.40f, 0.05f);
        Material freezerGlowMat = CreateOrLoadMaterial("Retail_FreezerCase", new Color(0.68f, 0.86f, 0.96f), 0.75f, 0.15f, new Color(0.18f, 0.30f, 0.42f));
        Material cardboardLight = CreateOrLoadMaterial("Retail_CardboardLight", new Color(0.72f, 0.58f, 0.40f), 0.10f, 0f);
        Material cardboardDark = CreateOrLoadMaterial("Retail_CardboardDark", new Color(0.56f, 0.42f, 0.28f), 0.10f, 0f);
        Material wrapWhite = CreateOrLoadMaterial("Retail_ShrinkWrapWhite", new Color(0.86f, 0.86f, 0.88f), 0.45f, 0.05f);
        Material sofaBlue = CreateOrLoadMaterial("Retail_SofaBlue", new Color(0.24f, 0.38f, 0.56f), 0.18f, 0f);
        Material sofaOchre = CreateOrLoadMaterial("Retail_SofaOchre", new Color(0.76f, 0.54f, 0.22f), 0.18f, 0f);
        Material rugSlate = CreateOrLoadMaterial("Retail_RugSlate", new Color(0.36f, 0.40f, 0.46f), 0.10f, 0f);
        Material produceGreen = CreateOrLoadMaterial("Retail_ProduceGreen", new Color(0.28f, 0.62f, 0.24f), 0.25f, 0f);
        Material produceOrange = CreateOrLoadMaterial("Retail_ProduceOrange", new Color(0.90f, 0.46f, 0.14f), 0.25f, 0f);
        Material birchMat = CreateOrLoadMaterial("Retail_BirchWood", new Color(0.84f, 0.75f, 0.58f), 0.28f, 0f);
        Material nordicBlue = CreateOrLoadMaterial("B1_NordicBlue", new Color(0.16f, 0.36f, 0.72f), 0.30f, 0.15f);
        Material screenDark = CreateOrLoadMaterial("Retail_ScreenDark", new Color(0.10f, 0.12f, 0.16f), 0.80f, 0.20f);

        System.Random rng = new System.Random(20260402);

        // Escalator visual overlays on all 4 department store escalators (Core Dept + East Anchor)
        if (EvadeMallLayout.AllRamps.Length >= 6)
        {
            AddEscalatorOverlay(propsRoot.transform, EvadeMallLayout.AllRamps[4], palette);
            AddEscalatorOverlay(propsRoot.transform, EvadeMallLayout.AllRamps[5], palette);
        }

        if (EvadeMallLayout.ExpansionRamps.Length >= 10)
        {
            AddEscalatorOverlay(propsRoot.transform, EvadeMallLayout.ExpansionRamps[8], palette);
            AddEscalatorOverlay(propsRoot.transform, EvadeMallLayout.ExpansionRamps[9], palette);
        }

        // 1. Food Court (L1 + L2)
        FurnishFoodCourt(
            geomRoot.transform,
            propsRoot.transform,
            signRoot.transform,
            rng,
            palette,
            signFont,
            foodMenuMat,
            tableWood,
            new[] { chairRed, chairTeal, chairMustard });

        // 2. Core Department Store (L1 + L2)
        FurnishCoreDepartmentStore(
            geomRoot.transform,
            propsRoot.transform,
            signRoot.transform,
            rng,
            palette,
            signFont,
            garmentMats,
            mannequinMat,
            tableWood,
            birchMat);

        // 3. East Anchor Department Store (L1 + L2 + L3)
        FurnishEastAnchorStore(
            geomRoot.transform,
            propsRoot.transform,
            signRoot.transform,
            rng,
            palette,
            signFont,
            garmentMats,
            mannequinMat,
            tableWood,
            birchMat,
            sofaBlue,
            sofaOchre,
            rugSlate,
            screenDark);

        // 4. Supermarket (L1 + L2 + L3)
        FurnishSupermarket(
            geomRoot.transform,
            propsRoot.transform,
            signRoot.transform,
            rng,
            palette,
            signFont,
            groceryStockMat,
            foodMenuMat,
            freezerGlowMat,
            produceGreen,
            produceOrange,
            tableWood,
            new[] { chairRed, chairTeal, chairMustard });

        // 5. NordicWarehouse (L1 + L2 + L3)
        FurnishNordicWarehouse(
            geomRoot.transform,
            propsRoot.transform,
            signRoot.transform,
            rng,
            palette,
            signFont,
            nordicBlue,
            birchMat,
            cardboardLight,
            cardboardDark,
            wrapWhite,
            sofaBlue,
            sofaOchre,
            rugSlate,
            garmentMats,
            screenDark);
    }

    // =========================================================================
    // Procedural Retail Textures (Grocery Stock & Food Menu Board)
    // =========================================================================
    private static Color32[] BuildGroceryStockPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        Color[] prodPalette =
        {
            new Color(0.84f, 0.22f, 0.20f),
            new Color(0.20f, 0.48f, 0.80f),
            new Color(0.90f, 0.72f, 0.16f),
            new Color(0.24f, 0.64f, 0.30f),
            new Color(0.88f, 0.46f, 0.16f),
            new Color(0.90f, 0.88f, 0.82f),
            new Color(0.60f, 0.28f, 0.68f),
            new Color(0.18f, 0.66f, 0.68f),
        };

        const int shelfRows = 5;
        int rowH = size / shelfRows;
        const int itemW = 16;

        for (int y = 0; y < size; y++)
        {
            int row = y / rowH;
            int ly = y % rowH;
            bool isPriceRail = ly < 5;
            bool isShelfLip = ly >= 5 && ly < 8;
            bool isTopGap = ly >= rowH - 7;

            for (int x = 0; x < size; x++)
            {
                if (isPriceRail)
                {
                    pixels[y * size + x] = new Color(0.93f, 0.93f, 0.91f, 1f);
                    continue;
                }

                if (isShelfLip)
                {
                    pixels[y * size + x] = new Color(0.26f, 0.28f, 0.31f, 1f);
                    continue;
                }

                if (isTopGap)
                {
                    pixels[y * size + x] = new Color(0.18f, 0.19f, 0.22f, 1f);
                    continue;
                }

                int col = x / itemW;
                int lx = x % itemW;
                if (lx == 0 || lx == itemW - 1)
                {
                    pixels[y * size + x] = new Color(0.20f, 0.21f, 0.24f, 1f);
                    continue;
                }

                int pIdx = ((row * 7 + col * 3 + (int)(Hash2D(col, row, 811) * 8f)) & 0x7FFFFFFF) % prodPalette.Length;
                Color baseCol = prodPalette[pIdx];
                // White brand label band across mid-package
                bool isLabel = ly >= rowH * 4 / 10 && ly <= rowH * 6 / 10 && lx >= 3 && lx <= itemW - 4;
                if (isLabel)
                {
                    baseCol = Color.Lerp(baseCol, Color.white, 0.65f);
                }

                float shade = 0.92f + (Hash2D(x, y, 919) - 0.5f) * 0.06f;
                pixels[y * size + x] = new Color(
                    Mathf.Clamp01(baseCol.r * shade),
                    Mathf.Clamp01(baseCol.g * shade),
                    Mathf.Clamp01(baseCol.b * shade),
                    1f);
            }
        }

        return pixels;
    }

    private static Color32[] BuildFoodMenuPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        Color[] tileCols =
        {
            new Color(0.86f, 0.32f, 0.18f),
            new Color(0.92f, 0.68f, 0.18f),
            new Color(0.26f, 0.62f, 0.32f),
            new Color(0.76f, 0.24f, 0.28f),
        };

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                bool border = x < 6 || x >= size - 6 || y < 6 || y >= size - 6;
                if (border)
                {
                    pixels[y * size + x] = new Color(0.14f, 0.15f, 0.18f, 1f);
                    continue;
                }

                // Top header band
                if (v > 0.78f)
                {
                    pixels[y * size + x] = new Color(0.84f, 0.22f, 0.16f, 1f);
                    continue;
                }

                // 4 vertical menu columns with food photo square + text lines below
                int col = Mathf.Min(3, (x - 6) * 4 / (size - 12));
                int colStart = 6 + col * (size - 12) / 4;
                int lx = x - colStart;
                int colW = (size - 12) / 4;
                if (lx < 3 || lx > colW - 3)
                {
                    pixels[y * size + x] = new Color(0.18f, 0.18f, 0.20f, 1f);
                    continue;
                }

                if (v > 0.44f && v < 0.72f)
                {
                    Color tc = tileCols[col];
                    float grad = 0.85f + 0.15f * Mathf.Sin(lx * 0.25f);
                    pixels[y * size + x] = new Color(tc.r * grad, tc.g * grad, tc.b * grad, 1f);
                }
                else
                {
                    // Menu price lines on warm dark chalkboard
                    bool isLine = (y % 14 >= 4 && y % 14 <= 7) && lx > 6 && lx < colW - 6;
                    pixels[y * size + x] = isLine ? new Color(0.95f, 0.92f, 0.82f, 1f) : new Color(0.16f, 0.16f, 0.18f, 1f);
                }
            }
        }

        return pixels;
    }

    // =========================================================================
    // 1. FOOD COURT (X: -34..34, Z: -78..-28)
    // =========================================================================
    private static void FurnishFoodCourt(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        System.Random rng,
        MallPalette palette,
        TMP_FontAsset signFont,
        Material foodMenuMat,
        Material tableWood,
        Material[] chairMats)
    {
        // A) FoodCourtIslands are replaced cleanly with proper long wooden tables & 6-seat chairs in Content Pass 4.

        // B) Dense grid of Food Court table+4-chair sets across the open dining floor (keeping >= 4.5m chase lanes!)
        float[] tableXs = { -19f, -10.5f, 0f, 10.5f, 19f };
        float[] tableZs = { -35f, -43.5f, -52.5f, -61.5f, -70f };
        int tIdx = 0;
        for (int ix = 0; ix < tableXs.Length; ix++)
        {
            for (int iz = 0; iz < tableZs.Length; iz++)
            {
                float x = tableXs[ix];
                float z = tableZs[iz];
                // Keep camera 02 (0, 1.7, -34) and main N-S sightline lane clear right near north entry
                if (Mathf.Abs(x) < 4.0f && z > -40f)
                {
                    continue;
                }

                if (!IsRetailPropSpotClear(x, z, EvadeMallLayout.GroundFloorY, 1.6f, 1.6f, checkFoodCourtIslands: true))
                {
                    continue;
                }

                AddDiningTableSet(
                    geomParent,
                    propsParent,
                    $"FC_TableSet_{tIdx:00}",
                    new Vector3(x, 0f, z),
                    EvadeMallLayout.GroundFloorY,
                    tableWood,
                    chairMats[tIdx % chairMats.Length],
                    palette,
                    rng);
                tIdx++;
            }
        }

        // C) Glowing Menu Boards + Bold Stall Name Signs on West, East, and South food stalls
        float[] sideStallZs = { -35f, -68f };
        for (int i = 0; i < sideStallZs.Length; i++)
        {
            float vz = sideStallZs[i];
            // West stall facing +X
            CreateVisualBox($"FC_MenuGlowW_{i}", propsParent, new Vector3(-33.15f, 4.15f, vz), new Vector3(0.16f, 1.35f, 7.6f), foodMenuMat);
            AddWallSignboard(propsParent, signParent, $"FC_StallSignW_{i}", new Vector3(-32.85f, 5.45f, vz), 90f, 8.2f, 0.85f, FoodCourtStallNames[i * 2], palette, signFont);

            // East stall facing -X
            CreateVisualBox($"FC_MenuGlowE_{i}", propsParent, new Vector3(33.15f, 4.15f, vz), new Vector3(0.16f, 1.35f, 7.6f), foodMenuMat);
            AddWallSignboard(propsParent, signParent, $"FC_StallSignE_{i}", new Vector3(32.85f, 5.45f, vz), -90f, 8.2f, 0.85f, FoodCourtStallNames[i * 2 + 1], palette, signFont);
        }

        // Two extra South-wall food stalls flanking the 10m South doorway (replacing blank mustard panels!)
        float[] southStallXs = { -17f, 17f };
        for (int i = 0; i < southStallXs.Length; i++)
        {
            float sx = southStallXs[i];
            CreateVisualBox($"FC_MenuGlowS_{i}", propsParent, new Vector3(sx, 3.85f, -77.15f), new Vector3(11.5f, 1.55f, 0.16f), foodMenuMat);
            AddWallSignboard(propsParent, signParent, $"FC_StallSignS_{i}", new Vector3(sx, 5.35f, -76.95f), 180f, 10.5f, 0.88f, FoodCourtStallNames[4 + i], palette, signFont);
            // Condiment & tray-return island beside each south stall
            if (IsRetailPropSpotClear(sx, -74.0f, 0f, 1.4f, 0.7f, checkFoodCourtIslands: true))
            {
                CreateBox($"FC_Condiment_{i}", geomParent, new Vector3(sx, 0.50f, -74.2f), new Vector3(2.4f, 1.0f, 0.9f), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
                CreateVisualBox($"FC_CondimentTop_{i}", propsParent, new Vector3(sx, 1.04f, -74.2f), new Vector3(2.5f, 0.08f, 1.0f), palette.VendorRedTrim);
            }
        }

        // D) Upper Floor (L2) Food Court Mezzanine — varies from L1 with railing high-top bar tables + stools
        float yU = EvadeMallLayout.UpperFloorY;
        float[] balcZs = { -35f, -45f, -60f, -70f };
        for (int i = 0; i < balcZs.Length; i++)
        {
            float z = balcZs[i];
            if (IsRetailPropSpotClear(-28.5f, z, yU, 1.4f, 1.4f, checkFoodCourtIslands: false))
            {
                AddDiningTableSet(geomParent, propsParent, $"FC_L2_TableW_{i}", new Vector3(-28.5f, 0f, z), yU, tableWood, chairMats[i % chairMats.Length], palette, rng);
            }

            if (IsRetailPropSpotClear(28.5f, z, yU, 1.4f, 1.4f, checkFoodCourtIslands: false))
            {
                AddDiningTableSet(geomParent, propsParent, $"FC_L2_TableE_{i}", new Vector3(28.5f, 0f, z), yU, tableWood, chairMats[(i + 1) % chairMats.Length], palette, rng);
            }
        }
    }

    // =========================================================================
    // 2. CORE DEPARTMENT STORE (X: -96..-34, Z: 14..78, L1 & L2)
    // =========================================================================
    private static void FurnishCoreDepartmentStore(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        System.Random rng,
        MallPalette palette,
        TMP_FontAsset signFont,
        Material[] garmentMats,
        Material mannequinMat,
        Material tableWood,
        Material birchMat)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // DeptStoreRackIslands are replaced cleanly with open steel apparel gondolas in Content Pass 4.

            // Mannequin feature plinths flanking the central Sears aisle (clear of camera 06 at (-65, 1.7, 27.5))
            float[] manZ = { 32f, 40f, 58f, 68f };
            for (int i = 0; i < manZ.Length; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float mx = -65f + side * 6.2f;
                    float mz = manZ[i];
                    if (IsRetailPropSpotClear(mx, mz, fy, 1.1f, 1.1f, checkFoodCourtIslands: false))
                    {
                        AddMannequinPlinth(
                            geomParent,
                            propsParent,
                            $"CoreDept_Mannequin_F{f}_{i}_{(side > 0 ? "E" : "W")}",
                            new Vector3(mx, 0f, mz),
                            fy,
                            mannequinMat,
                            garmentMats[(i * 2 + f + (side > 0 ? 1 : 0)) % garmentMats.Length],
                            tableWood,
                            palette);
                    }
                }
            }

            // Additional open clothing racks & folded-apparel tables filling open floor zones (varies L1 vs L2)
            float[] extraXs = { -88f, -79f, -51f, -42f };
            float[] extraZs = { 22f, 34f, 62f, 72f };
            int idx = 0;
            for (int ix = 0; ix < extraXs.Length; ix++)
            {
                for (int iz = 0; iz < extraZs.Length; iz++)
                {
                    float x = extraXs[ix];
                    float z = extraZs[iz];
                    if (!IsRetailPropSpotClear(x, z, fy, 2.0f, 1.2f, checkFoodCourtIslands: false))
                    {
                        continue;
                    }

                    if (f == 0)
                    {
                        // L1: Apparel hanging racks & folded-shirt tables
                        if (idx % 2 == 0)
                        {
                            AddClothingRackUnit(geomParent, propsParent, $"CoreDept_ClothRack_F{f}_{idx:00}", new Vector3(x, 0f, z), alongX: true, fy, garmentMats, palette, rng);
                        }
                        else
                        {
                            AddFoldedApparelTable(geomParent, propsParent, $"CoreDept_ApparelTbl_F{f}_{idx:00}", new Vector3(x, 0f, z), fy, tableWood, garmentMats, rng);
                        }
                    }
                    else
                    {
                        // L2: Home/Footwear open tiered shelving & birch display tables
                        AddOpenDisplayShelf(geomParent, propsParent, $"CoreDept_HomeShelf_F{f}_{idx:00}", new Vector3(x, 0f, z), alongX: true, fy, birchMat, garmentMats, palette, rng);
                    }

                    idx++;
                }
            }

            // Hanging double-sided department header signs over central aisle with twin visible steel ceiling rods
            float deptCeilY = fy + (f == 0 ? 6.5f : 7.0f);
            AddWallSignboard(propsParent, signParent, $"CoreDept_DeptSignN_F{f}", new Vector3(-65f, fy + 5.6f, 62f), 180f, 7.5f, 0.85f, f == 0 ? DeptSignLabels[0] : DeptSignLabels[3], palette, signFont, deptCeilY);
            AddWallSignboard(propsParent, signParent, $"CoreDept_DeptSignS_F{f}", new Vector3(-65f, fy + 5.6f, 34f), 0f, 7.5f, 0.85f, f == 0 ? DeptSignLabels[1] : DeptSignLabels[2], palette, signFont, deptCeilY);
        }
    }

    // =========================================================================
    // 3. EAST ANCHOR DEPARTMENT STORE (X: 128..200, Z: -60..60, L1, L2, L3)
    // =========================================================================
    private static void FurnishEastAnchorStore(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        System.Random rng,
        MallPalette palette,
        TMP_FontAsset signFont,
        Material[] garmentMats,
        Material mannequinMat,
        Material tableWood,
        Material birchMat,
        Material sofaBlue,
        Material sofaOchre,
        Material rugSlate,
        Material screenDark)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // Partial sub-area dividing walls with 2 wide 7m openings breaking up the giant 72x120m hall!
            BuildPartialSubAreaDividerX(geomParent, propsParent, $"Anchor_DivN_F{f}", 18f, 134f, 194f, fy, new[] { 146f, 164f, 182f }, 7.0f, palette);
            BuildPartialSubAreaDividerX(geomParent, propsParent, $"Anchor_DivS_F{f}", -18f, 134f, 194f, fy, new[] { 146f, 164f, 182f }, 7.0f, palette);

            // EastAnchorDisplayIslands are replaced cleanly with open walnut-and-steel gondolas in Content Pass 4.

            // Mannequin showcase plinths lining the wide central promenade (X = 158 and X = 170)
            float[] promZs = { -52f, -38f, -26f, 26f, 38f, 52f };
            for (int i = 0; i < promZs.Length; i++)
            {
                for (int side = 0; side < 2; side++)
                {
                    float mx = side == 0 ? 157.5f : 170.5f;
                    float mz = promZs[i];
                    if (IsRetailPropSpotClear(mx, mz, fy, 1.2f, 1.2f, checkFoodCourtIslands: false))
                    {
                        AddMannequinPlinth(
                            geomParent,
                            propsParent,
                            $"Anchor_Mannequin_F{f}_{i}_{side}",
                            new Vector3(mx, 0f, mz),
                            fy,
                            mannequinMat,
                            garmentMats[(i + f + side) % garmentMats.Length],
                            tableWood,
                            palette);
                    }
                }
            }

            // Dense departmental merchandise grid across North, Mid, and South bays (varied by floor!)
            float[] gridXs = { 136f, 146f, 164f, 178f, 190f };
            float[] gridZs = { -54f, -40f, -28f, -10f, 0f, 10f, 28f, 40f, 54f };
            int gIdx = 0;
            for (int ix = 0; ix < gridXs.Length; ix++)
            {
                for (int iz = 0; iz < gridZs.Length; iz++)
                {
                    float x = gridXs[ix];
                    float z = gridZs[iz];
                    if (!IsRetailPropSpotClear(x, z, fy, 2.2f, 1.5f, checkFoodCourtIslands: false))
                    {
                        continue;
                    }

                    if (f == 0)
                    {
                        // L1: Apparel clothing racks & folded apparel tables
                        if (gIdx % 2 == 0)
                        {
                            AddClothingRackUnit(geomParent, propsParent, $"Anchor_Rack_F0_{gIdx:00}", new Vector3(x, 0f, z), alongX: (gIdx % 4 == 0), fy, garmentMats, palette, rng);
                        }
                        else
                        {
                            AddFoldedApparelTable(geomParent, propsParent, $"Anchor_FoldTbl_F0_{gIdx:00}", new Vector3(x, 0f, z), fy, tableWood, garmentMats, rng);
                        }
                    }
                    else if (f == 1)
                    {
                        // L2: Homewares & Footwear open display shelving
                        AddOpenDisplayShelf(geomParent, propsParent, $"Anchor_Shelf_F1_{gIdx:00}", new Vector3(x, 0f, z), alongX: true, fy, birchMat, garmentMats, palette, rng);
                    }
                    else
                    {
                        // L3: Furniture & Electronics showroom vignettes (sofas, rugs, TV demo consoles)
                        if (gIdx % 2 == 0)
                        {
                            AddLivingRoomVignette(geomParent, propsParent, $"Anchor_Living_F2_{gIdx:00}", new Vector3(x, 0f, z), fy, gIdx % 4 == 0 ? sofaBlue : sofaOchre, birchMat, rugSlate, palette);
                        }
                        else
                        {
                            AddElectronicsDemoStand(geomParent, propsParent, $"Anchor_Elec_F2_{gIdx:00}", new Vector3(x, 0f, z), fy, screenDark, palette);
                        }
                    }

                    gIdx++;
                }
            }

            // Double-sided hanging department signage along central promenade with twin steel ceiling rods
            AddWallSignboard(propsParent, signParent, $"Anchor_DeptSignN_F{f}", new Vector3(164f, fy + 5.6f, 18.4f), 0f, 8.5f, 0.85f, DeptSignLabels[(f * 2) % DeptSignLabels.Length], palette, signFont, fy + 7.0f);
            AddWallSignboard(propsParent, signParent, $"Anchor_DeptSignS_F{f}", new Vector3(164f, fy + 5.6f, -18.4f), 180f, 8.5f, 0.85f, DeptSignLabels[(f * 2 + 1) % DeptSignLabels.Length], palette, signFont, fy + 7.0f);
        }
    }

    // =========================================================================
    // 4. SUPERMARKET (X: -128..0, Z: 104..150, L1, L2, L3)
    // =========================================================================
    private static void FurnishSupermarket(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        System.Random rng,
        MallPalette palette,
        TMP_FontAsset signFont,
        Material groceryStockMat,
        Material foodMenuMat,
        Material freezerGlowMat,
        Material produceGreen,
        Material produceOrange,
        Material tableWood,
        Material[] chairMats)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // A) Wrap existing 3 SupermarketGondolas with vibrant stocked product faces, endcaps & aisle numbers
            for (int i = 0; i < EvadeMallLayout.SupermarketGondolas.Length; i++)
            {
                EvadeMallRect g = EvadeMallLayout.SupermarketGondolas[i];
                AddStockedGondolaFacing(propsParent, signParent, $"Market_StockExist_F{f}_{i:00}", g, fy, i + 1, groceryStockMat, palette, signFont);
            }

            // B) Add 4 extra stocked grocery gondola runs across the open middle/south-east market (keeping >= 4.5m aisles & clear of ramps at Z=127!)
            EvadeMallRect[] extraGondolas =
            {
                new EvadeMallRect(-81.0f, -79.2f, 110f, 121f),
                new EvadeMallRect(-73.0f, -71.2f, 110f, 121f),
                new EvadeMallRect(-57.0f, -55.2f, 132f, 144f),
                new EvadeMallRect(-49.0f, -47.2f, 132f, 144f),
            };

            for (int i = 0; i < extraGondolas.Length; i++)
            {
                EvadeMallRect g = extraGondolas[i];
                if (!IsRetailPropSpotClear(g.CenterX, g.CenterZ, fy, g.SizeX * 0.5f + 0.5f, g.SizeZ * 0.5f + 0.5f, checkFoodCourtIslands: false))
                {
                    continue;
                }

                CreateBox($"Market_ExtraGondola_F{f}_{i:00}", geomParent, new Vector3(g.CenterX, fy + 1.25f, g.CenterZ), new Vector3(g.SizeX, 2.5f, g.SizeZ), palette.WallPlaster, LayerDefault, NavAreaNotWalkable);
                CreateInvisibleBlocker($"Market_ExtraGondolaClip_F{f}_{i:00}", geomParent, new Vector3(g.CenterX, fy + 4.75f, g.CenterZ), new Vector3(g.SizeX + 0.1f, 4.5f, g.SizeZ + 0.1f));
                AddStockedGondolaFacing(propsParent, signParent, $"Market_ExtraStock_F{f}_{i:00}", g, fy, 4 + i, groceryStockMat, palette, signFont);
            }

            // C) Glass-Door Frozen Food Freezers along West wall (X = -126.4) & North wall
            float[] freezerZs = { 112f, 120f, 136f, 144f };
            for (int i = 0; i < freezerZs.Length; i++)
            {
                float fz = freezerZs[i];
                if (IsRetailPropSpotClear(-126.2f, fz, fy, 1.0f, 3.0f, checkFoodCourtIslands: false))
                {
                    CreateBox($"Market_Freezer_F{f}_{i:00}", geomParent, new Vector3(-126.2f, fy + 1.35f, fz), new Vector3(1.6f, 2.7f, 5.6f), palette.BrushedSteel, LayerDefault, NavAreaNotWalkable);
                    CreateVisualBox($"Market_FreezerGlass_F{f}_{i:00}", propsParent, new Vector3(-125.35f, fy + 1.45f, fz), new Vector3(0.12f, 2.05f, 5.1f), freezerGlowMat);
                    CreateVisualBox($"Market_FreezerTop_F{f}_{i:00}", propsParent, new Vector3(-126.2f, fy + 2.82f, fz), new Vector3(1.7f, 0.28f, 5.7f), palette.PlayDeckCyan);
                }
            }

            // D) Produce Bin Islands in open central bay (Z = 114..119, X = -64..-34)
            float[] prodXs = { -64f, -38f };
            for (int i = 0; i < prodXs.Length; i++)
            {
                float px = prodXs[i];
                if (IsRetailPropSpotClear(px, 117f, fy, 2.2f, 1.4f, checkFoodCourtIslands: false))
                {
                    CreateBox($"Market_ProduceBin_F{f}_{i}", geomParent, new Vector3(px, fy + 0.45f, 117f), new Vector3(3.8f, 0.90f, 2.2f), tableWood, LayerDefault, NavAreaNotWalkable);
                    CreateVisualBox($"Market_ProduceGreen_F{f}_{i}", propsParent, new Vector3(px - 0.9f, fy + 0.98f, 117f), new Vector3(1.6f, 0.26f, 1.8f), produceGreen);
                    CreateVisualBox($"Market_ProduceOrange_F{f}_{i}", propsParent, new Vector3(px + 0.9f, fy + 0.98f, 117f), new Vector3(1.6f, 0.26f, 1.8f), produceOrange);
                }
            }

            // E) Upgrade Checkout Lanes with POS monitors, glowing lane signs & candy racks
            for (int i = 0; i < EvadeMallLayout.SupermarketCheckoutLanes.Length; i++)
            {
                EvadeMallRect ck = EvadeMallLayout.SupermarketCheckoutLanes[i];
                CreateVisualBox($"Market_POS_F{f}_{i}", propsParent, new Vector3(ck.CenterX, fy + 1.32f, ck.CenterZ + 0.6f), new Vector3(0.45f, 0.36f, 0.35f), palette.DarkTrim);
                CreateVisualBox($"Market_Candy_F{f}_{i}", propsParent, new Vector3(ck.CenterX, fy + 0.65f, ck.MaxZ + 0.22f), new Vector3(ck.SizeX - 0.1f, 0.95f, 0.32f), groceryStockMat);
            }

            // F) East Food-Hall Dining Tables + Chairs & Glowing Deli/Vendor Menu Boards (expanded on L2/L3)
            CreateVisualBox($"Market_DeliMenu_F{f}", propsParent, new Vector3(-68f, fy + 3.6f, 138.6f), new Vector3(9.5f, 1.3f, 0.16f), foodMenuMat);
            CreateVisualBox($"Market_VendorMenuW_F{f}", propsParent, new Vector3(-31f, fy + 3.6f, 145.1f), new Vector3(10.0f, 1.3f, 0.16f), foodMenuMat);
            CreateVisualBox($"Market_VendorMenuE_F{f}", propsParent, new Vector3(-14f, fy + 3.6f, 145.1f), new Vector3(10.0f, 1.3f, 0.16f), foodMenuMat);

            float[] fhTableXs = { -26f, -10f };
            float[] fhTableZs = { 112f, 122f, 132f };
            int ft = 0;
            for (int ix = 0; ix < fhTableXs.Length; ix++)
            {
                for (int iz = 0; iz < fhTableZs.Length; iz++)
                {
                    if (IsRetailPropSpotClear(fhTableXs[ix], fhTableZs[iz], fy, 1.5f, 1.5f, checkFoodCourtIslands: false))
                    {
                        AddDiningTableSet(geomParent, propsParent, $"Market_DiningSet_F{f}_{ft:00}", new Vector3(fhTableXs[ix], 0f, fhTableZs[iz]), fy, tableWood, chairMats[(ft + f) % chairMats.Length], palette, rng);
                        ft++;
                    }
                }
            }
        }
    }

    // =========================================================================
    // 5. NORDIC WAREHOUSE (X: -200..-128, Z: 60..150, L1, L2, L3)
    // =========================================================================
    private static void FurnishNordicWarehouse(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        System.Random rng,
        MallPalette palette,
        TMP_FontAsset signFont,
        Material nordicBlue,
        Material birchMat,
        Material cardboardLight,
        Material cardboardDark,
        Material wrapWhite,
        Material sofaBlue,
        Material sofaOchre,
        Material rugSlate,
        Material[] garmentMats,
        Material screenDark)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };

        // A) Floors 0 & 1: Fill open steel pallet racks with real individual pallets, cardboard boxes & shrink-wrapped crates!
        for (int f = 0; f <= 1; f++)
        {
            float fy = floorYs[f];

            // Floor safety aisle striping down the central 16m warehouse spine (X = -164)
            CreateVisualBox($"Nordic_SpineLineW_F{f}", propsParent, new Vector3(-169.5f, fy + 0.025f, 108f), new Vector3(0.24f, 0.015f, 64f), palette.GarageYellowStripe);
            CreateVisualBox($"Nordic_SpineLineE_F{f}", propsParent, new Vector3(-158.5f, fy + 0.025f, 108f), new Vector3(0.24f, 0.015f, 64f), palette.GarageYellowStripe);

            for (int i = 0; i < EvadeMallLayout.NordicWarehouseRacks.Length; i++)
            {
                EvadeMallRect r = EvadeMallLayout.NordicWarehouseRacks[i];
                AddOpenWarehouseRackBoxes(propsParent, $"Nordic_RackStock_F{f}_{i:00}", r, fy, cardboardLight, cardboardDark, wrapWhite, palette.PalletWood, rng);
            }

            // Flat-pack pallet stacks & showroom preview islands in the wide north bay (Z = 130..138)
            float[] stageXs = { -170f, -156f, -142f };
            for (int i = 0; i < stageXs.Length; i++)
            {
                float sx = stageXs[i];
                if (IsRetailPropSpotClear(sx, 132f, fy, 2.0f, 1.8f, checkFoodCourtIslands: false))
                {
                    AddPalletCargoStack(geomParent, propsParent, $"Nordic_PalletStack_F{f}_{i}", new Vector3(sx, 0f, 132f), fy, cardboardLight, cardboardDark, wrapWhite, palette.PalletWood, rng);
                }
            }

            // Showroom entry display vignettes near the south-central entrance (varies L1 vs L2)
            if (IsRetailPropSpotClear(-164f, 84f, fy, 2.2f, 1.8f, checkFoodCourtIslands: false))
            {
                AddLivingRoomVignette(geomParent, propsParent, $"Nordic_EntryVig_F{f}", new Vector3(-164f, 0f, 84f), fy, f == 0 ? sofaBlue : sofaOchre, birchMat, rugSlate, palette);
            }

            AddWallSignboard(propsParent, signParent, $"Nordic_AisleSign_F{f}", new Vector3(-164f, fy + 5.7f, 142f), 180f, 11.0f, 0.90f, f == 0 ? "SELF-SERVE WAREHOUSE" : "FLAT-PACK & STORAGE", palette, signFont, fy + 7.0f);
        }

        // B) Floor 2 (L3): Full IKEA-style Furniture Showroom with partial room dividers & living/dining/bedroom vignettes!
        float fy2 = floorYs[2];
        BuildPartialSubAreaDividerX(geomParent, propsParent, "Nordic_ShowDivN_F2", 118f, -194f, -134f, fy2, new[] { -180f, -164f, -148f }, 7.0f, palette);
        BuildPartialSubAreaDividerX(geomParent, propsParent, "Nordic_ShowDivS_F2", 88f, -194f, -134f, fy2, new[] { -180f, -164f, -148f }, 7.0f, palette);

        float[] showXs = { -184f, -164f, -144f };
        float[] showZs = { 78f, 98f, 108f, 128f };
        int vIdx = 0;
        for (int ix = 0; ix < showXs.Length; ix++)
        {
            for (int iz = 0; iz < showZs.Length; iz++)
            {
                float x = showXs[ix];
                float z = showZs[iz];
                if (!IsRetailPropSpotClear(x, z, fy2, 2.4f, 2.0f, checkFoodCourtIslands: false))
                {
                    continue;
                }

                int kind = vIdx % 3;
                if (kind == 0)
                {
                    AddLivingRoomVignette(geomParent, propsParent, $"Nordic_L3_Living_{vIdx:00}", new Vector3(x, 0f, z), fy2, vIdx % 2 == 0 ? sofaBlue : sofaOchre, birchMat, rugSlate, palette);
                }
                else if (kind == 1)
                {
                    AddDiningTableSet(geomParent, propsParent, $"Nordic_L3_Dining_{vIdx:00}", new Vector3(x, 0f, z), fy2, birchMat, nordicBlue, palette, rng);
                }
                else
                {
                    AddOpenDisplayShelf(geomParent, propsParent, $"Nordic_L3_Cubby_{vIdx:00}", new Vector3(x, 0f, z), alongX: true, fy2, birchMat, garmentMats, palette, rng);
                }

                vIdx++;
            }
        }

        AddWallSignboard(propsParent, signParent, "Nordic_ShowSign_F2", new Vector3(-164f, fy2 + 5.7f, 142f), 180f, 11.0f, 0.90f, "NORDIC HOME SHOWROOM", palette, signFont, fy2 + 7.0f);
    }

    // =========================================================================
    // Composite Prop Kit Builders (Merged Visuals + 1 Simple Collider per Cluster)
    // =========================================================================
    private static void AddDiningTableSet(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        Material tableMat,
        Material chairMat,
        MallPalette palette,
        System.Random rng)
    {
        // Single clean BoxCollider covering the table+chair cluster
        GameObject colGo = new GameObject(name + "_Col");
        colGo.transform.SetParent(geomParent, false);
        colGo.transform.position = new Vector3(centerXZ.x, floorY + 0.45f, centerXZ.z);
        colGo.layer = LayerDefault;
        BoxCollider bc = colGo.AddComponent<BoxCollider>();
        bc.size = new Vector3(2.2f, 0.90f, 2.2f);
        GameObjectUtility.SetStaticEditorFlags(colGo, StaticEditorFlags.NavigationStatic);
        GameObjectUtility.SetNavMeshArea(colGo, NavAreaNotWalkable);

        // Table pedestal + top
        CreateVisualCylinder(name + "_Pedestal", propsParent, new Vector3(centerXZ.x, floorY + 0.38f, centerXZ.z), new Vector3(0.22f, 0.38f, 0.22f), palette.DarkTrim);
        CreateVisualBox(name + "_Foot", propsParent, new Vector3(centerXZ.x, floorY + 0.04f, centerXZ.z), new Vector3(0.70f, 0.06f, 0.70f), palette.DarkTrim);
        CreateVisualBox(name + "_Top", propsParent, new Vector3(centerXZ.x, floorY + 0.78f, centerXZ.z), new Vector3(1.38f, 0.08f, 1.38f), tableMat);

        // 4 chairs (N, S, W, E) + trays on table
        AddFoodCourtChairsAndTrays(propsParent, name, centerXZ, 1.38f, 1.38f, floorY, chairMat, palette, rng);
    }

    private static void AddFoodCourtChairsAndTrays(
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float tableSizeX,
        float tableSizeZ,
        float floorY,
        Material chairMat,
        MallPalette palette,
        System.Random rng)
    {
        float ox = tableSizeX * 0.5f + 0.28f;
        float oz = tableSizeZ * 0.5f + 0.28f;
        Vector3[] chairOffsets =
        {
            new Vector3(0f, 0f, oz),
            new Vector3(0f, 0f, -oz),
            new Vector3(ox, 0f, 0f),
            new Vector3(-ox, 0f, 0f),
        };

        for (int c = 0; c < chairOffsets.Length; c++)
        {
            Vector3 cp = centerXZ + chairOffsets[c];
            CreateVisualBox($"{name}_ChairSeat_{c}", propsParent, new Vector3(cp.x, floorY + 0.44f, cp.z), new Vector3(0.46f, 0.07f, 0.46f), chairMat);
            CreateVisualBox($"{name}_ChairLegs_{c}", propsParent, new Vector3(cp.x, floorY + 0.22f, cp.z), new Vector3(0.36f, 0.42f, 0.36f), palette.BrushedSteel);
            Vector3 backDir = chairOffsets[c].normalized * 0.21f;
            Vector3 backScale = Mathf.Abs(backDir.z) > 0.1f ? new Vector3(0.46f, 0.42f, 0.07f) : new Vector3(0.07f, 0.42f, 0.46f);
            CreateVisualBox($"{name}_ChairBack_{c}", propsParent, new Vector3(cp.x + backDir.x, floorY + 0.68f, cp.z + backDir.z), backScale, chairMat);
        }

        // 1-2 colorful food trays + drink cup on tabletop
        float topY = floorY + (tableSizeX > 2.0f ? 1.02f : 0.84f);
        float tx = (float)(rng.NextDouble() * 0.5 - 0.25);
        float tz = (float)(rng.NextDouble() * 0.5 - 0.25);
        CreateVisualBox(name + "_Tray", propsParent, new Vector3(centerXZ.x + tx, topY, centerXZ.z + tz), new Vector3(0.44f, 0.03f, 0.32f), chairMat);
        CreateVisualCylinder(name + "_Cup", propsParent, new Vector3(centerXZ.x + tx + 0.14f, topY + 0.09f, centerXZ.z + tz), new Vector3(0.09f, 0.09f, 0.09f), palette.WallPlaster);
    }

    private static void AddClothingRackUnit(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        bool alongX,
        float floorY,
        Material[] garmentMats,
        MallPalette palette,
        System.Random rng)
    {
        Vector3 colSize = alongX ? new Vector3(2.8f, 1.55f, 0.95f) : new Vector3(0.95f, 1.55f, 2.8f);
        GameObject colGo = new GameObject(name + "_Col");
        colGo.transform.SetParent(geomParent, false);
        colGo.transform.position = new Vector3(centerXZ.x, floorY + 0.775f, centerXZ.z);
        colGo.layer = LayerDefault;
        BoxCollider bc = colGo.AddComponent<BoxCollider>();
        bc.size = colSize;
        GameObjectUtility.SetStaticEditorFlags(colGo, StaticEditorFlags.NavigationStatic);
        GameObjectUtility.SetNavMeshArea(colGo, NavAreaNotWalkable);

        // Brushed steel crossbar & side uprights
        Vector3 barScale = alongX ? new Vector3(2.7f, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, 2.7f);
        CreateVisualBox(name + "_Rail", propsParent, new Vector3(centerXZ.x, floorY + 1.50f, centerXZ.z), barScale, palette.BrushedSteel);
        CreateVisualBox(name + "_Base", propsParent, new Vector3(centerXZ.x, floorY + 0.06f, centerXZ.z), alongX ? new Vector3(2.8f, 0.10f, 0.80f) : new Vector3(0.80f, 0.10f, 2.8f), palette.DarkTrim);
        for (int end = -1; end <= 1; end += 2)
        {
            Vector3 p = alongX ? new Vector3(centerXZ.x + end * 1.32f, floorY + 0.78f, centerXZ.z) : new Vector3(centerXZ.x, floorY + 0.78f, centerXZ.z + end * 1.32f);
            CreateVisualBox($"{name}_Post_{end}", propsParent, p, new Vector3(0.08f, 1.48f, 0.08f), palette.BrushedSteel);
        }

        // 6 colorful hanging garment packs along the rail
        for (int g = 0; g < 6; g++)
        {
            float off = -1.0f + g * 0.40f;
            float gh = 0.72f + (float)rng.NextDouble() * 0.25f;
            Vector3 gp = alongX
                ? new Vector3(centerXZ.x + off, floorY + 1.46f - gh * 0.5f, centerXZ.z)
                : new Vector3(centerXZ.x, floorY + 1.46f - gh * 0.5f, centerXZ.z + off);
            Vector3 gs = alongX ? new Vector3(0.32f, gh, 0.58f) : new Vector3(0.58f, gh, 0.32f);
            CreateVisualBox($"{name}_Garm_{g}", propsParent, gp, gs, garmentMats[rng.Next(garmentMats.Length)]);
        }
    }

    private static void AddGarmentRackDressings(
        Transform propsParent,
        string name,
        EvadeMallRect r,
        float floorY,
        Material[] garmentMats,
        MallPalette palette,
        System.Random rng)
    {
        bool alongX = r.SizeX >= r.SizeZ;
        float span = alongX ? r.SizeX : r.SizeZ;
        int slots = Mathf.Clamp((int)(span / 1.4f), 3, 8);
        for (int s = 0; s < slots; s++)
        {
            float t = (s + 0.5f) / slots - 0.5f;
            float x = alongX ? r.CenterX + t * (r.SizeX - 0.8f) : r.CenterX;
            float z = alongX ? r.CenterZ : r.CenterZ + t * (r.SizeZ - 0.8f);
            Vector3 stackScale = alongX ? new Vector3(0.95f, 0.36f, r.SizeZ * 0.75f) : new Vector3(r.SizeX * 0.75f, 0.36f, 0.95f);
            CreateVisualBox($"{name}_Stack_{s}", propsParent, new Vector3(x, floorY + 1.48f, z), stackScale, garmentMats[rng.Next(garmentMats.Length)]);
        }
    }

    private static void AddFoldedApparelTable(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        Material tableMat,
        Material[] garmentMats,
        System.Random rng)
    {
        CreateBox(name + "_Body", geomParent, new Vector3(centerXZ.x, floorY + 0.44f, centerXZ.z), new Vector3(2.4f, 0.88f, 1.4f), tableMat, LayerDefault, NavAreaNotWalkable);
        for (int i = 0; i < 4; i++)
        {
            float ox = -0.82f + i * 0.55f;
            float h = 0.20f + (float)rng.NextDouble() * 0.16f;
            CreateVisualBox($"{name}_Pile_{i}", propsParent, new Vector3(centerXZ.x + ox, floorY + 0.88f + h * 0.5f, centerXZ.z), new Vector3(0.42f, h, 0.95f), garmentMats[rng.Next(garmentMats.Length)]);
        }
    }

    private static void AddMannequinPlinth(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        Material mannequinMat,
        Material outfitMat,
        Material plinthMat,
        MallPalette palette)
    {
        CreateBox(name + "_Plinth", geomParent, new Vector3(centerXZ.x, floorY + 0.22f, centerXZ.z), new Vector3(1.1f, 0.44f, 1.1f), plinthMat, LayerDefault, NavAreaNotWalkable);
        // Legs + dressed torso + shoulders + low-poly head sphere
        CreateVisualCylinder(name + "_LegL", propsParent, new Vector3(centerXZ.x - 0.12f, floorY + 0.84f, centerXZ.z), new Vector3(0.14f, 0.42f, 0.14f), palette.DarkTrim);
        CreateVisualCylinder(name + "_LegR", propsParent, new Vector3(centerXZ.x + 0.12f, floorY + 0.84f, centerXZ.z), new Vector3(0.14f, 0.42f, 0.14f), palette.DarkTrim);
        CreateVisualBox(name + "_Torso", propsParent, new Vector3(centerXZ.x, floorY + 1.50f, centerXZ.z), new Vector3(0.46f, 0.68f, 0.26f), outfitMat);
        CreateVisualFoliagePuff(name + "_Head", propsParent, new Vector3(centerXZ.x, floorY + 2.04f, centerXZ.z), new Vector3(0.15f, 0.18f, 0.15f), mannequinMat);
    }

    private static void AddOpenDisplayShelf(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        bool alongX,
        float floorY,
        Material woodMat,
        Material[] boxMats,
        MallPalette palette,
        System.Random rng)
    {
        Vector3 colSize = alongX ? new Vector3(3.0f, 1.85f, 0.90f) : new Vector3(0.90f, 1.85f, 3.0f);
        GameObject colGo = new GameObject(name + "_Col");
        colGo.transform.SetParent(geomParent, false);
        colGo.transform.position = new Vector3(centerXZ.x, floorY + 0.925f, centerXZ.z);
        colGo.layer = LayerDefault;
        BoxCollider bc = colGo.AddComponent<BoxCollider>();
        bc.size = colSize;
        GameObjectUtility.SetStaticEditorFlags(colGo, StaticEditorFlags.NavigationStatic);
        GameObjectUtility.SetNavMeshArea(colGo, NavAreaNotWalkable);

        // 4 horizontal shelves + 3 vertical dividers + colorful boxes/goods
        float[] shelfYs = { 0.12f, 0.68f, 1.24f, 1.80f };
        for (int s = 0; s < shelfYs.Length; s++)
        {
            Vector3 shScale = alongX ? new Vector3(3.0f, 0.08f, 0.85f) : new Vector3(0.85f, 0.08f, 3.0f);
            CreateVisualBox($"{name}_Shelf_{s}", propsParent, new Vector3(centerXZ.x, floorY + shelfYs[s], centerXZ.z), shScale, woodMat);
            if (s < 3)
            {
                for (int b = -1; b <= 1; b++)
                {
                    Vector3 bp = alongX
                        ? new Vector3(centerXZ.x + b * 0.92f, floorY + shelfYs[s] + 0.24f, centerXZ.z)
                        : new Vector3(centerXZ.x, floorY + shelfYs[s] + 0.24f, centerXZ.z + b * 0.92f);
                    CreateVisualBox($"{name}_Goods_{s}_{b + 1}", propsParent, bp, new Vector3(0.56f, 0.36f, 0.56f), boxMats[rng.Next(boxMats.Length)]);
                }
            }
        }

        for (int p = -1; p <= 1; p++)
        {
            Vector3 pp = alongX ? new Vector3(centerXZ.x + p * 1.44f, floorY + 0.96f, centerXZ.z) : new Vector3(centerXZ.x, floorY + 0.96f, centerXZ.z + p * 1.44f);
            CreateVisualBox($"{name}_Side_{p + 1}", propsParent, pp, new Vector3(0.08f, 1.80f, 0.84f), palette.BrushedSteel);
        }
    }

    private static void AddStockedGondolaFacing(
        Transform propsParent,
        Transform signParent,
        string name,
        EvadeMallRect g,
        float floorY,
        int aisleNumber,
        Material groceryStockMat,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        // Stocked product faces on both long sides + endcap stacks
        CreateVisualBox(name + "_FaceW", propsParent, new Vector3(g.MinX - 0.06f, floorY + 1.25f, g.CenterZ), new Vector3(0.10f, 2.35f, g.SizeZ - 0.2f), groceryStockMat);
        CreateVisualBox(name + "_FaceE", propsParent, new Vector3(g.MaxX + 0.06f, floorY + 1.25f, g.CenterZ), new Vector3(0.10f, 2.35f, g.SizeZ - 0.2f), groceryStockMat);
        CreateVisualBox(name + "_EndS", propsParent, new Vector3(g.CenterX, floorY + 1.05f, g.MinZ - 0.35f), new Vector3(g.SizeX, 2.0f, 0.62f), groceryStockMat);
        CreateVisualBox(name + "_EndN", propsParent, new Vector3(g.CenterX, floorY + 1.05f, g.MaxZ + 0.35f), new Vector3(g.SizeX, 2.0f, 0.62f), groceryStockMat);
        AddWallSignboard(propsParent, signParent, $"{name}_AisleSign", new Vector3(g.CenterX, floorY + 3.45f, g.MinZ + 0.5f), 0f, 2.4f, 0.62f, $"AISLE {aisleNumber}", palette, signFont);
        // Twin steel riser posts connecting the aisle sign down onto the gondola top header (zero floating)
        CreateVisualCylinder($"{name}_SignPostL", propsParent, new Vector3(g.CenterX - 0.72f, floorY + 2.86f, g.MinZ + 0.5f), new Vector3(0.07f, 0.34f, 0.07f), palette.BrushedSteel);
        CreateVisualCylinder($"{name}_SignPostR", propsParent, new Vector3(g.CenterX + 0.72f, floorY + 2.86f, g.MinZ + 0.5f), new Vector3(0.07f, 0.34f, 0.07f), palette.BrushedSteel);
    }

    private static void AddOpenWarehouseRackBoxes(
        Transform propsParent,
        string name,
        EvadeMallRect r,
        float floorY,
        Material cardboardLight,
        Material cardboardDark,
        Material wrapWhite,
        Material palletWood,
        System.Random rng)
    {
        // 3 open shelf tiers holding staggered pallets & distinct cardboard / wrapped boxes (open air between items!)
        float[] tierYs = { 0.0f, 1.45f, 2.95f };
        int bays = Mathf.Max(3, (int)(r.SizeX / 3.4f));
        float bayW = r.SizeX / bays;

        for (int t = 0; t < tierYs.Length; t++)
        {
            float baseY = floorY + tierYs[t];
            for (int b = 0; b < bays; b++)
            {
                // Leave occasional half-empty pallet slot for authentic warehouse rhythm
                if (rng.NextDouble() < 0.14)
                {
                    continue;
                }

                float bx = r.MinX + (b + 0.5f) * bayW;
                CreateVisualBox($"{name}_Pal_{t}_{b}", propsParent, new Vector3(bx, baseY + 0.08f, r.CenterZ), new Vector3(bayW - 0.55f, 0.15f, r.SizeZ - 0.30f), palletWood);

                float boxH = 0.72f + (float)rng.NextDouble() * 0.42f;
                float boxW = bayW - 0.85f;
                int matPick = rng.Next(3);
                Material mat = matPick == 0 ? cardboardLight : (matPick == 1 ? cardboardDark : wrapWhite);
                CreateVisualBox($"{name}_Box_{t}_{b}", propsParent, new Vector3(bx, baseY + 0.16f + boxH * 0.5f, r.CenterZ), new Vector3(boxW, boxH, r.SizeZ - 0.52f), mat);
            }
        }
    }

    private static void AddPalletCargoStack(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        Material cardboardLight,
        Material cardboardDark,
        Material wrapWhite,
        Material palletWood,
        System.Random rng)
    {
        CreateBox(name + "_Pallet", geomParent, new Vector3(centerXZ.x, floorY + 0.65f, centerXZ.z), new Vector3(2.4f, 1.3f, 1.8f), palletWood, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox(name + "_BoxA", propsParent, new Vector3(centerXZ.x - 0.55f, floorY + 0.72f, centerXZ.z), new Vector3(1.1f, 1.15f, 1.55f), cardboardLight);
        CreateVisualBox(name + "_BoxB", propsParent, new Vector3(centerXZ.x + 0.58f, floorY + 0.56f, centerXZ.z), new Vector3(1.05f, 0.88f, 1.50f), rng.Next(2) == 0 ? cardboardDark : wrapWhite);
    }

    private static void AddLivingRoomVignette(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        Material sofaMat,
        Material woodMat,
        Material rugMat,
        MallPalette palette)
    {
        // Area rug (visual flush on floor)
        CreateVisualBox(name + "_Rug", propsParent, new Vector3(centerXZ.x, floorY + 0.02f, centerXZ.z), new Vector3(3.8f, 0.02f, 2.8f), rugMat);

        // Single BoxCollider for sofa + coffee table footprint
        GameObject colGo = new GameObject(name + "_Col");
        colGo.transform.SetParent(geomParent, false);
        colGo.transform.position = new Vector3(centerXZ.x, floorY + 0.48f, centerXZ.z - 0.35f);
        colGo.layer = LayerDefault;
        BoxCollider bc = colGo.AddComponent<BoxCollider>();
        bc.size = new Vector3(2.8f, 0.96f, 2.1f);
        GameObjectUtility.SetStaticEditorFlags(colGo, StaticEditorFlags.NavigationStatic);
        GameObjectUtility.SetNavMeshArea(colGo, NavAreaNotWalkable);

        // Sofa (base, back, two arms)
        CreateVisualBox(name + "_SofaSeat", propsParent, new Vector3(centerXZ.x, floorY + 0.28f, centerXZ.z - 0.85f), new Vector3(2.5f, 0.46f, 0.92f), sofaMat);
        CreateVisualBox(name + "_SofaBack", propsParent, new Vector3(centerXZ.x, floorY + 0.68f, centerXZ.z - 1.20f), new Vector3(2.5f, 0.56f, 0.24f), sofaMat);
        CreateVisualBox(name + "_SofaArmL", propsParent, new Vector3(centerXZ.x - 1.15f, floorY + 0.50f, centerXZ.z - 0.85f), new Vector3(0.24f, 0.48f, 0.92f), sofaMat);
        CreateVisualBox(name + "_SofaArmR", propsParent, new Vector3(centerXZ.x + 1.15f, floorY + 0.50f, centerXZ.z - 0.85f), new Vector3(0.24f, 0.48f, 0.92f), sofaMat);

        // Birch coffee table in front of sofa
        CreateVisualBox(name + "_CoffeeTop", propsParent, new Vector3(centerXZ.x, floorY + 0.42f, centerXZ.z + 0.30f), new Vector3(1.5f, 0.08f, 0.85f), woodMat);
        CreateVisualBox(name + "_CoffeeLegs", propsParent, new Vector3(centerXZ.x, floorY + 0.20f, centerXZ.z + 0.30f), new Vector3(1.25f, 0.38f, 0.65f), palette.DarkTrim);
    }

    private static void AddElectronicsDemoStand(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        Material screenMat,
        MallPalette palette)
    {
        CreateBox(name + "_Console", geomParent, new Vector3(centerXZ.x, floorY + 0.48f, centerXZ.z), new Vector3(2.8f, 0.96f, 0.90f), palette.DarkTrim, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox(name + "_TV_A", propsParent, new Vector3(centerXZ.x - 0.68f, floorY + 1.52f, centerXZ.z), new Vector3(1.15f, 0.72f, 0.08f), screenMat);
        CreateVisualBox(name + "_TV_B", propsParent, new Vector3(centerXZ.x + 0.68f, floorY + 1.52f, centerXZ.z), new Vector3(1.15f, 0.72f, 0.08f), screenMat);
    }

    private static void BuildPartialSubAreaDividerX(
        Transform geomParent,
        Transform propsParent,
        string name,
        float zCoord,
        float minX,
        float maxX,
        float floorY,
        float[] openingCenters,
        float openingWidth,
        MallPalette palette)
    {
        const float wallH = 6.9f;
        const float wallT = 0.55f;
        float cursor = minX;
        for (int i = 0; i < openingCenters.Length; i++)
        {
            float openMin = openingCenters[i] - openingWidth * 0.5f;
            float openMax = openingCenters[i] + openingWidth * 0.5f;
            if (openMin > cursor + 1.0f)
            {
                float segLen = openMin - cursor;
                float cx = (cursor + openMin) * 0.5f;
                CreateBox($"{name}_Seg_{i}", geomParent, new Vector3(cx, floorY + wallH * 0.5f, zCoord), new Vector3(segLen, wallH, wallT), palette.DeptWall, LayerDefault, NavAreaNotWalkable);
                CreateVisualBox($"{name}_Base_{i}", propsParent, new Vector3(cx, floorY + 0.14f, zCoord), new Vector3(segLen + 0.04f, 0.28f, wallT + 0.08f), palette.DarkTrim);
            }

            // Archway transom header above each 7m opening
            CreateVisualBox($"{name}_Header_{i}", propsParent, new Vector3(openingCenters[i], floorY + wallH - 0.65f, zCoord), new Vector3(openingWidth + 0.2f, 1.3f, wallT), palette.DeptWall);
            cursor = Mathf.Max(cursor, openMax);
        }

        if (maxX > cursor + 1.0f)
        {
            float segLen = maxX - cursor;
            float cx = (cursor + maxX) * 0.5f;
            CreateBox($"{name}_SegEnd", geomParent, new Vector3(cx, floorY + wallH * 0.5f, zCoord), new Vector3(segLen, wallH, wallT), palette.DeptWall, LayerDefault, NavAreaNotWalkable);
        }
    }

    private static void AddWallSignboard(
        Transform propsParent,
        Transform signageParent,
        string name,
        Vector3 position,
        float yawDegrees,
        float width,
        float height,
        string label,
        MallPalette palette,
        TMP_FontAsset signFont,
        float ceilingSupportY = -1f)
    {
        Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
        CreateVisualRotatedBox(name + "_Back", propsParent, position, new Vector3(width, height, 0.16f), rot, palette.SignBackingDark);

        // Visible twin steel ceiling suspension rods when hung overhead
        if (ceilingSupportY > position.y + height * 0.5f + 0.05f)
        {
            float rodBottom = position.y + height * 0.5f;
            float rodHeight = ceilingSupportY - rodBottom;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 rodPos = position + rot * new Vector3(side * (width * 0.38f), height * 0.5f + rodHeight * 0.5f, 0f);
                CreateVisualCylinder($"{name}_Rod_{(side > 0 ? "R" : "L")}", propsParent, rodPos, new Vector3(0.08f, rodHeight * 0.5f, 0.08f), palette.DarkTrim);
            }
        }

        // Double-sided crisp TextMeshPro lettering so signs never read as blank black panels from either side
        for (int face = -1; face <= 1; face += 2)
        {
            Vector3 faceOffset = rot * new Vector3(0f, 0f, face * 0.10f);
            Quaternion faceRot = face < 0 ? rot : rot * Quaternion.Euler(0f, 180f, 0f);
            GameObject textGo = new GameObject(face < 0 ? (name + "_TextF") : (name + "_TextB"));
            textGo.transform.SetParent(signageParent, false);
            textGo.transform.position = position + faceOffset;
            textGo.transform.rotation = faceRot;

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            if (signFont != null)
            {
                tmp.font = signFont;
            }

            tmp.text = label;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 2.8f;
            tmp.fontSizeMax = 6.0f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            tmp.rectTransform.sizeDelta = new Vector2(width - 0.5f, height - 0.14f);
        }
    }

    /// <summary>
    /// Strict clearance guard for Retail Content Pass 2: protects all 105 spawns, all ramps &amp; landings,
    /// all existing zone fixtures, zone cameras, and doorway thresholds so lanes remain &gt;= 4m wide.
    /// </summary>
    private static bool IsRetailPropSpotClear(
        float x,
        float z,
        float floorY,
        float halfX,
        float halfZ,
        bool checkFoodCourtIslands)
    {
        if (!IsPropClearOfNavigationAndSpawns(x, z, floorY, halfX, halfZ))
        {
            return false;
        }

        if (checkFoodCourtIslands && !IsClearOfRectArray(EvadeMallLayout.FoodCourtIslands, x, z, halfX, halfZ, 2.2f))
        {
            return false;
        }

        if (!IsClearOfRectArray(EvadeMallLayout.DeptStoreRackIslands, x, z, halfX, halfZ, 2.2f)
            || !IsClearOfRectArray(EvadeMallLayout.DeptStoreFittingRoomStrips, x, z, halfX, halfZ, 2.2f)
            || !IsClearOfRectArray(EvadeMallLayout.EastAnchorDisplayIslands, x, z, halfX, halfZ, 2.2f)
            || !IsClearOfRectArray(EvadeMallLayout.EastAnchorCounters, x, z, halfX, halfZ, 2.2f)
            || !IsClearOfRectArray(EvadeMallLayout.SupermarketGondolas, x, z, halfX, halfZ, 2.4f)
            || !IsClearOfRectArray(EvadeMallLayout.SupermarketCheckoutLanes, x, z, halfX, halfZ, 2.4f)
            || !IsClearOfRectArray(EvadeMallLayout.SupermarketDiningIslands, x, z, halfX, halfZ, 2.2f)
            || !IsClearOfRectArray(EvadeMallLayout.NordicWarehouseRacks, x, z, halfX, halfZ, 2.4f))
        {
            return false;
        }

        // Protect zone camera positions (shots 02, 06, 15, 19, 20) from foreground obstruction
        Vector3[] protectedCams =
        {
            new Vector3(0f, 0f, -34f),
            new Vector3(-65f, 0f, 27.5f),
            new Vector3(150f, 0f, 46f),
            new Vector3(-103f, 0f, 110f),
            new Vector3(-164f, 0f, 84f),
        };
        for (int i = 0; i < protectedCams.Length; i++)
        {
            if (Mathf.Abs(floorY - protectedCams[i].y) > 2.5f)
            {
                continue;
            }

            float dx = x - protectedCams[i].x;
            float dz = z - protectedCams[i].z;
            if (dx * dx + dz * dz < 22f)
            {
                return false;
            }
        }

        // Keep EastAnchorStore sub-room dividers (X=184) and baffles (Z=+-24) clear
        if (x > 128f && z > -60f && z < 60f)
        {
            if (Mathf.Abs(x - 184f) < 2.5f + halfX)
            {
                return false;
            }

            if (Mathf.Abs(Mathf.Abs(z) - 24f) < 2.2f + halfZ && x < 156f)
            {
                return false;
            }

            if (Mathf.Abs(Mathf.Abs(z) - 18f) < 2.2f + halfZ)
            {
                return false;
            }
        }

        // Keep Supermarket deli wall (Z=139, X:-86..-50) and cooler wall (X=-84, Z:137..149) clear
        if (x > -128f && x < 0f && z > 104f)
        {
            if (z > 136f && x > -88f && x < -48f)
            {
                return false;
            }
        }

        return true;
    }
}
#endif
