#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Evade;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private const string TexMoviePosterAPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_MoviePosterA.png";
    private const string TexMoviePosterBPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_MoviePosterB.png";
    private const string TexMoviePosterCPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_MoviePosterC.png";
    private const string TexArcadeScreenPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_ArcadeScreen.png";
    private const string TexBowlingScorePath = EvadeMallLayout.MaterialsFolderPath + "/Tex_BowlingScore.png";
    private const string TexCinemaScreenPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_CinemaProjectedFrame.png";

    public struct Pass3PlacementStats
    {
        public int CinemaSeats;
        public int CinemaPosters;
        public int CinemaConcessionAndLobbyProps;
        public int ArcadeUprightCabinets;
        public int ArcadeSpecialtyMachines;
        public int KidsSlides;
        public int KidsCrawlTubes;
        public int KidsBallPits;
        public int KidsBallPitSpheres;
        public int KidsClimbingNets;
        public int KidsSoftPlayClusters;
        public int KidsFoamMats;
        public int BowlingNewMiddleLanes;
        public int BowlingTotalLanesDressed;
        public int BowlingScoringScreens;
        public int BowlingSeatingGroups;
        public int BowlingBallRacksAndLounge;
        public int ParkingGarageCars;
        public int ParkingGarageInfrastructure;
        public int AutoCenterLiftCars;
        public int AutoCenterApronCars;
        public int AutoCenterToolChests;
        public int AutoCenterTireRacks;
        public int AutoCenterIndividualTires;
        public int AutoCenterShopEquipment;
    }

    public static Pass3PlacementStats LastPass3Stats { get; private set; }

    private sealed class LeisureAutoMaterials
    {
        public Material SeatCrimson;
        public Material SeatArmrestDark;
        public Material VelvetCurtain;
        public Material PopcornGold;
        public Material BrassTrim;
        public Material PosterA;
        public Material PosterB;
        public Material PosterC;
        public Material ConcessionMenu;
        public Material CinemaProjectedScreen;

        public Material ArcadeScreenGlow;
        public Material[] ArcadeBodyColors;
        public Material[] ArcadeMarqueeColors;
        public Material ButtonRed;
        public Material ButtonBlue;
        public Material AirHockeyDeck;

        public Material[] FoamPastels;
        public Material[] BallPitColors;
        public Material SlideYellow;
        public Material SlideCoral;
        public Material SlideLime;
        public Material SlideSky;
        public Material RopeNetOrange;
        public Material RopeNetTeal;
        public Material TubeClearRing;

        public Material BowlingMaple;
        public Material BowlingGutter;
        public Material BowlingFasciaCyan;
        public Material BowlingFasciaCoral;
        public Material BowlingPinWhite;
        public Material BowlingBoothBurgundy;
        public Material BowlingScoreScreen;
        public Material BilliardFeltGreen;

        public Material[] CarPaintColors;
        public Material CarWindowTint;
        public Material CarTireRubber;
        public Material CarRimSilver;
        public Material CarHeadlightGlow;
        public Material CarTaillightRed;
        public Material ToolChestRed;
        public Material RackSteelBlue;
        public Material RackBeamOrange;
        public Material OilDrumBlue;
        public Material SafetyConeOrange;
    }

    /// <summary>
    /// Content Pass 3: densely furnishes Cinema, Arcade, KidsPlayZone, BowlingAlley,
    /// ParkingGarage, and AutoCenter using systematic grid placement over free floor space,
    /// replacing old placeholder blocks instead of hiding detail inside them, while keeping
    /// all ramps, doorways, spawns, cameras, and wide drive/chase lanes completely clear.
    /// Does NOT touch NavMesh connectivity code.
    /// </summary>
    private static void BuildLeisureAndAutoContentPass(
        Transform geometryParent,
        Transform propsParent,
        Transform signageParent,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        GameObject geomRoot = new GameObject("LeisureAutoPass3_Colliders");
        geomRoot.transform.SetParent(geometryParent, false);
        GameObject propsRoot = new GameObject("LeisureAutoPass3_Props");
        propsRoot.transform.SetParent(propsParent, false);
        GameObject signRoot = new GameObject("LeisureAutoPass3_Signage");
        signRoot.transform.SetParent(signageParent, false);

        LeisureAutoMaterials m = CreateLeisureAutoMaterials(palette);
        Pass3PlacementStats stats = default;

        BuildCinemaContentPass(geomRoot.transform, propsRoot.transform, signRoot.transform, palette, m, signFont, ref stats);
        BuildArcadeContentPass(geomRoot.transform, propsRoot.transform, signRoot.transform, palette, m, signFont, ref stats);
        BuildKidsPlayContentPass(geomRoot.transform, propsRoot.transform, palette, m, ref stats);
        BuildBowlingAlleyContentPass(geomRoot.transform, propsRoot.transform, signRoot.transform, palette, m, signFont, ref stats);
        BuildParkingGarageContentPass(geomRoot.transform, propsRoot.transform, palette, m, ref stats);
        BuildAutoCenterContentPass(geomRoot.transform, propsRoot.transform, palette, m, ref stats);

        LastPass3Stats = stats;
        Debug.Log(
            "[EvadeMallSceneBuilder] Content Pass 3 placed counts: " +
            $"Cinema(seats={stats.CinemaSeats}, posters={stats.CinemaPosters}, lobbyProps={stats.CinemaConcessionAndLobbyProps}) | " +
            $"Arcade(cabinets={stats.ArcadeUprightCabinets}, specialty={stats.ArcadeSpecialtyMachines}) | " +
            $"KidsPlay(slides={stats.KidsSlides}, tubes={stats.KidsCrawlTubes}, ballPits={stats.KidsBallPits}/{stats.KidsBallPitSpheres} balls, nets={stats.KidsClimbingNets}, softClusters={stats.KidsSoftPlayClusters}, foamMats={stats.KidsFoamMats}) | " +
            $"Bowling(newMidLanes={stats.BowlingNewMiddleLanes}, totalLanes={stats.BowlingTotalLanesDressed}, scoreScreens={stats.BowlingScoringScreens}, seating={stats.BowlingSeatingGroups}, racksAndLounge={stats.BowlingBallRacksAndLounge}) | " +
            $"Garage(cars={stats.ParkingGarageCars}, infra={stats.ParkingGarageInfrastructure}) | " +
            $"AutoCenter(liftCars={stats.AutoCenterLiftCars}, apronCars={stats.AutoCenterApronCars}, toolChests={stats.AutoCenterToolChests}, tireRacks={stats.AutoCenterTireRacks}/{stats.AutoCenterIndividualTires} tires, shopEquip={stats.AutoCenterShopEquipment})");
    }

    private static LeisureAutoMaterials CreateLeisureAutoMaterials(MallPalette palette)
    {
        Texture2D posterATex = GenerateOrLoadProceduralTexture(TexMoviePosterAPath, 256, BuildMoviePosterAPixels);
        Texture2D posterBTex = GenerateOrLoadProceduralTexture(TexMoviePosterBPath, 256, BuildMoviePosterBPixels);
        Texture2D posterCTex = GenerateOrLoadProceduralTexture(TexMoviePosterCPath, 256, BuildMoviePosterCPixels);
        Texture2D arcadeTex = GenerateOrLoadProceduralTexture(TexArcadeScreenPath, 256, BuildArcadeScreenPixels);
        Texture2D bowlingTex = GenerateOrLoadProceduralTexture(TexBowlingScorePath, 256, BuildBowlingScorePixels);
        Texture2D cinemaScreenTex = GenerateOrLoadProceduralTexture(TexCinemaScreenPath, 256, BuildCinemaProjectedFramePixels);
        Texture2D menuTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFoodMenuPath);

        Material cinemaProjected = CreateOrLoadMaterial("P3_CinemaProjectedScreen", Color.white, 0.18f, 0f, new Color(0.86f, 0.84f, 0.80f));
        AssignTextureToMaterial(cinemaProjected, cinemaScreenTex);

        Material posterA = CreateOrLoadMaterial("P3_MoviePosterA", Color.white, 0.25f, 0f, new Color(0.55f, 0.58f, 0.65f));
        AssignTextureToMaterial(posterA, posterATex);
        Material posterB = CreateOrLoadMaterial("P3_MoviePosterB", Color.white, 0.25f, 0f, new Color(0.62f, 0.56f, 0.48f));
        AssignTextureToMaterial(posterB, posterBTex);
        Material posterC = CreateOrLoadMaterial("P3_MoviePosterC", Color.white, 0.25f, 0f, new Color(0.50f, 0.60f, 0.62f));
        AssignTextureToMaterial(posterC, posterCTex);

        Material arcadeScreen = CreateOrLoadMaterial("P3_ArcadeScreenGlow", Color.white, 0.55f, 0.05f, new Color(0.70f, 0.85f, 0.92f));
        AssignTextureToMaterial(arcadeScreen, arcadeTex);

        Material bowlingScore = CreateOrLoadMaterial("P3_BowlingScoreScreen", Color.white, 0.45f, 0.05f, new Color(0.52f, 0.72f, 0.92f));
        AssignTextureToMaterial(bowlingScore, bowlingTex);

        Material concessionMenu = CreateOrLoadMaterial("P3_ConcessionMenu", Color.white, 0.30f, 0f, new Color(0.72f, 0.68f, 0.60f));
        if (menuTex != null)
        {
            AssignTextureToMaterial(concessionMenu, menuTex);
        }

        return new LeisureAutoMaterials
        {
            SeatCrimson = CreateOrLoadMaterial("P3_CinemaSeatCrimson", new Color(0.68f, 0.13f, 0.16f), 0.22f, 0.02f),
            SeatArmrestDark = CreateOrLoadMaterial("P3_CinemaArmrestDark", new Color(0.14f, 0.13f, 0.15f), 0.30f, 0.08f),
            VelvetCurtain = CreateOrLoadMaterial("P3_CinemaCurtainVelvet", new Color(0.46f, 0.09f, 0.13f), 0.12f, 0f),
            PopcornGold = CreateOrLoadMaterial("P3_PopcornGold", new Color(0.95f, 0.82f, 0.38f), 0.25f, 0f, new Color(0.28f, 0.22f, 0.06f)),
            BrassTrim = CreateOrLoadMaterial("P3_BrassTrim", new Color(0.82f, 0.66f, 0.28f), 0.65f, 0.55f),
            PosterA = posterA,
            PosterB = posterB,
            PosterC = posterC,
            ConcessionMenu = concessionMenu,
            CinemaProjectedScreen = cinemaProjected,

            ArcadeScreenGlow = arcadeScreen,
            ArcadeBodyColors = new[]
            {
                CreateOrLoadMaterial("P3_ArcadeBodyNavy", new Color(0.14f, 0.18f, 0.36f), 0.35f, 0.08f),
                CreateOrLoadMaterial("P3_ArcadeBodyCrimson", new Color(0.58f, 0.14f, 0.22f), 0.35f, 0.08f),
                CreateOrLoadMaterial("P3_ArcadeBodyTeal", new Color(0.12f, 0.42f, 0.48f), 0.35f, 0.08f),
                CreateOrLoadMaterial("P3_ArcadeBodyPurple", new Color(0.36f, 0.16f, 0.48f), 0.35f, 0.08f),
                CreateOrLoadMaterial("P3_ArcadeBodyGold", new Color(0.68f, 0.48f, 0.14f), 0.35f, 0.08f),
                CreateOrLoadMaterial("P3_ArcadeBodySlate", new Color(0.20f, 0.22f, 0.26f), 0.35f, 0.10f),
            },
            ArcadeMarqueeColors = new[]
            {
                palette.PlayDeckCyan,
                palette.PlayDeckMagenta,
                palette.PlayDeckYellow,
                palette.PlayDeckLime,
            },
            ButtonRed = CreateOrLoadMaterial("P3_ArcadeBtnRed", new Color(0.95f, 0.22f, 0.22f), 0.55f, 0f, new Color(0.45f, 0.06f, 0.06f)),
            ButtonBlue = CreateOrLoadMaterial("P3_ArcadeBtnBlue", new Color(0.20f, 0.62f, 0.98f), 0.55f, 0f, new Color(0.06f, 0.24f, 0.48f)),
            AirHockeyDeck = CreateOrLoadMaterial("P3_AirHockeyDeck", new Color(0.90f, 0.94f, 0.97f), 0.72f, 0.05f),

            FoamPastels = new[]
            {
                CreateOrLoadMaterial("P3_FoamPastelSky", new Color(0.46f, 0.74f, 0.90f), 0.18f, 0f),
                CreateOrLoadMaterial("P3_FoamPastelMint", new Color(0.48f, 0.82f, 0.66f), 0.18f, 0f),
                CreateOrLoadMaterial("P3_FoamPastelButter", new Color(0.94f, 0.84f, 0.44f), 0.18f, 0f),
                CreateOrLoadMaterial("P3_FoamPastelCoral", new Color(0.92f, 0.52f, 0.52f), 0.18f, 0f),
                CreateOrLoadMaterial("P3_FoamPastelLavender", new Color(0.72f, 0.58f, 0.88f), 0.18f, 0f),
            },
            BallPitColors = new[]
            {
                CreateOrLoadMaterial("P3_BallRed", new Color(0.92f, 0.22f, 0.24f), 0.60f, 0f),
                CreateOrLoadMaterial("P3_BallYellow", new Color(0.96f, 0.82f, 0.18f), 0.60f, 0f),
                CreateOrLoadMaterial("P3_BallBlue", new Color(0.20f, 0.56f, 0.95f), 0.60f, 0f),
                CreateOrLoadMaterial("P3_BallGreen", new Color(0.24f, 0.80f, 0.42f), 0.60f, 0f),
                CreateOrLoadMaterial("P3_BallMagenta", new Color(0.92f, 0.30f, 0.76f), 0.60f, 0f),
            },
            SlideYellow = CreateOrLoadMaterial("P3_SlideYellow", new Color(0.95f, 0.78f, 0.18f), 0.58f, 0.02f),
            SlideCoral = CreateOrLoadMaterial("P3_SlideCoral", new Color(0.90f, 0.30f, 0.26f), 0.58f, 0.02f),
            SlideLime = CreateOrLoadMaterial("P3_SlideLime", new Color(0.32f, 0.78f, 0.36f), 0.58f, 0.02f),
            SlideSky = CreateOrLoadMaterial("P3_SlideSky", new Color(0.22f, 0.62f, 0.92f), 0.58f, 0.02f),
            RopeNetOrange = CreateOrLoadMaterial("P3_RopeNetOrange", new Color(0.94f, 0.50f, 0.16f), 0.16f, 0f),
            RopeNetTeal = CreateOrLoadMaterial("P3_RopeNetTeal", new Color(0.16f, 0.70f, 0.68f), 0.16f, 0f),
            TubeClearRing = palette.RailingGlass,

            BowlingMaple = CreateOrLoadMaterial("B1_BowlingMaple", new Color(0.84f, 0.68f, 0.44f), 0.58f, 0.04f),
            BowlingGutter = CreateOrLoadMaterial("B1_BowlingGutter", new Color(0.16f, 0.17f, 0.20f), 0.35f, 0.12f),
            BowlingFasciaCyan = CreateOrLoadMaterial("B1_BowlingFasciaCyan", new Color(0.24f, 0.72f, 0.92f), 0.45f, 0.08f, new Color(0.12f, 0.34f, 0.46f)),
            BowlingFasciaCoral = CreateOrLoadMaterial("B1_BowlingFasciaCoral", new Color(0.92f, 0.36f, 0.48f), 0.45f, 0.08f, new Color(0.42f, 0.14f, 0.20f)),
            BowlingPinWhite = CreateOrLoadMaterial("B1_BowlingPinWhite", new Color(0.95f, 0.94f, 0.92f), 0.65f, 0.04f),
            BowlingBoothBurgundy = CreateOrLoadMaterial("B1_BowlingBoothBurgundy", new Color(0.48f, 0.16f, 0.24f), 0.32f, 0.04f),
            BowlingScoreScreen = bowlingScore,
            BilliardFeltGreen = CreateOrLoadMaterial("P3_BilliardFeltGreen", new Color(0.12f, 0.48f, 0.26f), 0.16f, 0f),

            CarPaintColors = new[]
            {
                CreateOrLoadMaterial("P3_CarPaintCrimson", new Color(0.68f, 0.16f, 0.18f), 0.62f, 0.28f),
                CreateOrLoadMaterial("P3_CarPaintNavy", new Color(0.16f, 0.26f, 0.48f), 0.62f, 0.28f),
                CreateOrLoadMaterial("P3_CarPaintSilver", new Color(0.72f, 0.74f, 0.77f), 0.68f, 0.42f),
                CreateOrLoadMaterial("P3_CarPaintTeal", new Color(0.16f, 0.42f, 0.44f), 0.62f, 0.28f),
                CreateOrLoadMaterial("P3_CarPaintChampagne", new Color(0.76f, 0.68f, 0.54f), 0.58f, 0.25f),
                CreateOrLoadMaterial("P3_CarPaintCharcoal", new Color(0.24f, 0.26f, 0.29f), 0.56f, 0.26f),
                CreateOrLoadMaterial("P3_CarPaintCream", new Color(0.86f, 0.84f, 0.78f), 0.56f, 0.18f),
            },
            CarWindowTint = CreateOrLoadMaterial("P3_CarWindowTint", new Color(0.10f, 0.14f, 0.19f), 0.82f, 0.22f),
            CarTireRubber = CreateOrLoadMaterial("P3_CarTireRubber", new Color(0.13f, 0.13f, 0.14f), 0.16f, 0.02f),
            CarRimSilver = CreateOrLoadMaterial("P3_CarRimSilver", new Color(0.74f, 0.76f, 0.79f), 0.74f, 0.65f),
            CarHeadlightGlow = CreateOrLoadMaterial("P3_CarHeadlightGlow", new Color(0.98f, 0.96f, 0.86f), 0.65f, 0f, new Color(0.72f, 0.68f, 0.52f)),
            CarTaillightRed = CreateOrLoadMaterial("P3_CarTaillightRed", new Color(0.92f, 0.14f, 0.14f), 0.55f, 0f, new Color(0.55f, 0.06f, 0.06f)),
            ToolChestRed = CreateOrLoadMaterial("P3_ToolChestRed", new Color(0.78f, 0.14f, 0.14f), 0.52f, 0.24f),
            RackSteelBlue = CreateOrLoadMaterial("P3_RackSteelBlue", new Color(0.16f, 0.34f, 0.58f), 0.42f, 0.35f),
            RackBeamOrange = CreateOrLoadMaterial("P3_RackBeamOrange", new Color(0.92f, 0.44f, 0.12f), 0.40f, 0.18f),
            OilDrumBlue = CreateOrLoadMaterial("P3_OilDrumBlue", new Color(0.14f, 0.38f, 0.66f), 0.48f, 0.28f),
            SafetyConeOrange = CreateOrLoadMaterial("P3_SafetyConeOrange", new Color(0.96f, 0.42f, 0.10f), 0.35f, 0f),
        };
    }

    // =========================================================================
    // 1. CINEMA (Sloped Individual Seats, Upgraded Concession Stand, Posters)
    // =========================================================================
    private static void BuildCinemaContentPass(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        MallPalette palette,
        LeisureAutoMaterials m,
        TMP_FontAsset signFont,
        ref Pass3PlacementStats stats)
    {
        // A. 3 Theaters: 8 sloped rows x 2 sides x 7 individual sculpted seats = 336 seats
        //    Leaving a clean 4.4m central sloped aisle + front/rear walkways clear.
        for (int t = 0; t < EvadeMallLayout.CinemaTheaters.Length; t++)
        {
            EvadeMallRect th = EvadeMallLayout.CinemaTheaters[t];
            float cz = th.CenterZ;

            // Pleated velvet stage curtains + dark screen bezel + projected widescreen movie image on X=95.14
            float halfScreenZ = (th.SizeZ - 4.5f) * 0.5f;
            CreateVisualBox($"P3_CinemaValance_T{t + 1}", propsParent, new Vector3(95.0f, 12.55f, cz), new Vector3(0.55f, 0.70f, th.SizeZ - 2.6f), m.VelvetCurtain);
            CreateVisualBox($"P3_CinemaProscenium_T{t + 1}", propsParent, new Vector3(94.6f, 0.32f, cz), new Vector3(1.2f, 0.64f, th.SizeZ - 4.2f), palette.DarkTrim);
            CreateVisualBox($"P3_CinemaScreenFrame_T{t + 1}", propsParent, new Vector3(95.16f, 9.65f, cz), new Vector3(0.18f, 5.75f, th.SizeZ - 4.1f), palette.DarkTrim);
            CreateVisualBox($"P3_CinemaScreenImage_T{t + 1}", propsParent, new Vector3(95.08f, 9.65f, cz), new Vector3(0.08f, 5.35f, th.SizeZ - 4.5f), m.CinemaProjectedScreen);
            for (int side = -1; side <= 1; side += 2)
            {
                float curtZ = cz + side * (halfScreenZ + 0.75f);
                for (int pleat = 0; pleat < 3; pleat++)
                {
                    float pz = curtZ + side * (pleat * 0.36f - 0.36f);
                    CreateVisualBox($"P3_CinemaCurtain_T{t + 1}_{(side > 0 ? "N" : "S")}_{pleat}", propsParent, new Vector3(95.02f, 6.8f, pz), new Vector3(0.42f, 11.4f, 0.28f), m.VelvetCurtain);
                }

                // Side-wall acoustic pilasters, brass dado trim rail & warm emissive sconces (zero extra real-time lights)
                float wallZ = (side > 0 ? th.MaxZ : th.MinZ) - side * 0.38f;
                for (int pil = 0; pil < 5; pil++)
                {
                    float px = 57.5f + pil * 8.2f;
                    float slopeY = Mathf.Lerp(7.0f, 0.0f, Mathf.Clamp01((px - 52f) / (86f - 52f)));
                    float pilH = 13.4f - slopeY;
                    CreateVisualBox($"P3_CinemaPilaster_T{t + 1}_{(side > 0 ? "N" : "S")}_{pil}", propsParent, new Vector3(px, slopeY + pilH * 0.5f, wallZ), new Vector3(0.48f, pilH, 0.24f), m.VelvetCurtain);
                    CreateVisualBox($"P3_CinemaSconceBack_T{t + 1}_{(side > 0 ? "N" : "S")}_{pil}", propsParent, new Vector3(px, slopeY + 3.25f, wallZ - side * 0.14f), new Vector3(0.30f, 0.68f, 0.12f), m.BrassTrim);
                    CreateVisualBox($"P3_CinemaSconceGlow_T{t + 1}_{(side > 0 ? "N" : "S")}_{pil}", propsParent, new Vector3(px, slopeY + 3.35f, wallZ - side * 0.20f), new Vector3(0.20f, 0.42f, 0.10f), palette.EmergencyAmberEmissive);
                }

                CreateVisualBox($"P3_CinemaDadoRail_T{t + 1}_{(side > 0 ? "N" : "S")}", propsParent, new Vector3(74.0f, 8.2f, wallZ), new Vector3(38.0f, 0.24f, 0.16f), m.BrassTrim);
            }

            // 8 stepped rows along the 11.63-deg ramp slope (x = 55.6 .. 82.2)
            const int rowCount = 8;
            const int seatsPerSide = 7;
            const float seatPitchZ = 0.86f;
            Quaternion backrestTilt = Quaternion.Euler(0f, 0f, -12f);

            for (int row = 0; row < rowCount; row++)
            {
                float rx = 55.6f + row * 3.8f;
                float floorY = Mathf.Lerp(7.0f, 0.0f, (rx - 52f) / (86f - 52f));

                for (int side = -1; side <= 1; side += 2)
                {
                    string sideTag = side > 0 ? "N" : "S";
                    float innerSeatZ = cz + side * 2.55f;
                    float bankCenterZ = cz + side * (2.55f + (seatsPerSide - 1) * seatPitchZ * 0.5f);
                    float bankSpanZ = seatsPerSide * seatPitchZ + 0.16f;

                    // Single clean NavAreaNotWalkable collider per row-bank (48 total for 336 seats)
                    CreateInvisibleNavBlocker(
                        $"P3_CinemaRowCol_T{t + 1}_R{row}_{sideTag}",
                        geomParent,
                        new Vector3(rx, floorY + 0.56f, bankCenterZ),
                        new Vector3(0.92f, 1.12f, bankSpanZ));

                    // Flush glowing amber step-edge marker along the 4.4m central aisle
                    CreateVisualBox(
                        $"P3_CinemaAisleStrip_T{t + 1}_R{row}_{sideTag}",
                        propsParent,
                        new Vector3(rx, floorY + 0.04f, cz + side * 2.15f),
                        new Vector3(1.85f, 0.06f, 0.14f),
                        palette.EmergencyAmberEmissive);

                    // Individual sculpted seats (pedestal, cushion, angled backrest, shared armrests)
                    for (int s = 0; s < seatsPerSide; s++)
                    {
                        float sz = innerSeatZ + side * (s * seatPitchZ);
                        string seatPrefix = $"P3_CinemaSeat_T{t + 1}_R{row}_{sideTag}_{s}";

                        // Pedestal foot + crimson seat cushion + angled crimson backrest
                        CreateVisualBox(seatPrefix + "_Base", propsParent, new Vector3(rx, floorY + 0.20f, sz), new Vector3(0.32f, 0.40f, 0.42f), m.SeatArmrestDark);
                        CreateVisualBox(seatPrefix + "_Cush", propsParent, new Vector3(rx + 0.10f, floorY + 0.44f, sz), new Vector3(0.56f, 0.15f, 0.64f), m.SeatCrimson);
                        CreateVisualRotatedBox(
                            seatPrefix + "_Back",
                            propsParent,
                            new Vector3(rx - 0.18f, floorY + 0.86f, sz),
                            new Vector3(0.18f, 0.82f, 0.64f),
                            backrestTilt,
                            m.SeatCrimson);
                        // Headrest accent cap
                        CreateVisualRotatedBox(
                            seatPrefix + "_Head",
                            propsParent,
                            new Vector3(rx - 0.25f, floorY + 1.24f, sz),
                            new Vector3(0.20f, 0.14f, 0.54f),
                            backrestTilt,
                            m.SeatArmrestDark);

                        // Armrest divider
                        float armZ = sz - side * (seatPitchZ * 0.5f);
                        CreateVisualBox(seatPrefix + "_Arm", propsParent, new Vector3(rx + 0.04f, floorY + 0.56f, armZ), new Vector3(0.54f, 0.12f, 0.11f), m.SeatArmrestDark);
                        stats.CinemaSeats++;
                    }

                    // Outer end armrest
                    float outerArmZ = innerSeatZ + side * ((seatsPerSide - 0.5f) * seatPitchZ);
                    CreateVisualBox($"P3_CinemaOuterArm_T{t + 1}_R{row}_{sideTag}", propsParent, new Vector3(rx + 0.04f, floorY + 0.56f, outerArmZ), new Vector3(0.54f, 0.12f, 0.11f), m.SeatArmrestDark);
                }
            }
        }

        // B. Upgraded Ground Concession Kiosk (X=44, Z=64) + Upper Express Snack Counter (X=45, Z=23, Y=7.0)
        // Popcorn warmer case filled with golden popcorn puffs + soda fountains + candy display + hanging menu board
        CreateVisualBox("P3_Concession_PopcornCase", propsParent, new Vector3(44.0f, 1.88f, 66.4f), new Vector3(1.10f, 1.25f, 1.60f), palette.RailingGlass);
        CreateVisualBox("P3_Concession_PopcornTop", propsParent, new Vector3(44.0f, 2.54f, 66.4f), new Vector3(1.18f, 0.18f, 1.68f), palette.VendorRedTrim);
        for (int p = 0; p < 12; p++)
        {
            float px = 43.75f + (p % 3) * 0.25f;
            float pz = 65.85f + (p / 3) * 0.36f;
            float py = 1.48f + ((p % 2) * 0.18f);
            CreateVisualFoliagePuff($"P3_PopcornPuff_{p}", propsParent, new Vector3(px, py, pz), new Vector3(0.32f, 0.28f, 0.32f), m.PopcornGold);
        }

        // Twin soda dispensers + nozzle bars
        for (int d = 0; d < 2; d++)
        {
            float dz = 61.5f + d * 1.65f;
            CreateVisualBox($"P3_SodaTower_{d}", propsParent, new Vector3(44.1f, 1.68f, dz), new Vector3(0.82f, 1.02f, 1.12f), palette.BrushedSteel);
            CreateVisualBox($"P3_SodaHeader_{d}", propsParent, new Vector3(44.1f, 2.08f, dz), new Vector3(0.88f, 0.26f, 1.16f), d == 0 ? palette.VendorRedTrim : palette.PlayDeckCyan);
            CreateVisualBox($"P3_SodaDrip_{d}", propsParent, new Vector3(43.55f, 1.24f, dz), new Vector3(0.30f, 0.08f, 1.04f), palette.DarkTrim);
        }

        // Cash registers + candy bar showcase tiers along front of concession
        CreateVisualBox("P3_Concession_RegA", propsParent, new Vector3(43.1f, 1.38f, 64.0f), new Vector3(0.55f, 0.42f, 0.62f), palette.DarkTrim);
        CreateVisualBox("P3_Concession_RegB", propsParent, new Vector3(44.9f, 1.38f, 64.0f), new Vector3(0.55f, 0.42f, 0.62f), palette.DarkTrim);
        CreateVisualBox("P3_Concession_MenuW", propsParent, new Vector3(42.22f, 3.85f, 64.0f), new Vector3(0.10f, 0.72f, 5.2f), m.ConcessionMenu);
        CreateVisualBox("P3_Concession_MenuE", propsParent, new Vector3(45.78f, 3.85f, 64.0f), new Vector3(0.10f, 0.72f, 5.2f), m.ConcessionMenu);
        stats.CinemaConcessionAndLobbyProps += 8;

        // Velvet stanchion queue posts + red guide ropes flanking West side of concession (clear 4.5m walkway)
        for (int q = 0; q < 4; q++)
        {
            float qz = 60.2f + q * 2.5f;
            CreateVisualCylinder($"P3_StanchionPost_{q}", propsParent, new Vector3(40.1f, 0.48f, qz), new Vector3(0.12f, 0.48f, 0.12f), m.BrassTrim);
            CreateVisualCylinder($"P3_StanchionBase_{q}", propsParent, new Vector3(40.1f, 0.04f, qz), new Vector3(0.36f, 0.04f, 0.36f), m.BrassTrim);
            if (q < 3)
            {
                CreateVisualBox($"P3_StanchionRope_{q}", propsParent, new Vector3(40.1f, 0.78f, qz + 1.25f), new Vector3(0.08f, 0.08f, 2.42f), m.SeatCrimson);
            }
            stats.CinemaConcessionAndLobbyProps++;
        }

        // Upper Lobby Express Snack Bar (X=44.5, Z=23, Y=7.0 — clear of ramp X=41 Z=36..54 and spawn 46,7.2,46)
        CreateBox("P3_CinemaUpperSnackCounter", geomParent, new Vector3(44.5f, 7.56f, 23.0f), new Vector3(2.4f, 1.12f, 5.8f), palette.VendorRedTrim, LayerDefault, NavAreaNotWalkable);
        CreateVisualBox("P3_CinemaUpperSnackTop", propsParent, new Vector3(44.5f, 8.15f, 23.0f), new Vector3(2.58f, 0.10f, 6.0f), palette.WallPlaster);
        CreateVisualBox("P3_CinemaUpperPopcorn", propsParent, new Vector3(44.5f, 8.72f, 24.4f), new Vector3(0.95f, 1.05f, 1.25f), palette.RailingGlass);
        CreateVisualFoliagePuff("P3_CinemaUpperPopcornFill", propsParent, new Vector3(44.5f, 8.48f, 24.4f), new Vector3(0.70f, 0.50f, 0.90f), m.PopcornGold);
        CreateVisualBox("P3_CinemaUpperSoda", propsParent, new Vector3(44.5f, 8.65f, 21.6f), new Vector3(0.75f, 0.95f, 1.15f), palette.BrushedSteel);
        CreateVisualBox("P3_CinemaUpperMenu", propsParent, new Vector3(44.5f, 10.65f, 23.0f), new Vector3(0.22f, 0.95f, 4.6f), m.ConcessionMenu);
        // Visible steel ceiling hangers for upper concession menu
        CreateVisualCylinder("P3_CinemaUpperMenuRodA", propsParent, new Vector3(44.5f, 12.55f, 21.2f), new Vector3(0.08f, 1.45f, 0.08f), palette.DarkTrim);
        CreateVisualCylinder("P3_CinemaUpperMenuRodB", propsParent, new Vector3(44.5f, 12.55f, 24.8f), new Vector3(0.08f, 1.45f, 0.08f), palette.DarkTrim);
        stats.CinemaConcessionAndLobbyProps += 2;

        // Ticket-tear podiums beside Theater 1/2/3 upper entrances (offset South of 6.5m portals)
        float[] theaterPortalZs = { 24.5f, 46.0f, 67.5f };
        for (int tp = 0; tp < theaterPortalZs.Length; tp++)
        {
            float podZ = theaterPortalZs[tp] - 4.4f;
            CreateBox($"P3_CinemaTicketPodium_{tp}", geomParent, new Vector3(49.8f, 7.55f, podZ), new Vector3(0.9f, 1.1f, 0.9f), palette.DarkTrim, LayerDefault, NavAreaNotWalkable);
            CreateVisualBox($"P3_CinemaTicketPodiumTop_{tp}", propsParent, new Vector3(49.8f, 8.15f, podZ), new Vector3(1.02f, 0.10f, 1.02f), m.BrassTrim);
            stats.CinemaConcessionAndLobbyProps++;
        }

        // C. 24 Backlit Framed Movie Poster Lightboxes along Ground & Upper Lobby walls
        Material[] posterMats = { m.PosterA, m.PosterB, m.PosterC };
        float[] gfPosterZs = { 19f, 25f, 31f, 38f, 45f, 52f, 61f, 71f };
        for (int p = 0; p < gfPosterZs.Length; p++)
        {
            AddFramedMoviePoster(propsParent, $"P3_Poster_GF_E_{p}", new Vector3(51.62f, 2.75f, gfPosterZs[p]), -1f, posterMats[p % 3], m.BrassTrim, palette.DarkTrim);
            stats.CinemaPosters++;
        }

        float[] ufWestPosterZs = { 19f, 26f, 33f, 41f, 49f, 57f, 65f, 73f };
        for (int p = 0; p < ufWestPosterZs.Length; p++)
        {
            AddFramedMoviePoster(propsParent, $"P3_Poster_UF_W_{p}", new Vector3(34.42f, 9.75f, ufWestPosterZs[p]), 1f, posterMats[(p + 1) % 3], m.BrassTrim, palette.DarkTrim);
            stats.CinemaPosters++;
        }

        // Upper East wall between theater doorways (doorways at 24.5, 46.0, 67.5 with width 6.5m)
        float[] ufEastPosterZs = { 17.8f, 30.6f, 34.4f, 39.2f, 52.8f, 57.6f, 61.4f, 74.2f };
        for (int p = 0; p < ufEastPosterZs.Length; p++)
        {
            AddFramedMoviePoster(propsParent, $"P3_Poster_UF_E_{p}", new Vector3(51.60f, 9.75f, ufEastPosterZs[p]), -1f, posterMats[(p + 2) % 3], m.BrassTrim, palette.DarkTrim);
            stats.CinemaPosters++;
        }
    }

    private static void AddFramedMoviePoster(
        Transform parent,
        string name,
        Vector3 wallPos,
        float normalSignX,
        Material posterMat,
        Material brassMat,
        Material frameDarkMat)
    {
        CreateVisualBox(name + "_Frame", parent, wallPos, new Vector3(0.14f, 2.24f, 1.62f), frameDarkMat);
        CreateVisualBox(name + "_Trim", parent, wallPos + new Vector3(normalSignX * 0.04f, 0f, 0f), new Vector3(0.10f, 2.12f, 1.50f), brassMat);
        CreateVisualBox(name + "_Art", parent, wallPos + new Vector3(normalSignX * 0.09f, 0f, 0f), new Vector3(0.05f, 1.94f, 1.32f), posterMat);
        CreateVisualBox(name + "_Lamp", parent, wallPos + new Vector3(normalSignX * 0.16f, 1.22f, 0f), new Vector3(0.24f, 0.10f, 0.90f), brassMat);
    }

    // =========================================================================
    // 2. ARCADE (Dense Rows of Glowing Upright Cabinets, Claw & Racing Units)
    // =========================================================================
    private static void BuildArcadeContentPass(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        MallPalette palette,
        LeisureAutoMaterials m,
        TMP_FontAsset signFont,
        ref Pass3PlacementStats stats)
    {
        int cabSeed = 0;

        // A. Populate all 8 core ArcadeCabinetBanks with dense back-to-back individual upright cabinets
        //    (colliders already exist as invisible NavAreaNotWalkable blockers from BuildArcadePlayZone)
        for (int b = 0; b < EvadeMallLayout.ArcadeCabinetBanks.Length; b++)
        {
            EvadeMallRect bank = EvadeMallLayout.ArcadeCabinetBanks[b];
            int cabsPerSide = Mathf.Max(4, Mathf.FloorToInt(bank.SizeX / 0.96f));
            float stepX = bank.SizeX / cabsPerSide;

            for (int side = -1; side <= 1; side += 2)
            {
                float cz = bank.CenterZ + side * (bank.SizeZ * 0.25f);
                float facingYaw = side > 0 ? 0f : 180f;
                for (int c = 0; c < cabsPerSide; c++)
                {
                    float cx = bank.MinX + (c + 0.5f) * stepX;
                    BuildUprightArcadeCabinet(
                        propsParent,
                        $"P3_ArcBank_{b}_{side}_{c}",
                        new Vector3(cx, EvadeMallLayout.GroundFloorY, cz),
                        facingYaw,
                        cabSeed++,
                        m,
                        palette);
                    stats.ArcadeUprightCabinets++;
                }
            }
        }

        // B. Systematic Perimeter Wall Arcade Rows (North Z=-15.2, East X=-35.2, West X=-94.8, South Z=-76.8)
        //    Strictly skips doorways (North -78/-52, West -46, East -46, South -65), spawns, and camera 08!
        PlaceArcadeWallRowAlongX(geomParent, propsParent, "NorthWallW", -90.5f, -83.5f, -15.15f, 180f, ref cabSeed, m, palette, ref stats);
        PlaceArcadeWallRowAlongX(geomParent, propsParent, "NorthWallM", -71.5f, -59.5f, -15.15f, 180f, ref cabSeed, m, palette, ref stats);
        PlaceArcadeWallRowAlongX(geomParent, propsParent, "NorthWallE", -45.5f, -38.5f, -15.15f, 180f, ref cabSeed, m, palette, ref stats);

        PlaceArcadeWallRowAlongX(geomParent, propsParent, "SouthWallW", -82.5f, -71.0f, -76.85f, 0f, ref cabSeed, m, palette, ref stats);
        PlaceArcadeWallRowAlongX(geomParent, propsParent, "SouthWallE", -59.0f, -40.5f, -76.85f, 0f, ref cabSeed, m, palette, ref stats);

        PlaceArcadeWallRowAlongZ(geomParent, propsParent, "EastWallN", -38.0f, -21.5f, -35.15f, -90f, ref cabSeed, m, palette, ref stats);
        PlaceArcadeWallRowAlongZ(geomParent, propsParent, "EastWallS", -70.5f, -54.0f, -35.15f, -90f, ref cabSeed, m, palette, ref stats);

        PlaceArcadeWallRowAlongZ(geomParent, propsParent, "WestWallN", -38.0f, -22.5f, -94.85f, 90f, ref cabSeed, m, palette, ref stats);
        PlaceArcadeWallRowAlongZ(geomParent, propsParent, "WestWallS", -68.5f, -54.0f, -94.85f, 90f, ref cabSeed, m, palette, ref stats);

        // C. Mid-Floor Double-Sided Arcade Banks with Overhead Neon Arch Headers (sub-areas around the play tower, >= 4.2m chase loops!)
        EvadeMallRect[] extraBanks =
        {
            new EvadeMallRect(-77.5f, -71.5f, -25.0f, -22.6f),
            new EvadeMallRect(-58.5f, -52.5f, -25.0f, -22.6f),
            new EvadeMallRect(-81.5f, -75.5f, -57.2f, -54.8f),
            new EvadeMallRect(-54.5f, -47.5f, -57.2f, -54.8f),
            new EvadeMallRect(-82.5f, -75.5f, -38.0f, -35.6f),
            new EvadeMallRect(-54.5f, -47.5f, -38.0f, -35.6f),
        };
        for (int eb = 0; eb < extraBanks.Length; eb++)
        {
            EvadeMallRect bank = extraBanks[eb];
            if (!IsPass3SpotClear(bank.CenterX, bank.CenterZ, 0, 2.2f, 2.6f))
            {
                continue;
            }

            CreateInvisibleNavBlocker($"P3_ArcExtraCol_{eb}", geomParent, new Vector3(bank.CenterX, 1.05f, bank.CenterZ), new Vector3(bank.SizeX, 2.1f, bank.SizeZ));
            CreateInvisibleBlocker($"P3_ArcExtraClip_{eb}", geomParent, new Vector3(bank.CenterX, 4.25f, bank.CenterZ), new Vector3(bank.SizeX, 4.3f, bank.SizeZ));

            int cabsPerSide = Mathf.Max(4, Mathf.FloorToInt(bank.SizeX / 0.96f));
            float stepX = bank.SizeX / cabsPerSide;
            for (int side = -1; side <= 1; side += 2)
            {
                float cz = bank.CenterZ + side * (bank.SizeZ * 0.25f);
                float facingYaw = side > 0 ? 0f : 180f;
                for (int c = 0; c < cabsPerSide; c++)
                {
                    float cx = bank.MinX + (c + 0.5f) * stepX;
                    BuildUprightArcadeCabinet(propsParent, $"P3_ArcExtra_{eb}_{side}_{c}", new Vector3(cx, 0f, cz), facingYaw, cabSeed++, m, palette);
                    stats.ArcadeUprightCabinets++;
                }
            }

            // Overhead neon arch gantry header framing the cabinet bank as a distinct arcade sub-aisle
            Material archMat = m.ArcadeMarqueeColors[eb % m.ArcadeMarqueeColors.Length];
            CreateVisualBox($"P3_ArcExtraArchPostL_{eb}", propsParent, new Vector3(bank.MinX + 0.14f, 1.55f, bank.CenterZ), new Vector3(0.18f, 3.1f, 0.22f), palette.DarkTrim);
            CreateVisualBox($"P3_ArcExtraArchPostR_{eb}", propsParent, new Vector3(bank.MaxX - 0.14f, 1.55f, bank.CenterZ), new Vector3(0.18f, 3.1f, 0.22f), palette.DarkTrim);
            CreateVisualBox($"P3_ArcExtraArchBeam_{eb}", propsParent, new Vector3(bank.CenterX, 3.02f, bank.CenterZ), new Vector3(bank.SizeX, 0.34f, 0.32f), archMat);
        }

        // C2. Four North-South Inner Arcade Alley Banks (creating glowing sub-aisles >= 4.4m wide along East & West floors!)
        EvadeMallRect[] extraBanksZ =
        {
            new EvadeMallRect(-41.5f, -39.1f, -39.5f, -33.5f),
            new EvadeMallRect(-41.5f, -39.1f, -59.5f, -53.5f),
            new EvadeMallRect(-88.9f, -86.5f, -39.5f, -33.5f),
            new EvadeMallRect(-88.9f, -86.5f, -59.5f, -53.5f),
        };
        for (int eb = 0; eb < extraBanksZ.Length; eb++)
        {
            EvadeMallRect bank = extraBanksZ[eb];
            if (!IsPass3SpotClear(bank.CenterX, bank.CenterZ, 0, 2.2f, 2.5f))
            {
                continue;
            }

            CreateInvisibleNavBlocker($"P3_ArcExtraZCol_{eb}", geomParent, new Vector3(bank.CenterX, 1.05f, bank.CenterZ), new Vector3(bank.SizeX, 2.1f, bank.SizeZ));
            CreateInvisibleBlocker($"P3_ArcExtraZClip_{eb}", geomParent, new Vector3(bank.CenterX, 4.25f, bank.CenterZ), new Vector3(bank.SizeX, 4.3f, bank.SizeZ));

            int cabsPerSide = Mathf.Max(4, Mathf.FloorToInt(bank.SizeZ / 0.96f));
            float stepZ = bank.SizeZ / cabsPerSide;
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = bank.CenterX + side * (bank.SizeX * 0.25f);
                float facingYaw = side > 0 ? 90f : -90f;
                for (int c = 0; c < cabsPerSide; c++)
                {
                    float cz = bank.MinZ + (c + 0.5f) * stepZ;
                    BuildUprightArcadeCabinet(propsParent, $"P3_ArcExtraZ_{eb}_{side}_{c}", new Vector3(cx, 0f, cz), facingYaw, cabSeed++, m, palette);
                    stats.ArcadeUprightCabinets++;
                }
            }

            Material archMat = m.ArcadeMarqueeColors[(eb + 2) % m.ArcadeMarqueeColors.Length];
            CreateVisualBox($"P3_ArcExtraZBeam_{eb}", propsParent, new Vector3(bank.CenterX, 2.75f, bank.CenterZ), new Vector3(0.32f, 0.30f, bank.SizeZ), archMat);
        }

        // C3. Two Ticket & Prize Redemption Counters (NE Plaza & SE Plaza, snug 1:1 colliders!)
        Vector3[] prizeCenters =
        {
            new Vector3(-53.5f, 0f, -30.5f),
            new Vector3(-53.5f, 0f, -62.5f),
        };
        for (int pk = 0; pk < prizeCenters.Length; pk++)
        {
            Vector3 pp = prizeCenters[pk];
            if (!IsPass3SpotClear(pp.x, pp.z, 0, 2.2f, 2.6f))
            {
                continue;
            }

            string tag = $"P3_ArcPrize_{pk}";
            CreateInvisibleNavBlocker(tag + "_Col", geomParent, pp + new Vector3(0f, 0.90f, 0f), new Vector3(4.8f, 1.80f, 2.1f));
            CreateVisualBox(tag + "_Base", propsParent, pp + new Vector3(0f, 0.52f, 0f), new Vector3(4.7f, 1.04f, 2.0f), m.ArcadeBodyColors[pk % m.ArcadeBodyColors.Length]);
            CreateVisualBox(tag + "_Top", propsParent, pp + new Vector3(0f, 1.08f, 0f), new Vector3(4.85f, 0.10f, 2.12f), palette.BrushedSteel);
            CreateVisualBox(tag + "_Glass", propsParent, pp + new Vector3(0f, 1.48f, 0f), new Vector3(4.55f, 0.72f, 1.75f), palette.RailingGlass);
            CreateVisualBox(tag + "_PostL", propsParent, pp + new Vector3(-2.15f, 1.65f, 0f), new Vector3(0.16f, 3.30f, 0.16f), palette.DarkTrim);
            CreateVisualBox(tag + "_PostR", propsParent, pp + new Vector3(2.15f, 1.65f, 0f), new Vector3(0.16f, 3.30f, 0.16f), palette.DarkTrim);
            CreateVisualBox(tag + "_Canopy", propsParent, pp + new Vector3(0f, 3.18f, 0f), new Vector3(4.95f, 0.42f, 2.20f), pk == 0 ? palette.PlayDeckCyan : palette.PlayDeckMagenta);
            for (int pr = 0; pr < 6; pr++)
            {
                float px = pp.x - 1.75f + pr * 0.70f;
                CreateVisualFoliagePuff($"{tag}_Plush_{pr}", propsParent, new Vector3(px, 1.32f, pp.z), new Vector3(0.42f, 0.38f, 0.42f), m.BallPitColors[(pk + pr) % m.BallPitColors.Length]);
            }

            stats.ArcadeSpecialtyMachines++;
        }

        // D. Specialty Arcade Machines: Glass Claw Cranes & Air Hockey Tables (placed clear of new banks & Shot 08!)
        Vector3[] clawPositions =
        {
            new Vector3(-76.0f, 0f, -66.5f),
            new Vector3(-53.5f, 0f, -68.2f),
            new Vector3(-76.0f, 0f, -30.5f),
        };
        for (int i = 0; i < clawPositions.Length; i++)
        {
            Vector3 cp = clawPositions[i];
            if (!IsPass3SpotClear(cp.x, cp.z, 0, 2.2f, 2.4f))
            {
                continue;
            }

            CreateInvisibleNavBlocker($"P3_ClawCol_{i}", geomParent, new Vector3(cp.x, 1.15f, cp.z), new Vector3(2.2f, 2.3f, 1.15f));
            CreateInvisibleBlocker($"P3_ClawClip_{i}", geomParent, new Vector3(cp.x, 4.35f, cp.z), new Vector3(2.2f, 4.1f, 1.15f));
            for (int twin = -1; twin <= 1; twin += 2)
            {
                float tx = cp.x + twin * 0.54f;
                Material bodyMat = m.ArcadeMarqueeColors[(i + (twin > 0 ? 1 : 0)) % m.ArcadeMarqueeColors.Length];
                CreateVisualBox($"P3_ClawBase_{i}_{twin}", propsParent, new Vector3(tx, 0.45f, cp.z), new Vector3(0.98f, 0.90f, 1.02f), bodyMat);
                CreateVisualBox($"P3_ClawGlass_{i}_{twin}", propsParent, new Vector3(tx, 1.40f, cp.z), new Vector3(0.92f, 1.00f, 0.96f), palette.RailingGlass);
                CreateVisualBox($"P3_ClawTop_{i}_{twin}", propsParent, new Vector3(tx, 2.02f, cp.z), new Vector3(1.02f, 0.24f, 1.06f), bodyMat);
                for (int pl = 0; pl < 4; pl++)
                {
                    float px = tx + ((pl % 2) == 0 ? -0.22f : 0.22f);
                    float pz = cp.z + (pl < 2 ? -0.20f : 0.20f);
                    CreateVisualFoliagePuff($"P3_ClawPlush_{i}_{twin}_{pl}", propsParent, new Vector3(px, 1.06f, pz), new Vector3(0.28f, 0.26f, 0.28f), m.BallPitColors[(i + pl) % m.BallPitColors.Length]);
                }
                stats.ArcadeSpecialtyMachines++;
            }
        }

        // Air-Hockey Tables tucked into open bay pockets (clear of inner banks)
        Vector3[] airHockeyPos =
        {
            new Vector3(-76.0f, 0f, -19.8f),
            new Vector3(-54.0f, 0f, -19.8f),
            new Vector3(-65.0f, 0f, -20.5f),
            new Vector3(-65.0f, 0f, -68.0f),
        };
        for (int i = 0; i < airHockeyPos.Length; i++)
        {
            Vector3 ap = airHockeyPos[i];
            if (!IsPass3SpotClear(ap.x, ap.z, 0, 2.2f, 2.6f))
            {
                continue;
            }

            CreateInvisibleNavBlocker($"P3_AirHockeyCol_{i}", geomParent, new Vector3(ap.x, 0.48f, ap.z), new Vector3(2.4f, 0.96f, 1.35f));
            CreateVisualBox($"P3_AirHockeyBase_{i}", propsParent, new Vector3(ap.x, 0.36f, ap.z), new Vector3(2.15f, 0.72f, 1.15f), m.ArcadeBodyColors[i % m.ArcadeBodyColors.Length]);
            CreateVisualBox($"P3_AirHockeyDeck_{i}", propsParent, new Vector3(ap.x, 0.80f, ap.z), new Vector3(2.35f, 0.16f, 1.32f), m.AirHockeyDeck);
            CreateVisualBox($"P3_AirHockeyLine_{i}", propsParent, new Vector3(ap.x, 0.89f, ap.z), new Vector3(0.08f, 0.02f, 1.24f), m.ButtonRed);
            CreateVisualBox($"P3_AirHockeyArch_{i}", propsParent, new Vector3(ap.x, 1.56f, ap.z), new Vector3(0.24f, 0.36f, 1.44f), m.ArcadeMarqueeColors[i % m.ArcadeMarqueeColors.Length]);
            CreateVisualBox($"P3_AirHockeyPostA_{i}", propsParent, new Vector3(ap.x, 1.18f, ap.z - 0.66f), new Vector3(0.14f, 0.68f, 0.12f), palette.BrushedSteel);
            CreateVisualBox($"P3_AirHockeyPostB_{i}", propsParent, new Vector3(ap.x, 1.18f, ap.z + 0.66f), new Vector3(0.14f, 0.68f, 0.12f), palette.BrushedSteel);
            stats.ArcadeSpecialtyMachines++;
        }

        // Upper Catwalk Arcade Cabinets + Prize Redemption Counter (Y=7.0, along West/East walkways)
        PlaceArcadeWallRowAlongZ(geomParent, propsParent, "UF_WestCatwalk", -62.0f, -30.0f, -94.85f, 90f, ref cabSeed, m, palette, ref stats, EvadeMallLayout.UpperFloorY);
        PlaceArcadeWallRowAlongZ(geomParent, propsParent, "UF_EastCatwalk", -62.0f, -30.0f, -35.15f, -90f, ref cabSeed, m, palette, ref stats, EvadeMallLayout.UpperFloorY);

        // Hanging Double-Sided Neon Arcade Banners with Visible Steel Suspension Rods
        AddSuspendedDoubleSidedSign(propsParent, signParent, "P3_ArcadeSign_Center", "ARCADE", new Vector3(-65f, 10.6f, -26f), 14.8f, 0f, 6.2f, 1.05f, palette.PlayDeckMagenta, palette.SignBackingDark, palette.DarkTrim, signFont);
        AddSuspendedDoubleSidedSign(propsParent, signParent, "P3_ArcadeSign_East", "HIGH SCORES", new Vector3(-48f, 5.2f, -46f), 7.0f, 90f, 5.6f, 0.95f, palette.PlayDeckCyan, palette.SignBackingDark, palette.DarkTrim, signFont);
    }

    private static void PlaceArcadeWallRowAlongX(
        Transform geomParent,
        Transform propsParent,
        string tag,
        float minX,
        float maxX,
        float wallZ,
        float facingYaw,
        ref int cabSeed,
        LeisureAutoMaterials m,
        MallPalette palette,
        ref Pass3PlacementStats stats,
        float floorY = 0f)
    {
        float span = maxX - minX;
        int count = Mathf.FloorToInt(span / 0.98f);
        if (count <= 0)
        {
            return;
        }

        float cx = (minX + maxX) * 0.5f;
        CreateInvisibleNavBlocker($"P3_ArcWallCol_{tag}", geomParent, new Vector3(cx, floorY + 1.05f, wallZ), new Vector3(span, 2.1f, 1.15f));
        CreateInvisibleBlocker($"P3_ArcWallClip_{tag}", geomParent, new Vector3(cx, floorY + 4.25f, wallZ), new Vector3(span, 4.3f, 1.15f));

        float step = span / count;
        for (int i = 0; i < count; i++)
        {
            float px = minX + (i + 0.5f) * step;
            BuildUprightArcadeCabinet(propsParent, $"P3_ArcWall_{tag}_{i}", new Vector3(px, floorY, wallZ), facingYaw, cabSeed++, m, palette);
            stats.ArcadeUprightCabinets++;
        }
    }

    private static void PlaceArcadeWallRowAlongZ(
        Transform geomParent,
        Transform propsParent,
        string tag,
        float minZ,
        float maxZ,
        float wallX,
        float facingYaw,
        ref int cabSeed,
        LeisureAutoMaterials m,
        MallPalette palette,
        ref Pass3PlacementStats stats,
        float floorY = 0f)
    {
        float span = maxZ - minZ;
        int count = Mathf.FloorToInt(span / 0.98f);
        if (count <= 0)
        {
            return;
        }

        float cz = (minZ + maxZ) * 0.5f;
        CreateInvisibleNavBlocker($"P3_ArcWallCol_{tag}", geomParent, new Vector3(wallX, floorY + 1.05f, cz), new Vector3(1.15f, 2.1f, span));
        CreateInvisibleBlocker($"P3_ArcWallClip_{tag}", geomParent, new Vector3(wallX, floorY + 4.25f, cz), new Vector3(1.15f, 4.3f, span));

        float step = span / count;
        for (int i = 0; i < count; i++)
        {
            float pz = minZ + (i + 0.5f) * step;
            BuildUprightArcadeCabinet(propsParent, $"P3_ArcWall_{tag}_{i}", new Vector3(wallX, floorY, pz), facingYaw, cabSeed++, m, palette);
            stats.ArcadeUprightCabinets++;
        }
    }

    private static void BuildUprightArcadeCabinet(
        Transform parent,
        string name,
        Vector3 basePos,
        float facingYaw,
        int seed,
        LeisureAutoMaterials m,
        MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, facingYaw, 0f);
        Material bodyMat = m.ArcadeBodyColors[seed % m.ArcadeBodyColors.Length];
        Material marqueeMat = m.ArcadeMarqueeColors[seed % m.ArcadeMarqueeColors.Length];

        // Main lower/rear upright cabinet body (0.86m W x 2.02m H x 0.92m D)
        CreateVisualRotatedBox(name + "_Body", parent, basePos + rot * new Vector3(0f, 1.01f, -0.06f), new Vector3(0.84f, 2.02f, 0.88f), rot, bodyMat);
        // Protruding backlit marquee hood at top
        CreateVisualRotatedBox(name + "_Marq", parent, basePos + rot * new Vector3(0f, 1.90f, 0.36f), new Vector3(0.82f, 0.28f, 0.26f), rot, marqueeMat);
        // Angled glowing CRT game screen (tilted 18 deg upward facing player)
        Quaternion screenRot = rot * Quaternion.Euler(-18f, 0f, 0f);
        CreateVisualRotatedBox(name + "_Bezel", parent, basePos + rot * new Vector3(0f, 1.44f, 0.36f), new Vector3(0.78f, 0.62f, 0.08f), screenRot, palette.DarkTrim);
        CreateVisualRotatedBox(name + "_Screen", parent, basePos + rot * new Vector3(0f, 1.44f, 0.40f), new Vector3(0.66f, 0.50f, 0.05f), screenRot, m.ArcadeScreenGlow);
        // Protruding slanted joystick control deck + twin joysticks/buttons
        CreateVisualRotatedBox(name + "_Deck", parent, basePos + rot * new Vector3(0f, 0.98f, 0.48f), new Vector3(0.84f, 0.14f, 0.36f), rot * Quaternion.Euler(10f, 0f, 0f), palette.BrushedSteel);
        CreateVisualRotatedBox(name + "_JoyA", parent, basePos + rot * new Vector3(-0.22f, 1.11f, 0.52f), new Vector3(0.08f, 0.14f, 0.08f), rot, m.ButtonRed);
        CreateVisualRotatedBox(name + "_JoyB", parent, basePos + rot * new Vector3(0.22f, 1.11f, 0.52f), new Vector3(0.08f, 0.14f, 0.08f), rot, m.ButtonBlue);
        // Coin door plate on lower front
        CreateVisualRotatedBox(name + "_Coin", parent, basePos + rot * new Vector3(0f, 0.52f, 0.40f), new Vector3(0.36f, 0.42f, 0.06f), rot, palette.DarkTrim);
    }

    // =========================================================================
    // 3. KIDS PLAY ZONE (Slides, Tubes, Ball Pits, Climbing Nets, Soft Padding)
    //    Strictly keeps ALL 6 KidsPlayStructureRamps + ExpRamps walkable!
    // =========================================================================
    private static void BuildKidsPlayContentPass(
        Transform geomParent,
        Transform propsParent,
        MallPalette palette,
        LeisureAutoMaterials m,
        ref Pass3PlacementStats stats)
    {
        // A. Softer Colorful Interlocking EVA Foam Padding Mats across Ground Arena & L2/L3 Balconies
        // Ground arena (X: -196..-132, Z: -146..-34)
        for (int ix = 0; ix < 16; ix++)
        {
            for (int iz = 0; iz < 28; iz++)
            {
                float mx = -194f + ix * 4.0f;
                float mz = -144f + iz * 4.0f;
                Material mat = m.FoamPastels[(ix + iz * 2) % m.FoamPastels.Length];
                CreateVisualBox($"P3_KidsMat_GF_{ix}_{iz}", propsParent, new Vector3(mx, 0.022f, mz), new Vector3(3.84f, 0.022f, 3.84f), mat);
                stats.KidsFoamMats++;
            }
        }

        // L2 & L3 North/South Play Balcony Foam Carpeting (avoiding the open void [-180..-148] x [-112..-68])
        float[] upperKidsFloors = { EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        for (int uf = 0; uf < upperKidsFloors.Length; uf++)
        {
            float fy = upperKidsFloors[uf];
            for (int ix = 0; ix < 16; ix++)
            {
                for (int iz = 0; iz < 28; iz++)
                {
                    float mx = -194f + ix * 4.0f;
                    float mz = -144f + iz * 4.0f;
                    if (mx > -182f && mx < -146f && mz > -114f && mz < -66f)
                    {
                        continue; // Open central 3-story skylight void
                    }

                    Material mat = m.FoamPastels[(ix + iz + uf * 2) % m.FoamPastels.Length];
                    CreateVisualBox($"P3_KidsMat_F{uf + 1}_{ix}_{iz}", propsParent, new Vector3(mx, fy + 0.022f, mz), new Vector3(3.84f, 0.022f, 3.84f), mat);
                    stats.KidsFoamMats++;
                }
            }
        }

        // B. 6 Sweeping Slides (4 Ground-tier from Mid Deck 3.5->0m + 2 Upper-tier from Skybridge 10.5->7.0m)
        //    Positioned cleanly at the diagonal corners — zero overlap with N/S/E/W walkable ramps!
        BuildPlaygroundSlide(geomParent, propsParent, "P3_KidsSlide_NE", new Vector3(-158.0f, 3.5f, -83.5f), new Vector3(-151.0f, 0.0f, -77.5f), false, m.SlideYellow, m.SlideSky, ref stats);
        BuildPlaygroundSlide(geomParent, propsParent, "P3_KidsSlide_NW", new Vector3(-170.0f, 3.5f, -83.5f), new Vector3(-177.0f, 0.0f, -77.5f), true, m.SlideCoral, m.SlideYellow, ref stats);
        BuildPlaygroundSlide(geomParent, propsParent, "P3_KidsSlide_SE", new Vector3(-158.0f, 3.5f, -96.5f), new Vector3(-151.0f, 0.0f, -102.5f), false, m.SlideLime, m.SlideCoral, ref stats);
        BuildPlaygroundSlide(geomParent, propsParent, "P3_KidsSlide_SW", new Vector3(-170.0f, 3.5f, -96.5f), new Vector3(-177.0f, 0.0f, -102.5f), true, m.SlideSky, m.SlideYellow, ref stats);
        // Upper Skybridge (10.5m) -> L2 balcony edge (7.0m) diagonal tubular slides
        BuildPlaygroundSlide(geomParent, propsParent, "P3_KidsSlide_UpperNE", new Vector3(-158.5f, 10.5f, -86.2f), new Vector3(-151.5f, 7.0f, -70.5f), true, m.SlideCoral, m.TubeClearRing, ref stats, addFloorCollider: false);
        BuildPlaygroundSlide(geomParent, propsParent, "P3_KidsSlide_UpperSE", new Vector3(-158.5f, 10.5f, -93.8f), new Vector3(-151.5f, 7.0f, -109.5f), true, m.SlideYellow, m.TubeClearRing, ref stats, addFloorCollider: false);

        // C. 14 Segmented Colorful Crawl Tubes (4 overhead tower links + 10 ground/balcony caterpillar tunnels)
        BuildSegmentedCrawlTube(propsParent, "P3_KidsOverTube_N1", new Vector3(-170.5f, 5.8f, -83.5f), new Vector3(-157.5f, 5.8f, -83.5f), 1.30f, m.SlideYellow, m.TubeClearRing, ref stats);
        BuildSegmentedCrawlTube(propsParent, "P3_KidsOverTube_S1", new Vector3(-170.5f, 5.8f, -96.5f), new Vector3(-157.5f, 5.8f, -96.5f), 1.30f, m.SlideSky, m.TubeClearRing, ref stats);
        BuildSegmentedCrawlTube(propsParent, "P3_KidsOverTube_N2", new Vector3(-170.5f, 12.8f, -83.5f), new Vector3(-157.5f, 12.8f, -83.5f), 1.30f, m.SlideCoral, m.TubeClearRing, ref stats);
        BuildSegmentedCrawlTube(propsParent, "P3_KidsOverTube_S2", new Vector3(-170.5f, 12.8f, -96.5f), new Vector3(-157.5f, 12.8f, -96.5f), 1.30f, m.SlideLime, m.TubeClearRing, ref stats);

        // D. 10 Multi-Color Ball Pits (4 large Ground pits framing the central play tower + 6 balcony pits)
        BuildBallPit(geomParent, propsParent, "P3_KidsBallPit_GF_NE", new Vector3(-153.5f, 0f, -72.0f), 6.2f, 4.6f, m.SlideCoral, m.SlideYellow, m.BallPitColors, ref stats);
        BuildBallPit(geomParent, propsParent, "P3_KidsBallPit_GF_NW", new Vector3(-174.5f, 0f, -72.0f), 6.2f, 4.6f, m.SlideSky, m.SlideLime, m.BallPitColors, ref stats);
        BuildBallPit(geomParent, propsParent, "P3_KidsBallPit_GF_SE", new Vector3(-153.5f, 0f, -108.0f), 6.2f, 4.6f, m.SlideYellow, m.SlideSky, m.BallPitColors, ref stats);
        BuildBallPit(geomParent, propsParent, "P3_KidsBallPit_GF_SW", new Vector3(-174.5f, 0f, -108.0f), 6.2f, 4.6f, m.SlideLime, m.SlideCoral, m.BallPitColors, ref stats);

        // E. 8 Vertical Diagonal Climbing-Net Panels framing the open tower bays (never blocking ramps at Z=-90 or X=-164!)
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_NW_L1", new Vector3(-168.5f, 5.2f, -83.5f), 3.6f, 3.2f, 0f, m.RopeNetOrange, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_NE_L1", new Vector3(-159.5f, 5.2f, -83.5f), 3.6f, 3.2f, 0f, m.RopeNetTeal, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_SW_L1", new Vector3(-168.5f, 5.2f, -96.5f), 3.6f, 3.2f, 0f, m.RopeNetTeal, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_SE_L1", new Vector3(-159.5f, 5.2f, -96.5f), 3.6f, 3.2f, 0f, m.RopeNetOrange, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_W_L2", new Vector3(-170.5f, 8.8f, -86.0f), 3.6f, 3.2f, 90f, m.RopeNetOrange, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_E_L2", new Vector3(-157.5f, 8.8f, -86.0f), 3.6f, 3.2f, 90f, m.RopeNetTeal, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_W_L2S", new Vector3(-170.5f, 8.8f, -94.0f), 3.6f, 3.2f, 90f, m.RopeNetTeal, palette.DarkTrim, ref stats);
        BuildClimbingNetPanel(propsParent, "P3_KidsNet_E_L2S", new Vector3(-157.5f, 8.8f, -94.0f), 3.6f, 3.2f, 90f, m.RopeNetOrange, palette.DarkTrim, ref stats);

        // F. Systematic Soft-Play Grid across North (Z: -62..-36) & South (Z: -144..-118) balconies on ALL 3 floors
        float[] allFloors = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        float[] gridXs = { -190f, -178f, -164f, -150f, -138f };
        float[] gridZs = { -39f, -59f, -121f, -141f };

        for (int f = 0; f < allFloors.Length; f++)
        {
            float fy = allFloors[f];

            // 2 Balcony toddler ball pits per floor (total +6 = 10 ball pits)
            Vector3 pitN = new Vector3(-148f, fy, -48f);
            if (IsPass3SpotClear(pitN.x, pitN.z, f, 2.4f, 3.0f))
            {
                BuildBallPit(geomParent, propsParent, $"P3_KidsBallPit_BalcN_F{f}", pitN, 4.8f, 3.8f, m.SlideSky, m.SlideYellow, m.BallPitColors, ref stats);
            }

            Vector3 pitS = new Vector3(-148f, fy, -132f);
            if (IsPass3SpotClear(pitS.x, pitS.z, f, 2.4f, 3.0f))
            {
                BuildBallPit(geomParent, propsParent, $"P3_KidsBallPit_BalcS_F{f}", pitS, 4.8f, 3.8f, m.SlideCoral, m.SlideLime, m.BallPitColors, ref stats);
            }

            // Systematic soft-play clusters (caterpillar crawl tunnels, A-frame climbing nets, soft foam pyramids, parent benches)
            int clusterIdx = 0;
            for (int ix = 0; ix < gridXs.Length; ix++)
            {
                for (int iz = 0; iz < gridZs.Length; iz++)
                {
                    float gx = gridXs[ix];
                    float gz = gridZs[iz];

                    // Keep ExpRamps (-184..-166 at Z=-52 and Z=-128) & North/South doorways at (-164,-30), (-128,-46/-72/-96/-127) clear
                    if (gx >= -187f && gx <= -163f && (Mathf.Abs(gz - (-52f)) < 6.5f || Mathf.Abs(gz - (-128f)) < 6.5f))
                    {
                        continue;
                    }

                    if (Mathf.Abs(gx - (-164f)) < 6.5f && gz > -44f)
                    {
                        continue; // Keep WestCourt->KidsPlay doorway wide open
                    }

                    if (gx > -142f && (Mathf.Abs(gz - (-46f)) < 6.0f || Mathf.Abs(gz - (-127f)) < 6.0f))
                    {
                        continue; // Keep East ring/bowling portals clear
                    }

                    if (Mathf.Abs(gx - (-148f)) < 4.5f && (Mathf.Abs(gz - (-48f)) < 4.5f || Mathf.Abs(gz - (-132f)) < 4.5f))
                    {
                        continue; // Keep balcony ball pits clear
                    }

                    if (!IsPass3SpotClear(gx, gz, f, 2.4f, 2.8f))
                    {
                        continue;
                    }

                    int kind = (ix + iz + f) % 4;
                    string cName = $"P3_KidsSoft_F{f}_{clusterIdx++}";
                    if (kind == 0)
                    {
                        // Ground-level colorful caterpillar crawl tunnel
                        CreateInvisibleNavBlocker(cName + "_Col", geomParent, new Vector3(gx, fy + 0.72f, gz), new Vector3(3.4f, 1.44f, 1.6f));
                        BuildSegmentedCrawlTube(propsParent, cName + "_Tube", new Vector3(gx - 1.6f, fy + 0.75f, gz), new Vector3(gx + 1.6f, fy + 0.75f, gz), 1.38f, m.FoamPastels[(ix + f) % m.FoamPastels.Length], m.SlideYellow, ref stats);
                        CreateVisualBox(cName + "_CradleA", propsParent, new Vector3(gx - 1.1f, fy + 0.22f, gz), new Vector3(0.45f, 0.44f, 1.55f), m.SlideSky);
                        CreateVisualBox(cName + "_CradleB", propsParent, new Vector3(gx + 1.1f, fy + 0.22f, gz), new Vector3(0.45f, 0.44f, 1.55f), m.SlideSky);
                        stats.KidsSoftPlayClusters++;
                    }
                    else if (kind == 1)
                    {
                        // Freestanding A-frame rope climbing net + foam crash mat (snug 1:1 collider)
                        CreateInvisibleNavBlocker(cName + "_Col", geomParent, new Vector3(gx, fy + 0.96f, gz), new Vector3(2.65f, 1.92f, 0.50f));
                        CreateVisualBox(cName + "_Mat", propsParent, new Vector3(gx, fy + 0.08f, gz), new Vector3(3.2f, 0.16f, 2.2f), m.FoamPastels[(iz + f) % m.FoamPastels.Length]);
                        BuildClimbingNetPanel(propsParent, cName + "_Net", new Vector3(gx, fy + 1.05f, gz), 2.5f, 1.85f, 0f, (f % 2 == 0) ? m.RopeNetOrange : m.RopeNetTeal, m.SlideYellow, ref stats);
                        stats.KidsSoftPlayClusters++;
                    }
                    else if (kind == 2)
                    {
                        // Stepped soft-play foam pyramid + vinyl rollers (snug 1:1 collider)
                        CreateInvisibleNavBlocker(cName + "_Col", geomParent, new Vector3(gx, fy + 0.62f, gz), new Vector3(2.95f, 1.24f, 1.82f));
                        CreateVisualBox(cName + "_Step1", propsParent, new Vector3(gx - 0.9f, fy + 0.24f, gz), new Vector3(1.1f, 0.48f, 1.8f), m.FoamPastels[0]);
                        CreateVisualBox(cName + "_Step2", propsParent, new Vector3(gx, fy + 0.48f, gz), new Vector3(1.1f, 0.96f, 1.8f), m.FoamPastels[2]);
                        CreateVisualBox(cName + "_Step3", propsParent, new Vector3(gx + 0.9f, fy + 0.34f, gz), new Vector3(1.1f, 0.68f, 1.8f), m.FoamPastels[3]);
                        CreateVisualRotatedCylinder(cName + "_Roller", propsParent, new Vector3(gx, fy + 1.16f, gz), new Vector3(0.46f, 0.86f, 0.46f), Quaternion.Euler(90f, 0f, 0f), m.SlideLime);
                        stats.KidsSoftPlayClusters++;
                    }
                    else
                    {
                        // Parent seating bench + mushroom stools (snug 1:1 collider covering bench + stools)
                        CreateInvisibleNavBlocker(cName + "_Col", geomParent, new Vector3(gx, fy + 0.32f, gz + 0.32f), new Vector3(2.82f, 0.64f, 1.48f));
                        CreateVisualBox(cName + "_Bench", propsParent, new Vector3(gx, fy + 0.24f, gz), new Vector3(2.8f, 0.48f, 0.78f), m.SlideSky);
                        CreateVisualBox(cName + "_Cush", propsParent, new Vector3(gx, fy + 0.52f, gz), new Vector3(2.72f, 0.14f, 0.74f), m.FoamPastels[2]);
                        CreateVisualCylinder(cName + "_StoolA", propsParent, new Vector3(gx - 1.0f, fy + 0.22f, gz + 0.85f), new Vector3(0.46f, 0.22f, 0.46f), m.SlideCoral);
                        CreateVisualCylinder(cName + "_StoolB", propsParent, new Vector3(gx + 1.0f, fy + 0.22f, gz + 0.85f), new Vector3(0.46f, 0.22f, 0.46f), m.SlideLime);
                        stats.KidsSoftPlayClusters++;
                    }
                }
            }

            // G. Dedicated visible soft-play sub-clusters across the former KidsPlayBalconyBlocks footprints (-147,-41 & -147,-139)
            //    Each visible foam castle/arch has its own snug 1:1 collider (replacing the removed 10x1.1x6 ghost blockers!)
            Vector3[] balconySoftSpots =
            {
                new Vector3(-144.2f, fy, -41.0f),
                new Vector3(-144.2f, fy, -139.0f),
                new Vector3(-156.5f, fy, -48.0f),
                new Vector3(-156.5f, fy, -132.0f),
            };
            for (int bs = 0; bs < balconySoftSpots.Length; bs++)
            {
                Vector3 bp = balconySoftSpots[bs];
                if (!IsPass3SpotClear(bp.x, bp.z, f, 2.2f, 2.6f))
                {
                    continue;
                }

                string bTag = $"P3_KidsBalcCastle_F{f}_{bs}";
                CreateInvisibleNavBlocker(bTag + "_Col", geomParent, bp + new Vector3(0f, 0.68f, 0f), new Vector3(3.6f, 1.36f, 2.4f));
                CreateVisualBox(bTag + "_BaseMat", propsParent, bp + new Vector3(0f, 0.14f, 0f), new Vector3(3.6f, 0.28f, 2.4f), m.FoamPastels[(bs + f) % m.FoamPastels.Length]);
                CreateVisualBox(bTag + "_BlockL", propsParent, bp + new Vector3(-1.15f, 0.68f, 0f), new Vector3(1.1f, 1.08f, 2.1f), m.SlideYellow);
                CreateVisualBox(bTag + "_BlockR", propsParent, bp + new Vector3(1.15f, 0.56f, 0f), new Vector3(1.1f, 0.84f, 2.1f), m.SlideCoral);
                CreateVisualBox(bTag + "_Bridge", propsParent, bp + new Vector3(0f, 1.16f, 0f), new Vector3(2.8f, 0.24f, 1.4f), m.SlideSky);
                CreateVisualRotatedCylinder(bTag + "_Roll", propsParent, bp + new Vector3(0f, 0.56f, 0f), new Vector3(0.54f, 0.96f, 0.54f), Quaternion.Euler(90f, 0f, 0f), m.SlideLime);
                stats.KidsSoftPlayClusters++;
            }
        }

        // H. Ground-Floor Soft-Play Clusters Framing the Central Play Tower (fills empty foreground/sides in Shot 18!)
        Vector3[] towerSideClusters =
        {
            new Vector3(-145.5f, 0f, -79.5f),
            new Vector3(-145.5f, 0f, -100.5f),
            new Vector3(-182.5f, 0f, -79.5f),
            new Vector3(-182.5f, 0f, -100.5f),
            new Vector3(-135.5f, 0f, -83.5f),
            new Vector3(-135.5f, 0f, -96.5f),
        };
        for (int tc = 0; tc < towerSideClusters.Length; tc++)
        {
            Vector3 tp = towerSideClusters[tc];
            if (!IsPass3SpotClear(tp.x, tp.z, 0, 2.2f, 2.8f))
            {
                continue;
            }

            string tTag = $"P3_KidsTowerSoft_{tc}";
            if (tc % 2 == 0)
            {
                // Stepped foam climbing wedge & arch
                CreateInvisibleNavBlocker(tTag + "_Col", geomParent, tp + new Vector3(0f, 0.62f, 0f), new Vector3(3.2f, 1.24f, 2.0f));
                CreateVisualBox(tTag + "_Pad", propsParent, tp + new Vector3(0f, 0.14f, 0f), new Vector3(3.2f, 0.28f, 2.0f), m.FoamPastels[tc % m.FoamPastels.Length]);
                CreateVisualBox(tTag + "_PillarA", propsParent, tp + new Vector3(-1.05f, 0.62f, 0f), new Vector3(0.92f, 0.96f, 1.75f), m.SlideYellow);
                CreateVisualBox(tTag + "_PillarB", propsParent, tp + new Vector3(1.05f, 0.52f, 0f), new Vector3(0.92f, 0.76f, 1.75f), m.SlideCoral);
                CreateVisualBox(tTag + "_ArchTop", propsParent, tp + new Vector3(0f, 1.10f, 0f), new Vector3(2.90f, 0.24f, 1.45f), m.SlideSky);
            }
            else
            {
                // Soft caterpillar tunnel + foam balance cubes
                CreateInvisibleNavBlocker(tTag + "_Col", geomParent, tp + new Vector3(0f, 0.68f, 0f), new Vector3(3.2f, 1.36f, 1.55f));
                BuildSegmentedCrawlTube(propsParent, tTag + "_Tube", tp + new Vector3(-1.45f, 0.70f, 0f), tp + new Vector3(1.45f, 0.70f, 0f), 1.32f, m.SlideLime, m.SlideYellow, ref stats);
                CreateVisualBox(tTag + "_CradleL", propsParent, tp + new Vector3(-1.0f, 0.22f, 0f), new Vector3(0.45f, 0.44f, 1.50f), m.SlideCoral);
                CreateVisualBox(tTag + "_CradleR", propsParent, tp + new Vector3(1.0f, 0.22f, 0f), new Vector3(0.45f, 0.44f, 1.50f), m.SlideCoral);
            }

            stats.KidsSoftPlayClusters++;
        }
    }

    private static void BuildPlaygroundSlide(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 topPos,
        Vector3 bottomPos,
        bool tubular,
        Material mainMat,
        Material trimMat,
        ref Pass3PlacementStats stats,
        bool addFloorCollider = true)
    {
        Vector3 delta = bottomPos - topPos;
        float length = delta.magnitude;
        Vector3 mid = (topPos + bottomPos) * 0.5f;
        Quaternion lookRot = Quaternion.LookRotation(delta.normalized, Vector3.up);

        if (tubular)
        {
            int segs = 6;
            for (int s = 0; s < segs; s++)
            {
                float t = (s + 0.5f) / segs;
                Vector3 p = Vector3.Lerp(topPos, bottomPos, t) + new Vector3(0f, 0.55f, 0f);
                Quaternion cylRot = lookRot * Quaternion.Euler(90f, 0f, 0f);
                Material segMat = (s % 2 == 0) ? mainMat : trimMat;
                CreateVisualRotatedCylinder($"{name}_Tube_{s}", propsParent, p, new Vector3(1.18f, (length / segs) * 0.54f, 1.18f), cylRot, segMat);
            }
        }
        else
        {
            // Open wavy chute + twin safety side rails + landing mat
            CreateVisualRotatedBox(name + "_Bed", propsParent, mid + new Vector3(0f, 0.26f, 0f), new Vector3(1.25f, 0.16f, length), lookRot, mainMat);
            Vector3 right = lookRot * Vector3.right;
            CreateVisualRotatedBox(name + "_RailL", propsParent, mid + new Vector3(0f, 0.56f, 0f) - right * 0.62f, new Vector3(0.16f, 0.52f, length), lookRot, trimMat);
            CreateVisualRotatedBox(name + "_RailR", propsParent, mid + new Vector3(0f, 0.56f, 0f) + right * 0.62f, new Vector3(0.16f, 0.52f, length), lookRot, trimMat);
        }

        // Support post under mid-slide + padded landing mat at bottom
        CreateVisualCylinder(name + "_Support", propsParent, new Vector3(mid.x, bottomPos.y + (mid.y - bottomPos.y) * 0.5f, mid.z), new Vector3(0.26f, (mid.y - bottomPos.y) * 0.5f, 0.26f), trimMat);
        CreateVisualBox(name + "_RunoutMat", propsParent, new Vector3(bottomPos.x, bottomPos.y + 0.06f, bottomPos.z), new Vector3(2.0f, 0.12f, 2.0f), trimMat);

        if (addFloorCollider)
        {
            CreateInvisibleNavBlocker(name + "_Col", geomParent, new Vector3(mid.x, bottomPos.y + 1.1f, mid.z), new Vector3(1.5f, 2.2f, 1.5f));
        }

        stats.KidsSlides++;
    }

    private static void BuildSegmentedCrawlTube(
        Transform propsParent,
        string name,
        Vector3 start,
        Vector3 end,
        float diameter,
        Material mainMat,
        Material ringMat,
        ref Pass3PlacementStats stats)
    {
        Vector3 delta = end - start;
        float len = delta.magnitude;
        int segs = Mathf.Max(4, Mathf.RoundToInt(len / 1.15f));
        Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
        float segHalfLen = (len / segs) * 0.48f;

        for (int s = 0; s < segs; s++)
        {
            float t = (s + 0.5f) / segs;
            Vector3 p = Vector3.Lerp(start, end, t);
            Material mat = (s % 2 == 0) ? mainMat : ringMat;
            float d = (s % 2 == 0) ? diameter : diameter + 0.10f;
            CreateVisualRotatedCylinder($"{name}_Seg_{s}", propsParent, p, new Vector3(d, segHalfLen, d), rot, mat);
        }

        stats.KidsCrawlTubes++;
    }

    private static void BuildBallPit(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerFloor,
        float sizeX,
        float sizeZ,
        Material wallMat,
        Material trimMat,
        Material[] ballColors,
        ref Pass3PlacementStats stats)
    {
        const float wallH = 0.72f;
        const float wallT = 0.36f;

        // 1 clean collider for the whole pit
        CreateInvisibleNavBlocker(name + "_Col", geomParent, centerFloor + new Vector3(0f, wallH * 0.5f, 0f), new Vector3(sizeX, wallH, sizeZ));

        // 4 padded foam border walls + bright top lip
        CreateVisualBox(name + "_WallN", propsParent, centerFloor + new Vector3(0f, wallH * 0.5f, sizeZ * 0.5f - wallT * 0.5f), new Vector3(sizeX, wallH, wallT), wallMat);
        CreateVisualBox(name + "_WallS", propsParent, centerFloor + new Vector3(0f, wallH * 0.5f, -sizeZ * 0.5f + wallT * 0.5f), new Vector3(sizeX, wallH, wallT), wallMat);
        CreateVisualBox(name + "_WallW", propsParent, centerFloor + new Vector3(-sizeX * 0.5f + wallT * 0.5f, wallH * 0.5f, 0f), new Vector3(wallT, wallH, sizeZ - wallT * 2f), trimMat);
        CreateVisualBox(name + "_WallE", propsParent, centerFloor + new Vector3(sizeX * 0.5f - wallT * 0.5f, wallH * 0.5f, 0f), new Vector3(wallT, wallH, sizeZ - wallT * 2f), trimMat);

        // Dense colorful low-poly spheres filling the pit (using 80-tri foliage puff mesh!)
        int cols = Mathf.Max(5, Mathf.FloorToInt((sizeX - 0.8f) / 0.62f));
        int rows = Mathf.Max(4, Mathf.FloorToInt((sizeZ - 0.8f) / 0.62f));
        float innerW = sizeX - 0.95f;
        float innerD = sizeZ - 0.95f;

        for (int ix = 0; ix < cols; ix++)
        {
            for (int iz = 0; iz < rows; iz++)
            {
                float bx = centerFloor.x - innerW * 0.5f + (ix + 0.5f) * (innerW / cols);
                float bz = centerFloor.z - innerD * 0.5f + (iz + 0.5f) * (innerD / rows);
                float jitterY = ((ix * 7 + iz * 13) % 3) * 0.08f;
                Material bMat = ballColors[(ix * 3 + iz * 5) % ballColors.Length];
                CreateVisualFoliagePuff($"{name}_Ball_{ix}_{iz}", propsParent, new Vector3(bx, centerFloor.y + 0.44f + jitterY, bz), new Vector3(0.46f, 0.44f, 0.46f), bMat);
                stats.KidsBallPitSpheres++;
            }
        }

        stats.KidsBallPits++;
    }

    private static void BuildClimbingNetPanel(
        Transform propsParent,
        string name,
        Vector3 center,
        float width,
        float height,
        float yawDegrees,
        Material ropeMat,
        Material frameMat,
        ref Pass3PlacementStats stats)
    {
        Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
        // Outer steel frame posts & top/bottom bars
        CreateVisualRotatedBox(name + "_PostL", propsParent, center + rot * new Vector3(-width * 0.5f, 0f, 0f), new Vector3(0.14f, height, 0.14f), rot, frameMat);
        CreateVisualRotatedBox(name + "_PostR", propsParent, center + rot * new Vector3(width * 0.5f, 0f, 0f), new Vector3(0.14f, height, 0.14f), rot, frameMat);
        CreateVisualRotatedBox(name + "_Top", propsParent, center + rot * new Vector3(0f, height * 0.5f, 0f), new Vector3(width + 0.14f, 0.14f, 0.14f), rot, frameMat);
        CreateVisualRotatedBox(name + "_Bot", propsParent, center + rot * new Vector3(0f, -height * 0.5f, 0f), new Vector3(width + 0.14f, 0.14f, 0.14f), rot, frameMat);

        // Crisscross diagonal rope-net bars
        float diagLen = Mathf.Sqrt((width * 0.55f) * (width * 0.55f) + height * height);
        int strands = 4;
        for (int i = 0; i < strands; i++)
        {
            float offset = Mathf.Lerp(-width * 0.34f, width * 0.34f, i / (float)(strands - 1));
            CreateVisualRotatedBox($"{name}_DiagA_{i}", propsParent, center + rot * new Vector3(offset, 0f, 0f), new Vector3(0.07f, diagLen * 0.82f, 0.07f), rot * Quaternion.Euler(0f, 0f, 32f), ropeMat);
            CreateVisualRotatedBox($"{name}_DiagB_{i}", propsParent, center + rot * new Vector3(offset, 0f, 0f), new Vector3(0.07f, diagLen * 0.82f, 0.07f), rot * Quaternion.Euler(0f, 0f, -32f), ropeMat);
        }

        stats.KidsClimbingNets++;
    }

    // =========================================================================
    // 4. BOWLING ALLEY (10 New Middle Lanes/Floor = 60 Total, Scoring Screens, Seating)
    // =========================================================================
    private static void BuildBowlingAlleyContentPass(
        Transform geomParent,
        Transform propsParent,
        Transform signParent,
        MallPalette palette,
        LeisureAutoMaterials m,
        TMP_FontAsset signFont,
        ref Pass3PlacementStats stats)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        EvadeMallRect centerBankDeck = new EvadeMallRect(-84f, -30f, -149.2f, -134f);

        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // A. Fill the ENTIRE empty middle (X: -84..-30, Z: -149.2..-134.0) with 10 full new bowling lanes!
            BuildBowlingLaneBank(
                geomParent,
                propsParent,
                $"P3_Bowling_CenterBank_F{f}",
                centerBankDeck,
                laneCount: 10,
                fy,
                m.BowlingMaple,
                m.BowlingGutter,
                (f % 2 == 0) ? m.BowlingFasciaCyan : m.BowlingFasciaCoral,
                m.BowlingPinWhite,
                palette.BrushedSteel);
            stats.BowlingNewMiddleLanes += 10;

            // B. Upgrade ALL 3 banks (West 6 + Center 10 + East 4 = 20 lanes/floor) with approach foul lines,
            //    lane arrows, extra back-row pins, colorful bowling balls in ball returns, and hanging scoring monitors!
            EvadeMallRect[] allBanks =
            {
                EvadeMallLayout.BowlingLaneDecks[0],
                centerBankDeck,
                EvadeMallLayout.BowlingLaneDecks[1],
            };
            int[] laneCounts = { 6, 10, 4 };

            for (int b = 0; b < allBanks.Length; b++)
            {
                EvadeMallRect deck = allBanks[b];
                int lanes = laneCounts[b];
                float laneStep = deck.SizeX / lanes;

                // White approach foul line along Z = deck.MaxZ - 2.6
                CreateVisualBox($"P3_BowlFoulLine_F{f}_{b}", propsParent, new Vector3(deck.CenterX, fy + 0.045f, deck.MaxZ - 2.6f), new Vector3(deck.SizeX - 0.2f, 0.015f, 0.14f), palette.WhiteLinePaint);

                for (int l = 0; l < lanes; l++)
                {
                    float lx = deck.MinX + (l + 0.5f) * laneStep;
                    stats.BowlingTotalLanesDressed++;

                    // Lane aim-arrow cluster + extra 3 back-row pins (6 pins per lane!)
                    CreateVisualBox($"P3_BowlArrow_F{f}_{b}_{l}", propsParent, new Vector3(lx, fy + 0.045f, deck.MaxZ - 5.2f), new Vector3(0.42f, 0.015f, 0.55f), m.BowlingGutter);
                    float pinBackZ = deck.MinZ + 2.65f;
                    CreateVisualCylinder($"P3_BowlPinD_F{f}_{b}_{l}", propsParent, new Vector3(lx - 0.55f, fy + 0.28f, pinBackZ), new Vector3(0.18f, 0.28f, 0.18f), m.BowlingPinWhite);
                    CreateVisualCylinder($"P3_BowlPinE_F{f}_{b}_{l}", propsParent, new Vector3(lx, fy + 0.28f, pinBackZ), new Vector3(0.18f, 0.28f, 0.18f), m.BowlingPinWhite);
                    CreateVisualCylinder($"P3_BowlPinF_F{f}_{b}_{l}", propsParent, new Vector3(lx + 0.55f, fy + 0.28f, pinBackZ), new Vector3(0.18f, 0.28f, 0.18f), m.BowlingPinWhite);

                    // Per lane pair: colorful bowling balls seated on the ball return + suspended overhead glowing scoring screen!
                    if (l % 2 == 1)
                    {
                        float pairX = deck.MinX + l * laneStep;

                        // 3 glossy colorful bowling balls on the ball-return rack
                        for (int kb = 0; kb < 3; kb++)
                        {
                            CreateVisualFoliagePuff(
                                $"P3_BowlBall_F{f}_{b}_{l}_{kb}",
                                propsParent,
                                new Vector3(pairX, fy + 1.08f, deck.MaxZ - 2.1f + kb * 0.65f),
                                new Vector3(0.32f, 0.32f, 0.32f),
                                m.BallPitColors[(l + kb + f) % m.BallPitColors.Length]);
                        }

                        // Overhead double-sided glowing scoring monitor with visible twin steel ceiling rods!
                        float screenY = fy + 3.85f;
                        float screenZ = deck.MaxZ - 0.6f;
                        CreateVisualBox($"P3_BowlScoreFrame_F{f}_{b}_{l}", propsParent, new Vector3(pairX, screenY, screenZ), new Vector3(2.55f, 1.24f, 0.28f), palette.DarkTrim);
                        CreateVisualBox($"P3_BowlScoreFront_F{f}_{b}_{l}", propsParent, new Vector3(pairX, screenY, screenZ + 0.15f), new Vector3(2.34f, 1.04f, 0.05f), m.BowlingScoreScreen);
                        CreateVisualBox($"P3_BowlScoreBack_F{f}_{b}_{l}", propsParent, new Vector3(pairX, screenY, screenZ - 0.15f), new Vector3(2.34f, 1.04f, 0.05f), m.BowlingScoreScreen);
                        CreateVisualBox($"P3_BowlScoreAccent_F{f}_{b}_{l}", propsParent, new Vector3(pairX, screenY + 0.68f, screenZ), new Vector3(2.60f, 0.12f, 0.32f), (b == 1) ? m.BowlingFasciaCoral : m.BowlingFasciaCyan);

                        float rodBottom = screenY + 0.72f;
                        float rodTop = fy + 7.0f;
                        float rodHalfH = (rodTop - rodBottom) * 0.5f;
                        CreateVisualCylinder($"P3_BowlScoreRodA_F{f}_{b}_{l}", propsParent, new Vector3(pairX - 0.95f, rodBottom + rodHalfH, screenZ), new Vector3(0.08f, rodHalfH, 0.08f), palette.DarkTrim);
                        CreateVisualCylinder($"P3_BowlScoreRodB_F{f}_{b}_{l}", propsParent, new Vector3(pairX + 0.95f, rodBottom + rodHalfH, screenZ), new Vector3(0.08f, rodHalfH, 0.08f), palette.DarkTrim);
                        stats.BowlingScoringScreens++;
                    }
                }
            }

            // C. Bowler Seating Groups behind the approaches (West bank, Center gap between ramps, East bank)
            //    PLUS systematic concourse seating & ball-rack grid (keeping Z=-127 ramps, spawns, camera 22 & doors clear!)
            float[] approachSeatXs = { -113f, -103f, -93f, -55f, -22f, -14f };
            for (int i = 0; i < approachSeatXs.Length; i++)
            {
                float sx = approachSeatXs[i];
                float sz = (sx > -62f && sx < -48f) ? -129.0f : -130.8f;
                if (IsPass3SpotClear(sx, sz, f, 2.3f, 2.6f))
                {
                    BuildBowlerSeatingGroup(geomParent, propsParent, $"P3_BowlApproachSeat_F{f}_{i}", new Vector3(sx, fy, sz), 0f, m, palette);
                    stats.BowlingSeatingGroups++;
                }
            }

            // Systematic concourse seating grid along Z = -119.5 and Z = -111.5 (10m spacing -> ~5.5m chase lanes!)
            float[] concSeatXs = { -118f, -105f, -94f, -72f, -56f, -38f, -28f };
            float[] concSeatZs = { -119.5f, -111.0f };
            for (int ix = 0; ix < concSeatXs.Length; ix++)
            {
                for (int iz = 0; iz < concSeatZs.Length; iz++)
                {
                    float sx = concSeatXs[ix];
                    float sz = concSeatZs[iz];

                    // Keep Z=-104 SouthRing doors at X=-92 and X=-36 wide open
                    if (sz > -114f && (Mathf.Abs(sx - (-92f)) < 7.0f || Mathf.Abs(sx - (-36f)) < 7.0f))
                    {
                        continue;
                    }

                    // Keep existing BowlingSeatingAndCounters clear
                    if (IsNearExistingBowlingProp(sx, sz))
                    {
                        continue;
                    }

                    if (!IsPass3SpotClear(sx, sz, f, 2.4f, 2.8f))
                    {
                        continue;
                    }

                    BuildBowlerSeatingGroup(geomParent, propsParent, $"P3_BowlConcSeat_F{f}_{ix}_{iz}", new Vector3(sx, fy, sz), iz == 0 ? 180f : 0f, m, palette);
                    stats.BowlingSeatingGroups++;
                }
            }

            // D. Tiered Bowling-Ball Storage Racks + Shoe Cubbies + East Lounge Pool Tables
            Vector3[] ballRackPos =
            {
                new Vector3(-121.5f, fy, -138.0f),
                new Vector3(-85.0f, fy, -136.5f),
                new Vector3(-29.0f, fy, -136.5f),
                new Vector3(-6.5f, fy, -138.0f),
                new Vector3(-108.0f, fy, -107.2f),
                new Vector3(-64.0f, fy, -106.8f),
            };
            for (int r = 0; r < ballRackPos.Length; r++)
            {
                Vector3 rp = ballRackPos[r];
                if (!IsPass3SpotClear(rp.x, rp.z, f, 2.2f, 2.4f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P3_BallRackCol_F{f}_{r}", geomParent, rp + new Vector3(0f, 0.72f, 0f), new Vector3(2.8f, 1.44f, 0.75f));
                CreateVisualBox($"P3_BallRackPostL_F{f}_{r}", propsParent, rp + new Vector3(-1.32f, 0.72f, 0f), new Vector3(0.12f, 1.44f, 0.62f), palette.DarkTrim);
                CreateVisualBox($"P3_BallRackPostR_F{f}_{r}", propsParent, rp + new Vector3(1.32f, 0.72f, 0f), new Vector3(0.12f, 1.44f, 0.62f), palette.DarkTrim);
                for (int tier = 0; tier < 3; tier++)
                {
                    float ty = 0.34f + tier * 0.44f;
                    CreateVisualBox($"P3_BallRackRail_F{f}_{r}_{tier}", propsParent, rp + new Vector3(0f, ty, 0f), new Vector3(2.68f, 0.08f, 0.48f), palette.BrushedSteel);
                    for (int kb = 0; kb < 6; kb++)
                    {
                        float bx = rp.x - 1.0f + kb * 0.40f;
                        CreateVisualFoliagePuff($"P3_RackBall_F{f}_{r}_{tier}_{kb}", propsParent, new Vector3(bx, rp.y + ty + 0.19f, rp.z), new Vector3(0.30f, 0.30f, 0.30f), m.BallPitColors[(r + tier + kb) % m.BallPitColors.Length]);
                    }
                }
                stats.BowlingBallRacksAndLounge++;
            }

            // Green-felt Billiard Tables in East Neon Lounge (X: -20..-6, Z: -122..-108)
            Vector3[] poolTables =
            {
                new Vector3(-12.0f, fy, -121.0f),
                new Vector3(-12.0f, fy, -108.5f),
            };
            for (int pt = 0; pt < poolTables.Length; pt++)
            {
                Vector3 pp = poolTables[pt];
                if (!IsPass3SpotClear(pp.x, pp.z, f, 2.2f, 2.4f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P3_PoolTableCol_F{f}_{pt}", geomParent, pp + new Vector3(0f, 0.45f, 0f), new Vector3(2.7f, 0.90f, 1.55f));
                CreateVisualBox($"P3_PoolBase_F{f}_{pt}", propsParent, pp + new Vector3(0f, 0.36f, 0f), new Vector3(2.2f, 0.72f, 1.15f), palette.DarkTrim);
                CreateVisualBox($"P3_PoolRim_F{f}_{pt}", propsParent, pp + new Vector3(0f, 0.80f, 0f), new Vector3(2.70f, 0.18f, 1.54f), m.BowlingBoothBurgundy);
                CreateVisualBox($"P3_PoolFelt_F{f}_{pt}", propsParent, pp + new Vector3(0f, 0.90f, 0f), new Vector3(2.38f, 0.04f, 1.24f), m.BilliardFeltGreen);
                stats.BowlingBallRacksAndLounge++;
            }

            // E. Retro Bowler Snack Bar & Neon Diner Lounge along North wall between Z=-104 doors (-92 and -36),
            //    Shoe-Rental Canopy Upgrade, Trophy Case & Low Lounge Half-Wall Dividers (all >= 4.5m chase loops!)
            Vector3 snackPos = new Vector3(-64.0f, fy, -108.0f);
            if (IsPass3SpotClear(snackPos.x, snackPos.z, f, 2.6f, 2.8f))
            {
                string sTag = $"P3_BowlSnackBar_F{f}";
                CreateInvisibleNavBlocker(sTag + "_Col", geomParent, snackPos + new Vector3(0f, 0.58f, -0.35f), new Vector3(13.6f, 1.16f, 2.45f));
                CreateVisualBox(sTag + "_Body", propsParent, snackPos + new Vector3(0f, 0.55f, 0f), new Vector3(13.5f, 1.10f, 1.55f), m.BowlingBoothBurgundy);
                CreateVisualBox(sTag + "_Top", propsParent, snackPos + new Vector3(0f, 1.14f, 0f), new Vector3(13.7f, 0.10f, 1.72f), m.BowlingMaple);
                CreateVisualBox(sTag + "_NeonTrim", propsParent, snackPos + new Vector3(0f, 0.92f, -0.80f), new Vector3(13.4f, 0.12f, 0.08f), f % 2 == 0 ? m.BowlingFasciaCyan : m.BowlingFasciaCoral);
                // Soda fountain + popcorn warmer + nacho case on snack bar
                CreateVisualBox(sTag + "_Soda", propsParent, snackPos + new Vector3(-3.8f, 1.62f, 0.15f), new Vector3(1.15f, 0.94f, 0.78f), palette.BrushedSteel);
                CreateVisualBox(sTag + "_Popcorn", propsParent, snackPos + new Vector3(0.0f, 1.66f, 0.15f), new Vector3(1.10f, 1.02f, 0.84f), palette.RailingGlass);
                CreateVisualFoliagePuff(sTag + "_PopFill", propsParent, snackPos + new Vector3(0.0f, 1.44f, 0.15f), new Vector3(0.75f, 0.48f, 0.60f), m.PopcornGold);
                CreateVisualBox(sTag + "_Nacho", propsParent, snackPos + new Vector3(3.8f, 1.54f, 0.15f), new Vector3(1.30f, 0.78f, 0.78f), palette.RailingGlass);
                // 7 chrome-and-burgundy diner bar stools tucked along front edge of snack counter
                for (int st = 0; st < 7; st++)
                {
                    float stx = snackPos.x - 5.4f + st * 1.8f;
                    CreateVisualCylinder($"{sTag}_StoolPost_{st}", propsParent, new Vector3(stx, fy + 0.34f, snackPos.z - 1.25f), new Vector3(0.10f, 0.34f, 0.10f), palette.BrushedSteel);
                    CreateVisualCylinder($"{sTag}_StoolTop_{st}", propsParent, new Vector3(stx, fy + 0.72f, snackPos.z - 1.25f), new Vector3(0.46f, 0.08f, 0.46f), m.BowlingBoothBurgundy);
                }

                AddSuspendedDoubleSidedSign(propsParent, signParent, $"{sTag}_Sign", "STRIKE SNACK BAR", new Vector3(snackPos.x, fy + 3.95f, snackPos.z - 0.5f), fy + 7.0f, 0f, 8.2f, 1.05f, m.BowlingFasciaCoral, palette.SignBackingDark, palette.DarkTrim, signFont);
                stats.BowlingBallRacksAndLounge++;
            }

            // Shoe-Rental Canopy & Counter Display Upgrade over existing Bowling_ShoeCounter_F* (-114..-102, Z=-113)
            CreateVisualBox($"P3_BowlShoePostL_F{f}", propsParent, new Vector3(-113.4f, fy + 2.4f, -113.0f), new Vector3(0.18f, 2.5f, 0.18f), palette.BrushedSteel);
            CreateVisualBox($"P3_BowlShoePostR_F{f}", propsParent, new Vector3(-102.6f, fy + 2.4f, -113.0f), new Vector3(0.18f, 2.5f, 0.18f), palette.BrushedSteel);
            CreateVisualBox($"P3_BowlShoeCanopy_F{f}", propsParent, new Vector3(-108.0f, fy + 3.68f, -113.0f), new Vector3(11.6f, 0.42f, 2.4f), m.BowlingFasciaCyan);
            for (int sb = 0; sb < 5; sb++)
            {
                CreateVisualFoliagePuff($"P3_BowlProBall_F{f}_{sb}", propsParent, new Vector3(-111.5f + sb * 1.75f, fy + 1.38f, -113.0f), new Vector3(0.32f, 0.32f, 0.32f), m.BallPitColors[(sb + f) % m.BallPitColors.Length]);
            }

            // Low Neon Lounge Half-Wall Dividers separating bowler approaches from snack concourse (with >= 4.5m openings)
            Vector3[] dividerSpots =
            {
                new Vector3(-105.0f, fy, -123.5f),
                new Vector3(-39.0f, fy, -121.0f),
            };
            for (int dv = 0; dv < dividerSpots.Length; dv++)
            {
                Vector3 dp = dividerSpots[dv];
                if (!IsPass3SpotClear(dp.x, dp.z, f, 2.4f, 2.8f))
                {
                    continue;
                }

                string dTag = $"P3_BowlDivider_F{f}_{dv}";
                CreateInvisibleNavBlocker(dTag + "_Col", geomParent, dp + new Vector3(0f, 0.56f, 0f), new Vector3(9.4f, 1.12f, 0.52f));
                CreateVisualBox(dTag + "_Wall", propsParent, dp + new Vector3(0f, 0.52f, 0f), new Vector3(9.3f, 1.04f, 0.46f), m.BowlingBoothBurgundy);
                CreateVisualBox(dTag + "_Cap", propsParent, dp + new Vector3(0f, 1.08f, 0f), new Vector3(9.45f, 0.10f, 0.54f), m.BowlingMaple);
                CreateVisualBox(dTag + "_Neon", propsParent, dp + new Vector3(0f, 0.84f, -0.25f), new Vector3(9.1f, 0.10f, 0.06f), m.BowlingFasciaCyan);
                stats.BowlingBallRacksAndLounge++;
            }

            // Extra center-approach bowler seating pods clear of ramps (skip ramp X-span [-83..-59] on F0/F1 and [-51..-27] on F1/F2)
            float[] extraApproachXs = { -100f, -89f, -40f, -33f };
            for (int ea = 0; ea < extraApproachXs.Length; ea++)
            {
                float sx = extraApproachXs[ea];
                if (f >= 1 && sx > -52f && sx < -27f)
                {
                    continue;
                }

                if (IsPass3SpotClear(sx, -131.0f, f, 2.3f, 3.2f))
                {
                    BuildBowlerSeatingGroup(geomParent, propsParent, $"P3_BowlExtraSeat_F{f}_{ea}", new Vector3(sx, fy, -131.0f), 0f, m, palette);
                    stats.BowlingSeatingGroups++;
                }
            }
        }
    }

    private static bool IsNearExistingBowlingProp(float x, float z)
    {
        for (int i = 0; i < EvadeMallLayout.BowlingSeatingAndCounters.Length; i++)
        {
            EvadeMallRect r = EvadeMallLayout.BowlingSeatingAndCounters[i];
            if (x >= r.MinX - 2.4f && x <= r.MaxX + 2.4f && z >= r.MinZ - 2.4f && z <= r.MaxZ + 2.4f)
            {
                return true;
            }
        }

        return false;
    }

    private static void BuildBowlerSeatingGroup(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 floorCenter,
        float yawDegrees,
        LeisureAutoMaterials m,
        MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, floorCenter + new Vector3(0f, 0.48f, 0f), new Vector3(3.4f, 0.96f, 2.0f));

        // Central round bowler table + pedestal
        CreateVisualCylinder(name + "_TablePed", propsParent, floorCenter + new Vector3(0f, 0.36f, 0f), new Vector3(0.22f, 0.36f, 0.22f), palette.BrushedSteel);
        CreateVisualCylinder(name + "_TableTop", propsParent, floorCenter + new Vector3(0f, 0.74f, 0f), new Vector3(1.15f, 0.05f, 1.15f), m.BowlingMaple);

        // Facing burgundy vinyl benches (left & right wings) with angled backrests
        for (int side = -1; side <= 1; side += 2)
        {
            float ox = side * 1.28f;
            CreateVisualRotatedBox($"{name}_Seat_{side}", propsParent, floorCenter + rot * new Vector3(ox, 0.24f, 0f), new Vector3(0.68f, 0.48f, 1.80f), rot, m.BowlingBoothBurgundy);
            CreateVisualRotatedBox($"{name}_Back_{side}", propsParent, floorCenter + rot * new Vector3(ox + side * 0.28f, 0.66f, 0f), new Vector3(0.18f, 0.54f, 1.80f), rot, m.BowlingBoothBurgundy);
        }

        // Scorer entry console podium on front edge
        CreateVisualRotatedBox(name + "_Console", propsParent, floorCenter + rot * new Vector3(0f, 0.52f, -0.78f), new Vector3(0.55f, 1.04f, 0.38f), rot, palette.DarkTrim);
        CreateVisualRotatedBox(name + "_KeyPad", propsParent, floorCenter + rot * new Vector3(0f, 1.05f, -0.74f), new Vector3(0.46f, 0.08f, 0.30f), rot * Quaternion.Euler(22f, 0f, 0f), m.BowlingFasciaCyan);
    }

    // =========================================================================
    // 5. PARKING GARAGE (Multi-Color Low-Poly Cars in Portion of Stalls, Wide Lanes)
    // =========================================================================
    private static void BuildParkingGarageContentPass(
        Transform geomParent,
        Transform propsParent,
        MallPalette palette,
        LeisureAutoMaterials m,
        ref Pass3PlacementStats stats)
    {
        // A. Upgrade the 8 existing GarageParkedCarsDeck* positions (colliders already built) with colorful composite low-poly cars
        int colorIdx = 0;
        BuildUpgradedGarageCarArray(propsParent, EvadeMallLayout.GarageParkedCarsDeck1A, EvadeMallLayout.GroundFloorY, "D1A_Base", 90f, ref colorIdx, m, palette, ref stats);
        BuildUpgradedGarageCarArray(propsParent, EvadeMallLayout.GarageParkedCarsDeck1B, EvadeMallLayout.MidSubLevelY, "D1B_Base", -90f, ref colorIdx, m, palette, ref stats);
        BuildUpgradedGarageCarArray(propsParent, EvadeMallLayout.GarageParkedCarsDeck2A, EvadeMallLayout.UpperFloorY, "D2A_Base", 90f, ref colorIdx, m, palette, ref stats);
        BuildUpgradedGarageCarArray(propsParent, EvadeMallLayout.GarageParkedCarsDeck2B, EvadeMallLayout.GarageTopDeckY, "D2B_Base", -90f, ref colorIdx, m, palette, ref stats);

        // B. Populate dense marked outer parking rows (~75% occupancy) aligned cleanly inside 3.2m stalls
        //    (lines at -70.7 + k*3.2 => stall centers at -69.1, -65.9, -62.7, -59.5, -56.3, -53.1, -39.5, -36.3, -33.1, -29.9, -26.7, -23.5)
        float[] d1aExtraZs = { -69.1f, -65.9f, -62.7f, -59.5f, -39.5f, -36.3f, -29.1f, -25.9f, -22.7f };
        float[] d1bExtraZs = { -69.1f, -65.9f, -62.7f, -52.7f, -49.5f, -39.5f, -32.3f, -29.1f, -22.7f };
        float[] d2aExtraZs = { -69.1f, -62.7f, -59.5f, -56.3f, -52.7f, -39.5f, -36.3f, -29.1f, -25.9f };
        float[] d2bExtraZs = { -69.1f, -65.9f, -62.7f, -56.3f, -39.5f, -36.3f, -32.3f, -25.9f, -22.7f };

        PlaceExtraGarageStallCars(geomParent, propsParent, "D1A", 38.7f, EvadeMallLayout.GroundFloorY, 6.2f, 90f, d1aExtraZs, ref colorIdx, m, palette, ref stats);
        PlaceExtraGarageStallCars(geomParent, propsParent, "D1B", 92.0f, EvadeMallLayout.MidSubLevelY, 6.2f, -90f, d1bExtraZs, ref colorIdx, m, palette, ref stats);
        PlaceExtraGarageStallCars(geomParent, propsParent, "D2A", 38.7f, EvadeMallLayout.UpperFloorY, 8.8f, 90f, d2aExtraZs, ref colorIdx, m, palette, ref stats);
        PlaceExtraGarageStallCars(geomParent, propsParent, "D2B", 92.0f, EvadeMallLayout.GarageTopDeckY, 5.5f, -90f, d2bExtraZs, ref colorIdx, m, palette, ref stats);

        // B2. Second Parallel Inner Parking Row + Low Concrete Bay Divider Walls + Hazard Columns
        //     (X=53.8 on West decks 1A/2A, X=76.2 on East decks 1B/2B — keeps central drive aisle X:41.2..51.2 = 10.0m wide & ramp mouths >= 5m clear!)
        float[] innerBayCarZs = { -65.9f, -54.0f, -50.8f, -41.2f, -38.0f, -26.8f };
        PlaceExtraGarageStallCars(geomParent, propsParent, "D1A_In", 53.8f, EvadeMallLayout.GroundFloorY, 6.2f, -90f, innerBayCarZs, ref colorIdx, m, palette, ref stats);
        PlaceExtraGarageStallCars(geomParent, propsParent, "D1B_In", 76.2f, EvadeMallLayout.MidSubLevelY, 6.2f, 90f, innerBayCarZs, ref colorIdx, m, palette, ref stats);
        PlaceExtraGarageStallCars(geomParent, propsParent, "D2A_In", 53.8f, EvadeMallLayout.UpperFloorY, 8.8f, -90f, innerBayCarZs, ref colorIdx, m, palette, ref stats);
        PlaceExtraGarageStallCars(geomParent, propsParent, "D2B_In", 76.2f, EvadeMallLayout.GarageTopDeckY, 5.5f, 90f, innerBayCarZs, ref colorIdx, m, palette, ref stats);

        // C. Garage Infrastructure: Inner Stall Markings, Low Concrete Bay Divider Walls, Bay Columns, Speed Bumps, Kiosks & Cones
        float[] deckYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.MidSubLevelY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.GarageTopDeckY };
        float[] aisleXs = { 46.5f, 83.5f, 46.5f, 83.5f };
        float[] bumpZs = { -35f, -57f };
        float[] dividerBayZs = { -39.6f, -52.4f };

        for (int d = 0; d < deckYs.Length; d++)
        {
            float dy = deckYs[d];
            float ax = aisleXs[d];
            bool westDeck = (d % 2 == 0);
            float innerX = westDeck ? 53.8f : 76.2f;
            float divX = westDeck ? 56.65f : 73.35f;
            float colX = westDeck ? 51.2f : 78.8f;

            // Painted white stall lines & yellow wheel stops for the inner parking bays
            for (int ib = 0; ib < innerBayCarZs.Length; ib++)
            {
                float iz = innerBayCarZs[ib];
                CreateVisualBox($"P3_GarInLineA_{d}_{ib}", propsParent, new Vector3(innerX, dy + 0.02f, iz - 1.55f), new Vector3(5.0f, 0.015f, 0.14f), palette.WhiteLinePaint);
                CreateVisualBox($"P3_GarInLineB_{d}_{ib}", propsParent, new Vector3(innerX, dy + 0.02f, iz + 1.55f), new Vector3(5.0f, 0.015f, 0.14f), palette.WhiteLinePaint);
                CreateVisualBox($"P3_GarInStop_{d}_{ib}", propsParent, new Vector3(westDeck ? 55.9f : 74.1f, dy + 0.08f, iz), new Vector3(0.22f, 0.14f, 2.0f), palette.GarageYellowStripe);
            }

            // Low concrete bay divider walls framing the inner car bays (snug 1:1 colliders, clear of ramp throats!)
            for (int dv = 0; dv < dividerBayZs.Length; dv++)
            {
                float dz = dividerBayZs[dv];
                string wTag = $"P3_GarDivWall_{d}_{dv}";
                CreateInvisibleNavBlocker(wTag + "_Col", geomParent, new Vector3(divX, dy + 0.52f, dz), new Vector3(0.46f, 1.04f, 7.2f));
                CreateVisualBox(wTag + "_Body", propsParent, new Vector3(divX, dy + 0.48f, dz), new Vector3(0.42f, 0.96f, 7.15f), palette.PillarConcrete);
                CreateVisualBox(wTag + "_Cap", propsParent, new Vector3(divX, dy + 1.00f, dz), new Vector3(0.48f, 0.08f, 7.20f), palette.GarageYellowStripe);
                stats.ParkingGarageInfrastructure++;
            }

            // Intermediate hazard-striped concrete columns framing the inner parking bays
            float[] bayColZs = { -35.6f, -56.4f };
            float deckH = (d == 2) ? 8.8f : ((d == 3) ? 5.8f : 6.4f);
            for (int bc = 0; bc < bayColZs.Length; bc++)
            {
                float bz = bayColZs[bc];
                string cTag = $"P3_GarBayCol_{d}_{bc}";
                CreateInvisibleNavBlocker(cTag + "_Col", geomParent, new Vector3(colX, dy + deckH * 0.5f, bz), new Vector3(0.76f, deckH, 0.76f));
                CreateVisualBox(cTag + "_Shaft", propsParent, new Vector3(colX, dy + deckH * 0.5f, bz), new Vector3(0.74f, deckH, 0.74f), palette.PillarConcrete);
                CreateVisualBox(cTag + "_RedBand", propsParent, new Vector3(colX, dy + 0.55f, bz), new Vector3(0.80f, 0.92f, 0.80f), palette.VendorRedTrim);
                CreateVisualBox(cTag + "_YelBand", propsParent, new Vector3(colX, dy + 1.18f, bz), new Vector3(0.82f, 0.34f, 0.82f), palette.GarageYellowStripe);
                stats.ParkingGarageInfrastructure++;
            }

            // Flush visual yellow/dark speed bumps across drive aisles (zero snag!)
            for (int b = 0; b < bumpZs.Length; b++)
            {
                CreateVisualBox($"P3_GarageSpeedBump_{d}_{b}", propsParent, new Vector3(ax, dy + 0.03f, bumpZs[b]), new Vector3(6.8f, 0.05f, 0.42f), palette.GarageYellowStripe);
                stats.ParkingGarageInfrastructure++;
            }

            // Pay-on-foot ticket kiosk tucked beside central column (X=58.2 or X=71.8 at Z=-46)
            float kioskX = (d % 2 == 0) ? 56.9f : 73.1f;
            CreateInvisibleNavBlocker($"P3_PayKioskCol_{d}", geomParent, new Vector3(kioskX, dy + 0.90f, -46f), new Vector3(0.95f, 1.80f, 1.15f));
            CreateVisualBox($"P3_PayKioskBody_{d}", propsParent, new Vector3(kioskX, dy + 0.88f, -46f), new Vector3(0.85f, 1.76f, 1.05f), m.RackSteelBlue);
            CreateVisualBox($"P3_PayKioskScreen_{d}", propsParent, new Vector3(kioskX + (d % 2 == 0 ? -0.44f : 0.44f), dy + 1.24f, -46f), new Vector3(0.06f, 0.46f, 0.56f), palette.PlayDeckCyan);
            CreateVisualBox($"P3_PayKioskCap_{d}", propsParent, new Vector3(kioskX, dy + 1.82f, -46f), new Vector3(0.96f, 0.14f, 1.14f), palette.GarageYellowStripe);
            stats.ParkingGarageInfrastructure++;

            // Orange safety cones & yellow bollards beside ramp corners
            float coneX = (d % 2 == 0) ? 57.6f : 72.4f;
            float[] coneZs = { -27.8f, -64.2f };
            for (int c = 0; c < coneZs.Length; c++)
            {
                CreateVisualBox($"P3_GarageConeBase_{d}_{c}", propsParent, new Vector3(coneX, dy + 0.04f, coneZs[c]), new Vector3(0.38f, 0.08f, 0.38f), palette.DarkTrim);
                CreateVisualCylinder($"P3_GarageCone_{d}_{c}", propsParent, new Vector3(coneX, dy + 0.36f, coneZs[c]), new Vector3(0.24f, 0.32f, 0.24f), m.SafetyConeOrange);
                stats.ParkingGarageInfrastructure++;
            }
        }
    }

    private static void BuildUpgradedGarageCarArray(
        Transform propsParent,
        EvadeMallRect[] cars,
        float deckY,
        string tag,
        float baseYaw,
        ref int colorIdx,
        LeisureAutoMaterials m,
        MallPalette palette,
        ref Pass3PlacementStats stats)
    {
        for (int i = 0; i < cars.Length; i++)
        {
            EvadeMallRect c = cars[i];
            float yaw = (colorIdx % 3 == 0) ? (baseYaw + 180f) : baseYaw;
            bool isSuv = (colorIdx % 3 == 1);
            BuildLowPolyCarVisuals(
                propsParent,
                $"P3_GarageCar_{tag}_{i:00}",
                new Vector3(c.CenterX, deckY, c.CenterZ),
                yaw,
                c.SizeX,
                c.SizeZ,
                isSuv,
                m.CarPaintColors[colorIdx % m.CarPaintColors.Length],
                m,
                palette);
            colorIdx++;
            stats.ParkingGarageCars++;
        }
    }

    private static void PlaceExtraGarageStallCars(
        Transform geomParent,
        Transform propsParent,
        string tag,
        float stallCenterX,
        float deckY,
        float headroom,
        float baseYaw,
        float[] stallZs,
        ref int colorIdx,
        LeisureAutoMaterials m,
        MallPalette palette,
        ref Pass3PlacementStats stats)
    {
        const float carLen = 4.65f;
        const float carWid = 2.05f;
        for (int i = 0; i < stallZs.Length; i++)
        {
            float sz = stallZs[i];
            if (Mathf.Abs(sz - (-46f)) < 5.2f)
            {
                continue;
            }

            CreateInvisibleNavBlocker($"P3_GarageExtraCol_{tag}_{i:00}", geomParent, new Vector3(stallCenterX, deckY + 0.78f, sz), new Vector3(carLen, 1.56f, carWid));
            float clipH = Mathf.Max(1.0f, headroom - 1.85f);
            CreateInvisibleBlocker($"P3_GarageExtraClip_{tag}_{i:00}", geomParent, new Vector3(stallCenterX, deckY + 1.85f + clipH * 0.5f, sz), new Vector3(carLen, clipH, carWid));

            float yaw = (colorIdx % 2 == 0) ? baseYaw : (baseYaw + 180f);
            bool isSuv = (colorIdx % 3 == 2);
            BuildLowPolyCarVisuals(
                propsParent,
                $"P3_GarageExtraCar_{tag}_{i:00}",
                new Vector3(stallCenterX, deckY, sz),
                yaw,
                carLen,
                carWid,
                isSuv,
                m.CarPaintColors[colorIdx % m.CarPaintColors.Length],
                m,
                palette);
            colorIdx++;
            stats.ParkingGarageCars++;
        }
    }

    // =========================================================================
    // 6. AUTO CENTER (Multi-Color Cars on Lifts + Aprons, Tool Chests, Tire Racks)
    // =========================================================================
    private static void BuildAutoCenterContentPass(
        Transform geomParent,
        Transform propsParent,
        MallPalette palette,
        LeisureAutoMaterials m,
        ref Pass3PlacementStats stats)
    {
        float[] floorYs = { EvadeMallLayout.GroundFloorY, EvadeMallLayout.UpperFloorY, EvadeMallLayout.ThirdFloorY };
        int carColor = 1;

        for (int f = 0; f < floorYs.Length; f++)
        {
            float fy = floorYs[f];

            // A. Replace the 4 hydraulic lift bay placeholders per floor with real multi-color low-poly cars + lift arms
            for (int i = 0; i < EvadeMallLayout.AutoCenterLiftBays.Length; i++)
            {
                EvadeMallRect bay = EvadeMallLayout.AutoCenterLiftBays[i];
                bool raised = ((i + f) % 2 == 0);
                float liftY = raised ? 0.42f : 0.0f;
                bool isSuv = ((i + f) % 3 == 0);

                // Red hydraulic lift swing arms reaching under the car rocker panels
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateVisualBox($"P3_LiftArmF_F{f}_{i}_{side}", propsParent, new Vector3(bay.CenterX - 1.15f, fy + liftY + 0.16f, bay.CenterZ + side * 1.15f), new Vector3(0.24f, 0.14f, 1.35f), m.ToolChestRed);
                    CreateVisualBox($"P3_LiftArmR_F{f}_{i}_{side}", propsParent, new Vector3(bay.CenterX + 1.15f, fy + liftY + 0.16f, bay.CenterZ + side * 1.15f), new Vector3(0.24f, 0.14f, 1.35f), m.ToolChestRed);
                }

                BuildLowPolyCarVisuals(
                    propsParent,
                    $"P3_AutoLiftCar_F{f}_{i:00}",
                    new Vector3(bay.CenterX, fy + liftY, bay.CenterZ),
                    yawDegrees: 90f,
                    length: 4.85f,
                    width: 2.10f,
                    isSuv: isSuv,
                    paintMat: m.CarPaintColors[carColor % m.CarPaintColors.Length],
                    m: m,
                    palette: palette);
                carColor++;
                stats.AutoCenterLiftCars++;

                // Pair of red rolling mechanic tool chests + oil drum / work cart neatly flanking each lift bay!
                float chestZ = bay.CenterZ + 4.4f;
                if (IsPass3SpotClear(bay.CenterX - 2.6f, chestZ, f, 2.0f, 2.4f))
                {
                    BuildRollingToolChest(geomParent, propsParent, $"P3_ToolChest_BayW_F{f}_{i}", new Vector3(bay.CenterX - 2.6f, fy, chestZ), 0f, m, palette);
                    stats.AutoCenterToolChests++;
                }

                if (IsPass3SpotClear(bay.CenterX + 3.8f, chestZ, f, 2.0f, 2.4f))
                {
                    BuildRollingToolChest(geomParent, propsParent, $"P3_ToolChest_BayE_F{f}_{i}", new Vector3(bay.CenterX + 3.8f, fy, chestZ), -90f, m, palette);
                    stats.AutoCenterToolChests++;
                }

                // Blue 55-gallon oil drum + red oil drum on spill pallet beside West side of bay (snug 1:1 collider!)
                float equipX = 134.2f;
                if (IsPass3SpotClear(equipX, bay.CenterZ, f, 2.0f, 2.2f))
                {
                    CreateInvisibleNavBlocker($"P3_AutoEquipCol_F{f}_{i}", geomParent, new Vector3(equipX, fy + 0.50f, bay.CenterZ), new Vector3(1.12f, 1.00f, 1.88f));
                    CreateVisualCylinder($"P3_OilDrumA_F{f}_{i}", propsParent, new Vector3(equipX, fy + 0.48f, bay.CenterZ - 0.48f), new Vector3(0.62f, 0.48f, 0.62f), m.OilDrumBlue);
                    CreateVisualCylinder($"P3_OilDrumB_F{f}_{i}", propsParent, new Vector3(equipX, fy + 0.48f, bay.CenterZ + 0.48f), new Vector3(0.62f, 0.48f, 0.62f), m.ToolChestRed);
                    CreateVisualBox($"P3_OilPallet_F{f}_{i}", propsParent, new Vector3(equipX, fy + 0.06f, bay.CenterZ), new Vector3(1.10f, 0.12f, 1.85f), palette.GarageYellowStripe);
                    stats.AutoCenterShopEquipment++;
                }
            }

            // A2. Second Parallel Row of 3 Red Two-Post Hydraulic Lift Bays along X=162.5 (Z=-76, -96, -112)
            //     Creates an 8.5m central service-bay alley + 5.5m East tire-shop alley (clear of spawn 164,-126 & North door!)
            float[] eastLiftZs = { -76.0f, -96.0f, -112.0f };
            for (int el = 0; el < eastLiftZs.Length; el++)
            {
                float ez = eastLiftZs[el];
                const float ex = 162.5f;
                if (!IsPass3SpotClear(ex, ez, f, 2.8f, 3.0f))
                {
                    continue;
                }

                string eTag = $"P3_AutoLiftEast_F{f}_{el}";
                bool raised = ((el + f) % 2 == 1);
                float liftY = raised ? 0.42f : 0.0f;

                // Epoxy bay floor pad + yellow stripes
                CreateVisualBox(eTag + "_Pad", propsParent, new Vector3(ex, fy + 0.02f, ez), new Vector3(8.6f, 0.03f, 4.8f), palette.ServiceFloor);
                CreateVisualBox(eTag + "_StripeN", propsParent, new Vector3(ex, fy + 0.03f, ez + 2.35f), new Vector3(8.4f, 0.03f, 0.22f), palette.GarageYellowStripe);
                CreateVisualBox(eTag + "_StripeS", propsParent, new Vector3(ex, fy + 0.03f, ez - 2.35f), new Vector3(8.4f, 0.03f, 0.22f), palette.GarageYellowStripe);

                // Two-post red hydraulic lift uprights + overhead crossbar + swing arms
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateVisualBox($"{eTag}_Post_{side}", propsParent, new Vector3(ex, fy + 2.3f, ez + side * 1.85f), new Vector3(0.45f, 4.6f, 0.45f), m.ToolChestRed);
                    CreateVisualBox($"{eTag}_ArmF_{side}", propsParent, new Vector3(ex - 1.15f, fy + liftY + 0.16f, ez + side * 1.15f), new Vector3(0.24f, 0.14f, 1.35f), m.ToolChestRed);
                    CreateVisualBox($"{eTag}_ArmR_{side}", propsParent, new Vector3(ex + 1.15f, fy + liftY + 0.16f, ez + side * 1.15f), new Vector3(0.24f, 0.14f, 1.35f), m.ToolChestRed);
                }

                CreateVisualBox(eTag + "_Crossbar", propsParent, new Vector3(ex, fy + 4.55f, ez), new Vector3(0.38f, 0.32f, 4.1f), m.ToolChestRed);

                // Snug car collider matching exact 4.85m x 2.10m car body
                CreateInvisibleNavBlocker(eTag + "_Col", geomParent, new Vector3(ex, fy + 0.82f, ez), new Vector3(4.90f, 1.64f, 2.12f));
                BuildLowPolyCarVisuals(
                    propsParent,
                    eTag + "_Car",
                    new Vector3(ex, fy + liftY, ez),
                    yawDegrees: -90f,
                    length: 4.85f,
                    width: 2.10f,
                    isSuv: (el + f) % 3 == 1,
                    paintMat: m.CarPaintColors[carColor % m.CarPaintColors.Length],
                    m: m,
                    palette: palette);
                carColor++;
                stats.AutoCenterLiftCars++;
            }

            // A3. Low Yellow-Striped Service-Bay Divider Half-Walls + Mechanic Workbenches between West Lift Bays
            float[] bayDivZs = { -86.0f, -106.0f, -126.0f };
            for (int bd = 0; bd < bayDivZs.Length; bd++)
            {
                Vector3 bp = new Vector3(146.0f, fy, bayDivZs[bd]);
                if (!IsPass3SpotClear(bp.x, bp.z, f, 2.2f, 2.6f))
                {
                    continue;
                }

                string dTag = $"P3_AutoBayDiv_F{f}_{bd}";
                CreateInvisibleNavBlocker(dTag + "_Col", geomParent, bp + new Vector3(0f, 0.56f, 0f), new Vector3(4.8f, 1.12f, 0.96f));
                CreateVisualBox(dTag + "_Wall", propsParent, bp + new Vector3(0f, 0.52f, 0f), new Vector3(4.75f, 1.04f, 0.88f), m.RackSteelBlue);
                CreateVisualBox(dTag + "_Top", propsParent, bp + new Vector3(0f, 1.08f, 0f), new Vector3(4.85f, 0.10f, 0.96f), m.BowlingMaple);
                CreateVisualBox(dTag + "_Stripe", propsParent, bp + new Vector3(0f, 0.14f, 0f), new Vector3(4.80f, 0.18f, 0.92f), palette.GarageYellowStripe);
                CreateVisualBox(dTag + "_Vise", propsParent, bp + new Vector3(-1.8f, 1.24f, 0f), new Vector3(0.34f, 0.24f, 0.36f), m.ToolChestRed);
                CreateVisualBox(dTag + "_Chest", propsParent, bp + new Vector3(1.5f, 1.38f, 0f), new Vector3(1.15f, 0.50f, 0.58f), m.ToolChestRed);
                stats.AutoCenterShopEquipment++;
            }

            // A4. Service-Floor Parts & Diagnostics Counter Sub-Area (X=172.5, Z=-97, facing main service bay!)
            Vector3 partsCounterPos = new Vector3(172.5f, fy, -97.0f);
            if (IsPass3SpotClear(partsCounterPos.x, partsCounterPos.z, f, 2.2f, 2.6f))
            {
                string pcTag = $"P3_AutoPartsCounter_F{f}";
                CreateInvisibleNavBlocker(pcTag + "_Col", geomParent, partsCounterPos + new Vector3(0f, 0.60f, 0f), new Vector3(1.95f, 1.20f, 7.2f));
                CreateVisualBox(pcTag + "_Body", propsParent, partsCounterPos + new Vector3(0f, 0.54f, 0f), new Vector3(1.85f, 1.08f, 7.1f), m.RackSteelBlue);
                CreateVisualBox(pcTag + "_Top", propsParent, partsCounterPos + new Vector3(0f, 1.12f, 0f), new Vector3(2.00f, 0.10f, 7.25f), palette.BrushedSteel);
                CreateVisualBox(pcTag + "_Stripe", propsParent, partsCounterPos + new Vector3(-0.94f, 0.86f, 0f), new Vector3(0.08f, 0.16f, 7.0f), palette.GarageYellowStripe);
                CreateVisualBox(pcTag + "_PostN", propsParent, partsCounterPos + new Vector3(0f, 2.35f, 3.25f), new Vector3(0.16f, 2.4f, 0.16f), m.ToolChestRed);
                CreateVisualBox(pcTag + "_PostS", propsParent, partsCounterPos + new Vector3(0f, 2.35f, -3.25f), new Vector3(0.16f, 2.4f, 0.16f), m.ToolChestRed);
                CreateVisualBox(pcTag + "_Canopy", propsParent, partsCounterPos + new Vector3(0f, 3.55f, 0f), new Vector3(1.65f, 0.44f, 7.25f), m.ToolChestRed);
                // Countertop diagnostic monitors & oil-jug stacks
                CreateVisualBox(pcTag + "_MonA", propsParent, partsCounterPos + new Vector3(0f, 1.42f, -1.6f), new Vector3(0.16f, 0.48f, 0.64f), palette.DarkTrim);
                CreateVisualBox(pcTag + "_ScrA", propsParent, partsCounterPos + new Vector3(-0.10f, 1.42f, -1.6f), new Vector3(0.04f, 0.38f, 0.54f), palette.PlayDeckCyan);
                CreateVisualBox(pcTag + "_MonB", propsParent, partsCounterPos + new Vector3(0f, 1.42f, 1.6f), new Vector3(0.16f, 0.48f, 0.64f), palette.DarkTrim);
                CreateVisualBox(pcTag + "_ScrB", propsParent, partsCounterPos + new Vector3(-0.10f, 1.42f, 1.6f), new Vector3(0.04f, 0.38f, 0.54f), palette.PlayDeckCyan);
                CreateVisualBox(pcTag + "_OilBox", propsParent, partsCounterPos + new Vector3(0f, 1.42f, 0f), new Vector3(0.75f, 0.50f, 1.25f), m.OilDrumBlue);
                stats.AutoCenterShopEquipment++;
            }

            // A5. Overhead Industrial Steel Ceiling Trusses spanning the service floor (breaks up flat grey ceiling in Shot 24!)
            float[] trussZs = { -76f, -96f, -116f, -136f };
            for (int tr = 0; tr < trussZs.Length; tr++)
            {
                CreateVisualBox($"P3_AutoCeilingTruss_F{f}_{tr}", propsParent, new Vector3(156.0f, fy + 6.42f, trussZs[tr]), new Vector3(48.0f, 0.38f, 0.34f), palette.DarkTrim);
            }

            // B. Replace the 2 AutoCenterTireIslands per floor with Open Vertical Steel Tire Racks — ONE SNUG COLLIDER PER RACK!
            //    Pushed slightly outward (MinX+0.65 / MaxX-0.65) so the 3.74m gap between twin racks is cleanly walkable!
            for (int i = 0; i < EvadeMallLayout.AutoCenterTireIslands.Length; i++)
            {
                EvadeMallRect ti = EvadeMallLayout.AutoCenterTireIslands[i];
                float rackLen = ti.SizeZ - 0.4f;
                Vector3 posW = new Vector3(ti.MinX + 0.65f, fy, ti.CenterZ);
                Vector3 posE = new Vector3(ti.MaxX - 0.65f, fy, ti.CenterZ);
                CreateInvisibleNavBlocker($"P3_TireIslandRackW_F{f}_{i}_Col", geomParent, posW + new Vector3(0f, 1.18f, 0f), new Vector3(0.96f, 2.36f, rackLen + 0.08f));
                BuildOpenTireRackVisuals(propsParent, $"P3_TireIslandRackW_F{f}_{i}", posW, rackLen, alongZ: true, m, ref stats);
                CreateInvisibleNavBlocker($"P3_TireIslandRackE_F{f}_{i}_Col", geomParent, posE + new Vector3(0f, 1.18f, 0f), new Vector3(0.96f, 2.36f, rackLen + 0.08f));
                BuildOpenTireRackVisuals(propsParent, $"P3_TireIslandRackE_F{f}_{i}", posE, rackLen, alongZ: true, m, ref stats);
            }

            // C. Additional Systematic Open Tire Racks + Mechanics' Workbenches + Tool Chests along walls & service bays
            //    (strictly clear of X=128 doors at -74/-96/-127, North door at 164,-60, ramps at X=174/186 Z=-88..-70, spawns & camera 24!)
            Vector3[] wallTireRacksAlongZ =
            {
                new Vector3(198.2f, fy, -116f),
                new Vector3(198.2f, fy, -136f),
                new Vector3(198.2f, fy, -101f),
                new Vector3(186.5f, fy, -118f),
                new Vector3(186.5f, fy, -144f),
            };
            for (int r = 0; r < wallTireRacksAlongZ.Length; r++)
            {
                Vector3 rp = wallTireRacksAlongZ[r];
                if (!IsPass3SpotClear(rp.x, rp.z, f, 2.2f, 2.4f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P3_WallTireZ_F{f}_{r}_Col", geomParent, rp + new Vector3(0f, 1.18f, 0f), new Vector3(0.96f, 2.36f, 6.28f));
                BuildOpenTireRackVisuals(propsParent, $"P3_WallTireZ_F{f}_{r}", rp, 6.2f, alongZ: true, m, ref stats);
            }

            Vector3[] wallTireRacksAlongX =
            {
                new Vector3(144f, fy, -61.8f),
                new Vector3(186f, fy, -61.8f),
                new Vector3(154f, fy, -147.8f),
            };
            for (int r = 0; r < wallTireRacksAlongX.Length; r++)
            {
                Vector3 rp = wallTireRacksAlongX[r];
                if (f == 0 && rp.z < -145f)
                {
                    continue; // Keep South roll-up service bay doors clear on ground floor
                }

                if (!IsPass3SpotClear(rp.x, rp.z, f, 2.2f, 2.4f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P3_WallTireX_F{f}_{r}_Col", geomParent, rp + new Vector3(0f, 1.18f, 0f), new Vector3(6.28f, 2.36f, 0.96f));
                BuildOpenTireRackVisuals(propsParent, $"P3_WallTireX_F{f}_{r}", rp, 6.2f, alongZ: false, m, ref stats);
            }

            // D. Parked Customer / Service Cars in Apron Stalls (placed clear of new East lift bay row at X=162.5!)
            Vector3[] apronCars =
            {
                new Vector3(162.5f, fy, -138.0f),
                new Vector3(162.5f, fy, -66.5f),
                new Vector3(192.5f, fy, -124.0f),
                new Vector3(145.5f, fy, -144.5f),
            };
            float[] apronYaws = { 0f, 180f, -90f, 90f };
            for (int c = 0; c < apronCars.Length; c++)
            {
                Vector3 cp = apronCars[c];
                if (f == 0 && c == 3)
                {
                    continue; // Keep ground-floor South roll-up door clear
                }

                if (!IsPass3SpotClear(cp.x, cp.z, f, 2.8f, 3.0f))
                {
                    continue;
                }

                bool alongX = Mathf.Abs(Mathf.Sin(apronYaws[c] * Mathf.Deg2Rad)) > 0.5f;
                Vector3 colSize = alongX ? new Vector3(4.7f, 1.6f, 2.1f) : new Vector3(2.1f, 1.6f, 4.7f);
                CreateInvisibleNavBlocker($"P3_AutoApronCarCol_F{f}_{c}", geomParent, cp + new Vector3(0f, 0.80f, 0f), colSize);
                CreateInvisibleBlocker($"P3_AutoApronCarClip_F{f}_{c}", geomParent, cp + new Vector3(0f, 4.35f, 0f), new Vector3(colSize.x, 5.2f, colSize.z));

                // Painted white stall box under apron service car
                CreateVisualBox($"P3_AutoApronStall_F{f}_{c}", propsParent, cp + new Vector3(0f, 0.02f, 0f), new Vector3(colSize.x + 0.9f, 0.02f, colSize.z + 0.9f), palette.ServiceFloor);
                BuildLowPolyCarVisuals(
                    propsParent,
                    $"P3_AutoApronCar_F{f}_{c}",
                    cp,
                    apronYaws[c],
                    4.65f,
                    2.05f,
                    isSuv: (c + f) % 2 == 1,
                    paintMat: m.CarPaintColors[carColor % m.CarPaintColors.Length],
                    m: m,
                    palette: palette);
                carColor++;
                stats.AutoCenterApronCars++;
            }

            // E. Mechanics' Workbenches, Diagnostic Carts, Extra Tool Chests & Parts Counter Monitors
            Vector3[] benchPos =
            {
                new Vector3(174.5f, fy, -104.5f),
                new Vector3(154.0f, fy, -66.0f),
                new Vector3(195.5f, fy, -78.0f),
                new Vector3(195.5f, fy, -85.0f),
            };
            for (int wb = 0; wb < benchPos.Length; wb++)
            {
                Vector3 bp = benchPos[wb];
                if (!IsPass3SpotClear(bp.x, bp.z, f, 2.0f, 2.2f))
                {
                    continue;
                }

                CreateInvisibleNavBlocker($"P3_AutoBenchCol_F{f}_{wb}", geomParent, bp + new Vector3(0f, 0.50f, 0f), new Vector3(2.8f, 1.0f, 0.95f));
                CreateVisualBox($"P3_AutoBenchTop_F{f}_{wb}", propsParent, bp + new Vector3(0f, 0.92f, 0f), new Vector3(2.75f, 0.12f, 0.92f), m.BowlingMaple);
                CreateVisualBox($"P3_AutoBenchLegL_F{f}_{wb}", propsParent, bp + new Vector3(-1.25f, 0.44f, 0f), new Vector3(0.14f, 0.88f, 0.84f), m.RackSteelBlue);
                CreateVisualBox($"P3_AutoBenchLegR_F{f}_{wb}", propsParent, bp + new Vector3(1.25f, 0.44f, 0f), new Vector3(0.14f, 0.88f, 0.84f), m.RackSteelBlue);
                CreateVisualBox($"P3_AutoBenchShelf_F{f}_{wb}", propsParent, bp + new Vector3(0f, 0.28f, 0f), new Vector3(2.45f, 0.08f, 0.78f), palette.BrushedSteel);
                CreateVisualBox($"P3_AutoBenchVise_F{f}_{wb}", propsParent, bp + new Vector3(-0.92f, 1.08f, 0.26f), new Vector3(0.32f, 0.24f, 0.34f), m.ToolChestRed);
                stats.AutoCenterShopEquipment++;

                // Pair a rolling tool chest right next to each workbench
                Vector3 tcPos = bp + new Vector3(2.15f, 0f, 0f);
                if (IsPass3SpotClear(tcPos.x, tcPos.z, f, 1.8f, 2.0f) && tcPos.x < 198.5f)
                {
                    BuildRollingToolChest(geomParent, propsParent, $"P3_ToolChest_Bench_F{f}_{wb}", tcPos, 0f, m, palette);
                    stats.AutoCenterToolChests++;
                }
            }

            // Parts Desk Counter Monitors (on existing Auto_PartsDesk_F* at 189, fy, -80)
            CreateVisualBox($"P3_AutoDeskMonA_F{f}", propsParent, new Vector3(187.5f, fy + 1.38f, -80.0f), new Vector3(0.62f, 0.46f, 0.10f), palette.DarkTrim);
            CreateVisualBox($"P3_AutoDeskScrA_F{f}", propsParent, new Vector3(187.5f, fy + 1.38f, -79.93f), new Vector3(0.54f, 0.38f, 0.04f), palette.PlayDeckCyan);
            CreateVisualBox($"P3_AutoDeskMonB_F{f}", propsParent, new Vector3(190.5f, fy + 1.38f, -80.0f), new Vector3(0.62f, 0.46f, 0.10f), palette.DarkTrim);
            CreateVisualBox($"P3_AutoDeskScrB_F{f}", propsParent, new Vector3(190.5f, fy + 1.38f, -79.93f), new Vector3(0.54f, 0.38f, 0.04f), palette.PlayDeckCyan);
            stats.AutoCenterShopEquipment += 2;
        }
    }

    // =========================================================================
    // Shared Composite Prop Builders (Low-Poly Car, Tool Chest, Open Tire Rack)
    // =========================================================================
    private static void BuildLowPolyCarVisuals(
        Transform parent,
        string name,
        Vector3 floorCenter,
        float yawDegrees,
        float length,
        float width,
        bool isSuv,
        Material paintMat,
        LeisureAutoMaterials m,
        MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
        float bodyH = isSuv ? 0.68f : 0.56f;
        float bodyY = 0.28f + bodyH * 0.5f;
        float cabinLen = isSuv ? length * 0.64f : length * 0.48f;
        float cabinH = isSuv ? 0.66f : 0.54f;
        float cabinZOff = isSuv ? -length * 0.08f : -length * 0.05f;
        float cabinY = 0.28f + bodyH + cabinH * 0.46f;

        // 1. Lower painted chassis body
        CreateVisualRotatedBox(name + "_Body", parent, floorCenter + rot * new Vector3(0f, bodyY, 0f), new Vector3(width, bodyH, length), rot, paintMat);

        // 2. Dark front & rear bumpers + silver grille bar
        CreateVisualRotatedBox(name + "_BumpF", parent, floorCenter + rot * new Vector3(0f, 0.34f, length * 0.5f + 0.02f), new Vector3(width * 0.96f, 0.24f, 0.14f), rot, palette.DarkTrim);
        CreateVisualRotatedBox(name + "_BumpR", parent, floorCenter + rot * new Vector3(0f, 0.34f, -length * 0.5f - 0.02f), new Vector3(width * 0.96f, 0.24f, 0.14f), rot, palette.DarkTrim);
        CreateVisualRotatedBox(name + "_Grille", parent, floorCenter + rot * new Vector3(0f, 0.56f, length * 0.5f + 0.02f), new Vector3(width * 0.48f, 0.18f, 0.06f), rot, m.CarRimSilver);

        // 3. Tapered cabin glass band + painted roof cap
        CreateVisualRotatedBox(name + "_Glass", parent, floorCenter + rot * new Vector3(0f, cabinY, cabinZOff), new Vector3(width * 0.86f, cabinH, cabinLen), rot, m.CarWindowTint);
        CreateVisualRotatedBox(name + "_Roof", parent, floorCenter + rot * new Vector3(0f, cabinY + cabinH * 0.5f + 0.03f, cabinZOff), new Vector3(width * 0.82f, 0.10f, cabinLen * 0.90f), rot, paintMat);

        // 4. Glowing warm headlights (front +Z) & red taillights (rear -Z)
        for (int side = -1; side <= 1; side += 2)
        {
            float lx = side * (width * 0.36f);
            CreateVisualRotatedBox($"{name}_HeadL_{side}", parent, floorCenter + rot * new Vector3(lx, 0.62f, length * 0.5f + 0.03f), new Vector3(0.38f, 0.16f, 0.06f), rot, m.CarHeadlightGlow);
            CreateVisualRotatedBox($"{name}_TailL_{side}", parent, floorCenter + rot * new Vector3(lx, 0.64f, -length * 0.5f - 0.03f), new Vector3(0.42f, 0.16f, 0.06f), rot, m.CarTaillightRed);
        }

        // 5. Four dark cylindrical wheels + silver hubcaps
        float wheelZ = length * 0.31f;
        float wheelX = width * 0.49f;
        Quaternion wheelRot = rot * Quaternion.Euler(0f, 0f, 90f);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 wp = floorCenter + rot * new Vector3(sx * wheelX, 0.36f, sz * wheelZ);
                CreateVisualRotatedCylinder($"{name}_Wheel_{sx}_{sz}", parent, wp, new Vector3(0.70f, 0.14f, 0.70f), wheelRot, m.CarTireRubber);
                Vector3 hp = floorCenter + rot * new Vector3(sx * (wheelX + 0.03f), 0.36f, sz * wheelZ);
                CreateVisualRotatedCylinder($"{name}_Hub_{sx}_{sz}", parent, hp, new Vector3(0.38f, 0.14f, 0.38f), wheelRot, m.CarRimSilver);
            }
        }
    }

    private static void BuildRollingToolChest(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 floorPos,
        float yawDegrees,
        LeisureAutoMaterials m,
        MallPalette palette)
    {
        Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
        bool alongZ = Mathf.Abs(Mathf.Sin(yawDegrees * Mathf.Deg2Rad)) > 0.5f;
        Vector3 colSz = alongZ ? new Vector3(0.74f, 1.36f, 1.34f) : new Vector3(1.34f, 1.36f, 0.74f);
        CreateInvisibleNavBlocker(name + "_Col", geomParent, floorPos + new Vector3(0f, 0.68f, 0f), colSz);

        // Red steel cabinet body + top chest + black rubber work mat
        CreateVisualRotatedBox(name + "_Lower", propsParent, floorPos + rot * new Vector3(0f, 0.50f, 0f), new Vector3(1.25f, 0.84f, 0.66f), rot, m.ToolChestRed);
        CreateVisualRotatedBox(name + "_Upper", propsParent, floorPos + rot * new Vector3(0f, 1.12f, -0.04f), new Vector3(1.18f, 0.42f, 0.54f), rot, m.ToolChestRed);
        CreateVisualRotatedBox(name + "_TopMat", propsParent, floorPos + rot * new Vector3(0f, 0.93f, 0f), new Vector3(1.27f, 0.04f, 0.68f), rot, palette.DarkTrim);
        CreateVisualRotatedBox(name + "_Handle", propsParent, floorPos + rot * new Vector3(0.68f, 0.84f, 0f), new Vector3(0.10f, 0.08f, 0.52f), rot, palette.BrushedSteel);

        // 5 horizontal brushed-aluminum drawer handles across front face
        for (int d = 0; d < 5; d++)
        {
            float dy = 0.22f + d * 0.155f;
            CreateVisualRotatedBox($"{name}_Pull_{d}", propsParent, floorPos + rot * new Vector3(0f, dy, 0.34f), new Vector3(1.06f, 0.045f, 0.04f), rot, palette.BrushedSteel);
        }

        // 4 dark caster wheels
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                CreateVisualRotatedBox($"{name}_Cast_{sx}_{sz}", propsParent, floorPos + rot * new Vector3(sx * 0.50f, 0.06f, sz * 0.24f), new Vector3(0.10f, 0.12f, 0.10f), rot, palette.DarkTrim);
            }
        }
    }

    private static void BuildOpenTireRackVisuals(
        Transform propsParent,
        string name,
        Vector3 floorCenter,
        float length,
        bool alongZ,
        LeisureAutoMaterials m,
        ref Pass3PlacementStats stats)
    {
        float yaw = alongZ ? 0f : 90f;
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        const float rackH = 2.35f;
        const float depth = 0.88f;

        // Open blue vertical steel uprights (3 frames)
        for (int p = 0; p < 3; p++)
        {
            float lz = Mathf.Lerp(-length * 0.48f, length * 0.48f, p * 0.5f);
            CreateVisualRotatedBox($"{name}_PostA_{p}", propsParent, floorCenter + rot * new Vector3(-depth * 0.45f, rackH * 0.5f, lz), new Vector3(0.10f, rackH, 0.10f), rot, m.RackSteelBlue);
            CreateVisualRotatedBox($"{name}_PostB_{p}", propsParent, floorCenter + rot * new Vector3(depth * 0.45f, rackH * 0.5f, lz), new Vector3(0.10f, rackH, 0.10f), rot, m.RackSteelBlue);
            CreateVisualRotatedBox($"{name}_Tie_{p}", propsParent, floorCenter + rot * new Vector3(0f, rackH - 0.06f, lz), new Vector3(depth, 0.09f, 0.09f), rot, m.RackSteelBlue);
        }

        // 3 horizontal orange tire-cradle rail tiers loaded with rows of upright dark rubber tires!
        float[] railYs = { 0.42f, 1.24f, 2.04f };
        int tiresPerTier = Mathf.Max(4, Mathf.FloorToInt((length - 0.4f) / 0.46f));
        Quaternion tireRot = rot * Quaternion.Euler(90f, 0f, 0f);

        for (int t = 0; t < railYs.Length; t++)
        {
            float ry = railYs[t];
            CreateVisualRotatedBox($"{name}_RailA_{t}", propsParent, floorCenter + rot * new Vector3(-0.28f, ry, 0f), new Vector3(0.08f, 0.10f, length), rot, m.RackBeamOrange);
            CreateVisualRotatedBox($"{name}_RailB_{t}", propsParent, floorCenter + rot * new Vector3(0.28f, ry, 0f), new Vector3(0.08f, 0.10f, length), rot, m.RackBeamOrange);

            for (int k = 0; k < tiresPerTier; k++)
            {
                // Leave occasional 1-tire gap on top tier for authentic lived-in workshop look
                if (t == 2 && (k % 5 == 3))
                {
                    continue;
                }

                float tz = -length * 0.44f + (k + 0.5f) * ((length * 0.88f) / tiresPerTier);
                Vector3 tp = floorCenter + rot * new Vector3(0f, ry + 0.34f, tz);
                CreateVisualRotatedCylinder($"{name}_Tire_{t}_{k}", propsParent, tp, new Vector3(0.72f, 0.15f, 0.72f), tireRot, m.CarTireRubber);
                CreateVisualRotatedCylinder($"{name}_Rim_{t}_{k}", propsParent, tp, new Vector3(0.32f, 0.16f, 0.32f), tireRot, m.CarRimSilver);
                stats.AutoCenterIndividualTires++;
            }
        }

        stats.AutoCenterTireRacks++;
    }

    private static void AddSuspendedDoubleSidedSign(
        Transform propsParent,
        Transform signParent,
        string name,
        string label,
        Vector3 pos,
        float ceilingY,
        float yawDegrees,
        float width,
        float height,
        Material accentMat,
        Material backingMat,
        Material rodMat,
        TMP_FontAsset signFont)
    {
        Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
        float rodBottom = pos.y + height * 0.5f + 0.08f;
        float rodH = Mathf.Max(0.4f, ceilingY - rodBottom);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 rodPos = pos + rot * new Vector3(side * (width * 0.36f), height * 0.5f + 0.08f + rodH * 0.5f, 0f);
            CreateVisualCylinder($"{name}_Rod_{side}", propsParent, rodPos, new Vector3(0.08f, rodH * 0.5f, 0.08f), rodMat);
        }

        GameObject root = new GameObject(name);
        root.transform.SetParent(signParent, false);
        root.transform.position = pos;
        root.transform.rotation = rot;

        CreateLocalVisualBox("Backing", root.transform, Vector3.zero, new Vector3(width, height, 0.18f), backingMat);
        CreateLocalVisualBox("AccentTop", root.transform, new Vector3(0f, height * 0.5f + 0.06f, 0f), new Vector3(width + 0.12f, 0.12f, 0.22f), accentMat);
        CreateLocalVisualBox("AccentBot", root.transform, new Vector3(0f, -(height * 0.5f + 0.06f), 0f), new Vector3(width + 0.12f, 0.12f, 0.22f), accentMat);

        for (int side = -1; side <= 1; side += 2)
        {
            GameObject textGo = new GameObject(side > 0 ? "Label_Front" : "Label_Back");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, side * 0.12f);
            textGo.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            if (signFont != null)
            {
                tmp.font = signFont;
            }

            tmp.text = label;
            tmp.fontSize = 5.6f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            tmp.rectTransform.sizeDelta = new Vector2(width - 0.35f, height - 0.12f);
        }
    }

    private static GameObject CreateVisualRotatedCylinder(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Quaternion rotation,
        Material material)
    {
        GameObject go = CreateVisualCylinder(name, parent, position, scale, material);
        go.transform.rotation = rotation;
        return go;
    }

    // =========================================================================
    // Tight Spatial Exclusion Guard (Spawns, Capture Cameras)
    // =========================================================================
    private static readonly Vector3[] Pass3CameraKeepouts =
    {
        new Vector3(54.5f, 7.0f, 46.0f),     // 07 Cinema
        new Vector3(-44.0f, 0.0f, -32.5f),   // 08 Arcade
        new Vector3(48.8f, 0.0f, -29.5f),    // 09 Garage
        new Vector3(-142.0f, 0.0f, -66.0f),  // 18 KidsPlay
        new Vector3(-111.0f, 0.0f, -130.5f), // 22 Bowling
        new Vector3(154.0f, 0.0f, -131.0f),  // 24 AutoCenter
    };

    private static bool IsPass3SpotClear(float x, float z, int floorIndex, float spawnMargin, float camMargin)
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

        for (int i = 0; i < Pass3CameraKeepouts.Length; i++)
        {
            Vector3 c = Pass3CameraKeepouts[i];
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

        return true;
    }

    private static bool IsClearOfSpawnArray(EvadeMallSpawnDef[] spawns, float x, float z, int floorIndex, float radiusSq)
    {
        for (int i = 0; i < spawns.Length; i++)
        {
            EvadeMallSpawnDef sp = spawns[i];
            if (sp.FloorIndex != floorIndex)
            {
                continue;
            }

            float dx = x - sp.X;
            float dz = z - sp.Z;
            if (dx * dx + dz * dz < radiusSq)
            {
                return false;
            }
        }

        return true;
    }

    // =========================================================================
    // Procedural 1:1 Framed Textures (Posters, Arcade CRT, Bowling Scoreboard)
    // =========================================================================
    private static Color32[] BuildMoviePosterAPixels(int size)
    {
        // Retro Sci-Fi Space Poster (deep midnight sky, ringed cyan planet, golden title bar)
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                Color col = Color.Lerp(new Color(0.06f, 0.08f, 0.22f), new Color(0.14f, 0.06f, 0.28f), v);

                // Stars
                if (Hash2D(x / 2, y / 2, 701) > 0.992f)
                {
                    col = new Color(0.95f, 0.96f, 1.0f);
                }

                // Glowing planet disc
                float dx = u - 0.50f;
                float dy = v - 0.54f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r < 0.24f)
                {
                    float shade = Mathf.Clamp01(0.55f + (dx + dy) * 2.1f);
                    col = Color.Lerp(new Color(0.12f, 0.45f, 0.78f), new Color(0.55f, 0.92f, 0.98f), shade);
                }
                else if (Mathf.Abs(dy * 3.2f - dx * 0.65f) < 0.055f && r > 0.22f && r < 0.40f)
                {
                    col = new Color(0.96f, 0.76f, 0.30f);
                }

                // Bold top title banner + bottom credits block + border
                if (v > 0.80f && v < 0.92f && u > 0.12f && u < 0.88f)
                {
                    bool letterBand = ((x / 12) % 2 == 0) && (v > 0.83f && v < 0.89f);
                    col = letterBand ? new Color(0.98f, 0.86f, 0.24f) : new Color(0.12f, 0.08f, 0.22f);
                }
                else if (v > 0.08f && v < 0.16f && u > 0.18f && u < 0.82f && (y % 6 < 3))
                {
                    col = new Color(0.75f, 0.80f, 0.90f);
                }

                if (x < 6 || x >= size - 6 || y < 6 || y >= size - 6)
                {
                    col = new Color(0.88f, 0.74f, 0.32f);
                }

                pixels[y * size + x] = col;
            }
        }

        return pixels;
    }

    private static Color32[] BuildMoviePosterBPixels(int size)
    {
        // Sunset Action Poster (fiery gradient, bold sun disc, dark city skyline, crimson header)
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                Color col = Color.Lerp(new Color(0.86f, 0.22f, 0.26f), new Color(0.98f, 0.76f, 0.24f), Mathf.Clamp01(v * 1.1f));

                float dx = u - 0.50f;
                float dy = v - 0.48f;
                if (dx * dx + dy * dy < 0.055f && ((y / 8) % 2 == 0 || v > 0.50f))
                {
                    col = new Color(1.0f, 0.95f, 0.72f);
                }

                // Skyline silhouette
                float buildingH = 0.22f + Hash2D(x / 18, 1, 733) * 0.24f;
                if (v < buildingH)
                {
                    bool litWin = ((x % 10) > 3 && (x % 10) < 7 && (y % 12) > 4 && (y % 12) < 8 && Hash2D(x / 10, y / 12, 743) > 0.65f);
                    col = litWin ? new Color(0.98f, 0.86f, 0.40f) : new Color(0.10f, 0.08f, 0.14f);
                }

                if (v > 0.78f && v < 0.92f && u > 0.10f && u < 0.90f)
                {
                    bool stripe = ((x / 14) % 2 == 0) && v > 0.81f && v < 0.89f;
                    col = stripe ? new Color(0.98f, 0.96f, 0.92f) : new Color(0.54f, 0.10f, 0.14f);
                }

                if (x < 6 || x >= size - 6 || y < 6 || y >= size - 6)
                {
                    col = new Color(0.16f, 0.12f, 0.16f);
                }

                pixels[y * size + x] = col;
            }
        }

        return pixels;
    }

    private static Color32[] BuildMoviePosterCPixels(int size)
    {
        // Midnight Corridor Thriller Poster (neon teal/magenta perspective lines + bold title)
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float cx = Mathf.Abs(u - 0.5f);
                float cy = Mathf.Abs(v - 0.46f);
                float d = Mathf.Max(cx, cy);
                bool neonRing = (Mathf.FloorToInt(d * 18f) % 2 == 0) && d > 0.08f && d < 0.44f;

                Color col = neonRing
                    ? Color.Lerp(new Color(0.14f, 0.86f, 0.82f), new Color(0.92f, 0.24f, 0.62f), v)
                    : new Color(0.07f, 0.09f, 0.13f);

                if (v > 0.80f && v < 0.92f && u > 0.10f && u < 0.90f)
                {
                    bool bar = ((x / 10) % 2 == 0) && v > 0.83f && v < 0.89f;
                    col = bar ? new Color(0.24f, 0.94f, 0.88f) : new Color(0.08f, 0.10f, 0.14f);
                }

                if (x < 6 || x >= size - 6 || y < 6 || y >= size - 6)
                {
                    col = new Color(0.84f, 0.22f, 0.42f);
                }

                pixels[y * size + x] = col;
            }
        }

        return pixels;
    }

    private static Color32[] BuildArcadeScreenPixels(int size)
    {
        // Classic glowing retro arcade CRT attract screen (maze walls, score bar, bright pixel sprites)
        Color32[] pixels = new Color32[size * size];
        int cell = size / 16;

        for (int y = 0; y < size; y++)
        {
            int gy = y / cell;
            bool scanline = (y % 4 == 0);
            for (int x = 0; x < size; x++)
            {
                int gx = x / cell;
                Color col = new Color(0.04f, 0.05f, 0.12f);

                // Top glowing high-score bar
                if (gy >= 14)
                {
                    col = ((gx % 3) == 0) ? new Color(0.98f, 0.86f, 0.20f) : new Color(0.16f, 0.88f, 0.96f);
                }
                else if (gy == 1 || gy == 13 || gx == 1 || gx == 14)
                {
                    // Outer neon blue maze border
                    col = new Color(0.18f, 0.42f, 0.96f);
                }
                else if ((gy == 5 || gy == 9) && gx > 3 && gx < 12 && gx != 7 && gx != 8)
                {
                    // Inner cyan maze walls
                    col = new Color(0.16f, 0.80f, 0.92f);
                }
                else if ((gx == 4 || gx == 7 || gx == 10) && gy == 11)
                {
                    // Alien invader sprites (magenta & lime)
                    col = (gx == 7) ? new Color(0.32f, 0.96f, 0.40f) : new Color(0.96f, 0.26f, 0.78f);
                }
                else if (gx == 8 && gy == 3)
                {
                    // Player ship (bright yellow)
                    col = new Color(0.98f, 0.90f, 0.24f);
                }
                else if ((gx % 2 == 0) && (gy % 2 == 0) && gx > 1 && gx < 14 && gy > 1 && gy < 13)
                {
                    // Glowing maze pellets
                    int lx = x % cell;
                    int ly = y % cell;
                    if (lx > cell / 3 && lx < (cell * 2) / 3 && ly > cell / 3 && ly < (cell * 2) / 3)
                    {
                        col = new Color(0.98f, 0.84f, 0.56f);
                    }
                }

                if (scanline)
                {
                    col *= 0.82f;
                }

                pixels[y * size + x] = col;
            }
        }

        return pixels;
    }

    private static Color32[] BuildBowlingScorePixels(int size)
    {
        // Glowing dark-blue CRT bowling scoreboard (header bar + 4 player rows x 10 frame boxes)
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                Color col = new Color(0.06f, 0.14f, 0.34f);

                // Top cyan/yellow lane header band
                if (v > 0.82f)
                {
                    col = (u < 0.25f || u > 0.75f) ? new Color(0.96f, 0.78f, 0.18f) : new Color(0.14f, 0.62f, 0.88f);
                }
                else if (v > 0.10f)
                {
                    int row = Mathf.FloorToInt((v - 0.10f) / 0.18f);
                    float rv = ((v - 0.10f) % 0.18f) / 0.18f;
                    int frame = Mathf.FloorToInt(u * 11f);
                    float fu = (u * 11f) % 1f;

                    bool gridLine = rv < 0.08f || rv > 0.92f || fu < 0.08f || fu > 0.92f;
                    if (gridLine)
                    {
                        col = new Color(0.32f, 0.78f, 0.96f);
                    }
                    else if (frame == 0)
                    {
                        // Player name block
                        col = (row % 2 == 0) ? new Color(0.94f, 0.42f, 0.50f) : new Color(0.24f, 0.82f, 0.74f);
                    }
                    else if (frame <= 8 && rv > 0.28f && rv < 0.74f && fu > 0.28f && fu < 0.72f)
                    {
                        // Glowing yellow strike / spare score glyphs
                        bool strike = ((row * 5 + frame * 3) % 4 == 0);
                        col = strike ? new Color(0.98f, 0.88f, 0.24f) : new Color(0.88f, 0.94f, 0.98f);
                    }
                }
                else
                {
                    // Bottom status ticker
                    col = new Color(0.12f, 0.24f, 0.48f);
                }

                pixels[y * size + x] = col;
            }
        }

        return pixels;
    }

    private static Color32[] BuildCinemaProjectedFramePixels(int size)
    {
        // Widescreen retro-cinema projected sunset skyline frame with letterbox bars & soft projector vignette
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                Color col;

                // Subtle widescreen letterbox bars top & bottom
                if (v < 0.09f || v > 0.91f)
                {
                    col = new Color(0.05f, 0.05f, 0.07f);
                }
                else
                {
                    float skyT = Mathf.Clamp01((v - 0.34f) / 0.57f);
                    // Sunset gradient: deep violet-indigo zenith -> warm coral-amber horizon
                    col = Color.Lerp(new Color(0.96f, 0.54f, 0.30f), new Color(0.14f, 0.16f, 0.38f), skyT);

                    // Glowing sunset disc near center-horizon
                    float sdx = (u - 0.50f) * 1.45f;
                    float sdy = v - 0.44f;
                    float sr = Mathf.Sqrt(sdx * sdx + sdy * sdy);
                    if (sr < 0.19f)
                    {
                        float sunGlow = Mathf.Clamp01(1f - sr / 0.19f);
                        col = Color.Lerp(col, new Color(1.00f, 0.92f, 0.62f), 0.72f + 0.28f * sunGlow);
                    }
                    else if (sr < 0.34f)
                    {
                        float halo = Mathf.Clamp01(1f - (sr - 0.19f) / 0.15f);
                        col = Color.Lerp(col, new Color(1.00f, 0.70f, 0.40f), halo * 0.45f);
                    }

                    // Distant mountain ridge silhouette
                    float mtnH = 0.33f + 0.09f * Mathf.Sin(u * 9.5f) + 0.05f * Mathf.Cos(u * 21.0f);
                    if (v < mtnH && v >= 0.26f)
                    {
                        col = new Color(0.16f, 0.12f, 0.26f);
                    }

                    // Retro skyline buildings + lit windows along the horizon
                    int bldIdx = Mathf.FloorToInt(u * 18f);
                    float bldH = 0.28f + 0.14f * Hash2D(bldIdx, 3, 919);
                    float bu = (u * 18f) % 1f;
                    if (v < bldH && v >= 0.24f && bu > 0.10f && bu < 0.90f)
                    {
                        col = new Color(0.08f, 0.08f, 0.15f);
                        int wx = Mathf.FloorToInt(bu * 6f);
                        int wy = Mathf.FloorToInt(v * 40f);
                        if (Hash2D(bldIdx * 7 + wx, wy, 409) > 0.72f)
                        {
                            col = new Color(0.98f, 0.86f, 0.48f);
                        }
                    }

                    // Reflective twilight water foreground with shimmering sun path
                    if (v < 0.26f)
                    {
                        float wt = Mathf.Clamp01((v - 0.09f) / 0.17f);
                        col = Color.Lerp(new Color(0.07f, 0.09f, 0.20f), new Color(0.28f, 0.20f, 0.34f), wt);
                        float reflWidth = 0.04f + 0.12f * wt;
                        if (Mathf.Abs(u - 0.50f) < reflWidth && ((y / 3) % 2 == 0))
                        {
                            col = Color.Lerp(col, new Color(1.00f, 0.78f, 0.42f), 0.70f);
                        }
                    }

                    // Soft film-projector corner vignette
                    float vdx = (u - 0.5f) * 1.4f;
                    float vdy = (v - 0.5f) * 1.4f;
                    float vig = Mathf.Clamp01(1f - (vdx * vdx + vdy * vdy) * 0.45f);
                    col = new Color(col.r * vig, col.g * vig, col.b * vig, 1f);
                }

                pixels[y * size + x] = col;
            }
        }

        return pixels;
    }
}
#endif
