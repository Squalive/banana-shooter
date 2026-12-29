using System;
using System.Collections.Generic;

namespace Evade
{
    public static partial class EvadeMallLayout
    {
        // Expansion ring concourse boundaries wrapping the 216x176 core out to 400x300
        public const float RingOuterWestX = -128f;
        public const float RingOuterEastX = 128f;
        public const float RingOuterSouthZ = -104f;
        public const float RingOuterNorthZ = 104f;

        // 14 expansion zones partitioning the exact 81,984 m^2 outer ring around the 216x176 core (400x300 total)
        public static readonly EvadeMallZoneDef[] ExpansionZones =
        {
            // Looping 3-floor Ring Concourse wrapping the core (20m wide W/E, 16m wide N/S)
            new EvadeMallZoneDef(EvadeMallZoneId.NorthRingConcourse, "North Ring Concourse", "NORTH RING", new EvadeMallRect(RingOuterWestX, RingOuterEastX, CoreHalfDepthZ, RingOuterNorthZ), ExpansionCeilingY, 3, 0.72f, 0.80f, 0.90f, 0.84f, 0.90f, 0.98f),
            new EvadeMallZoneDef(EvadeMallZoneId.SouthRingConcourse, "South Ring Concourse", "SOUTH RING", new EvadeMallRect(RingOuterWestX, RingOuterEastX, RingOuterSouthZ, -CoreHalfDepthZ), ExpansionCeilingY, 3, 0.72f, 0.80f, 0.90f, 0.84f, 0.90f, 0.98f),
            new EvadeMallZoneDef(EvadeMallZoneId.WestRingConcourse, "West Ring Concourse", "WEST RING", new EvadeMallRect(RingOuterWestX, -CoreHalfWidthX, -CoreHalfDepthZ, CoreHalfDepthZ), ExpansionCeilingY, 3, 0.72f, 0.80f, 0.90f, 0.84f, 0.90f, 0.98f),
            new EvadeMallZoneDef(EvadeMallZoneId.EastRingConcourse, "East Ring Concourse", "EAST RING", new EvadeMallRect(CoreHalfWidthX, RingOuterEastX, -CoreHalfDepthZ, CoreHalfDepthZ), ExpansionCeilingY, 3, 0.72f, 0.80f, 0.90f, 0.84f, 0.90f, 0.98f),

            // West Wings (X: -200..-128, Z: -150..150)
            new EvadeMallZoneDef(EvadeMallZoneId.NordicWarehouse, "Nordic Warehouse", "NORDIC WAREHOUSE", new EvadeMallRect(-HalfWidthX, RingOuterWestX, 60f, HalfDepthZ), ExpansionCeilingY, 3, 0.22f, 0.48f, 0.84f, 0.86f, 0.90f, 0.88f),
            new EvadeMallZoneDef(EvadeMallZoneId.WestCourt, "West Court", "WEST COURT", new EvadeMallRect(-HalfWidthX, RingOuterWestX, -30f, 60f), ExpansionVaultCeilingY, 3, 0.62f, 0.82f, 0.96f, 0.82f, 0.88f, 0.96f),
            new EvadeMallZoneDef(EvadeMallZoneId.KidsPlayZone, "Kids Play Zone", "KIDS PLAY ZONE", new EvadeMallRect(-HalfWidthX, RingOuterWestX, -HalfDepthZ, -30f), ExpansionVaultCeilingY, 3, 0.88f, 0.34f, 0.78f, 0.72f, 0.52f, 1.00f),

            // North Wings (X: -128..128, Z: 104..150)
            new EvadeMallZoneDef(EvadeMallZoneId.Supermarket, "Supermarket Food Hall", "SUPERMARKET & FOOD HALL", new EvadeMallRect(RingOuterWestX, 0f, RingOuterNorthZ, HalfDepthZ), ExpansionCeilingY, 3, 0.94f, 0.68f, 0.26f, 1.00f, 0.90f, 0.72f),
            new EvadeMallZoneDef(EvadeMallZoneId.BotanicalPlaza, "Botanical Plaza", "BOTANICAL PLAZA", new EvadeMallRect(0f, RingOuterEastX, RingOuterNorthZ, HalfDepthZ), ExpansionVaultCeilingY, 3, 0.36f, 0.78f, 0.48f, 0.78f, 0.96f, 0.84f),

            // East Wings (X: 128..200, Z: -150..150)
            new EvadeMallZoneDef(EvadeMallZoneId.EastCourt, "East Court", "EAST COURT", new EvadeMallRect(RingOuterEastX, HalfWidthX, 60f, HalfDepthZ), ExpansionVaultCeilingY, 3, 0.62f, 0.82f, 0.96f, 0.82f, 0.88f, 0.96f),
            new EvadeMallZoneDef(EvadeMallZoneId.EastAnchorStore, "East Anchor Department Store", "EAST ANCHOR STORE", new EvadeMallRect(RingOuterEastX, HalfWidthX, -60f, 60f), ExpansionCeilingY, 3, 0.74f, 0.30f, 0.38f, 1.00f, 0.94f, 0.84f),
            new EvadeMallZoneDef(EvadeMallZoneId.AutoCenter, "Auto Center", "AUTO CENTER", new EvadeMallRect(RingOuterEastX, HalfWidthX, -HalfDepthZ, -60f), ExpansionCeilingY, 3, 0.82f, 0.64f, 0.22f, 0.86f, 0.90f, 0.88f),

            // South Wings (X: -128..128, Z: -150..-104)
            new EvadeMallZoneDef(EvadeMallZoneId.BowlingAlley, "Bowling & Leisure Hall", "BOWLING & LEISURE", new EvadeMallRect(RingOuterWestX, 0f, -HalfDepthZ, RingOuterSouthZ), ExpansionCeilingY, 3, 0.38f, 0.64f, 0.96f, 0.62f, 0.78f, 1.00f),
            new EvadeMallZoneDef(EvadeMallZoneId.SouthLoadingHub, "South Transit & Loading Hub", "SOUTH TRANSIT HUB", new EvadeMallRect(0f, RingOuterEastX, -HalfDepthZ, RingOuterSouthZ), ExpansionCeilingY, 3, 0.78f, 0.56f, 0.26f, 0.86f, 0.90f, 0.88f),
        };

        // 4 open 3-story skylight voids inside the vaulted expansion courts & playzone (cut through L2 & L3)
        public static readonly EvadeMallRect[] ExpansionSkylightVoids =
        {
            new EvadeMallRect(-180f, -148f, -4f, 34f),     // WestCourt 32x38m open atrium
            new EvadeMallRect(-180f, -148f, -112f, -68f),  // KidsPlayZone 32x44m open skylight void
            new EvadeMallRect(148f, 180f, 86f, 124f),      // EastCourt 32x38m open atrium
            new EvadeMallRect(40f, 88f, 117f, 137f),       // BotanicalPlaza 48x20m open skylight void
        };

        // 20 wide ramps (6.0m wide, 18.0m run, 7.0m rise => 21.25 deg <= 25 deg) connecting all 3 floors across the expansion
        public static readonly EvadeMallRampDef[] ExpansionRamps =
        {
            // Ring Concourse ramps (4 pairs around the loop: 0->7 and 7->14)
            new EvadeMallRampDef("ExpRamp_NorthRing_0to1", EvadeMallZoneId.NorthRingConcourse, -28f, 96f, -10f, 96f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_NorthRing_1to2", EvadeMallZoneId.NorthRingConcourse, 10f, 96f, 28f, 96f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_SouthRing_0to1", EvadeMallZoneId.SouthRingConcourse, 28f, -96f, 10f, -96f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_SouthRing_1to2", EvadeMallZoneId.SouthRingConcourse, -10f, -96f, -28f, -96f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_WestRing_0to1", EvadeMallZoneId.WestRingConcourse, -118f, 12f, -118f, 30f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_WestRing_1to2", EvadeMallZoneId.WestRingConcourse, -118f, -16f, -118f, -34f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_EastRing_0to1", EvadeMallZoneId.EastRingConcourse, 118f, -28f, 118f, -10f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_EastRing_1to2", EvadeMallZoneId.EastRingConcourse, 118f, 10f, 118f, 28f, 6.0f, UpperFloorY, ThirdFloorY),

            // East Anchor Department Store central criss-cross ramps
            new EvadeMallRampDef("ExpRamp_EastAnchor_0to1", EvadeMallZoneId.EastAnchorStore, 155f, 10f, 173f, 10f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_EastAnchor_1to2", EvadeMallZoneId.EastAnchorStore, 173f, -10f, 155f, -10f, 6.0f, UpperFloorY, ThirdFloorY),

            // West Court balcony ramps (clear of central skylight void)
            new EvadeMallRampDef("ExpRamp_WestCourt_0to1", EvadeMallZoneId.WestCourt, -184f, 46f, -166f, 46f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_WestCourt_1to2", EvadeMallZoneId.WestCourt, -166f, -17f, -184f, -17f, 6.0f, UpperFloorY, ThirdFloorY),

            // Kids Play Zone balcony ramps (clear of central skylight void)
            new EvadeMallRampDef("ExpRamp_KidsPlay_0to1", EvadeMallZoneId.KidsPlayZone, -184f, -52f, -166f, -52f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_KidsPlay_1to2", EvadeMallZoneId.KidsPlayZone, -166f, -128f, -184f, -128f, 6.0f, UpperFloorY, ThirdFloorY),

            // East Court balcony ramps (clear of central skylight void)
            new EvadeMallRampDef("ExpRamp_EastCourt_0to1", EvadeMallZoneId.EastCourt, 146f, 73f, 164f, 73f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_EastCourt_1to2", EvadeMallZoneId.EastCourt, 164f, 137f, 146f, 137f, 6.0f, UpperFloorY, ThirdFloorY),

            // Supermarket & Bowling Hall ramps
            new EvadeMallRampDef("ExpRamp_Supermarket_0to1", EvadeMallZoneId.Supermarket, -80f, 127f, -62f, 127f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_Supermarket_1to2", EvadeMallZoneId.Supermarket, -48f, 127f, -30f, 127f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_Bowling_0to1", EvadeMallZoneId.BowlingAlley, -80f, -127f, -62f, -127f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_Bowling_1to2", EvadeMallZoneId.BowlingAlley, -48f, -127f, -30f, -127f, 6.0f, UpperFloorY, ThirdFloorY),

            // Corner wing internal ramps (direct L1->L2->L3 routes inside Nordic, Botanical, SouthHub, AutoCenter)
            new EvadeMallRampDef("ExpRamp_Nordic_0to1", EvadeMallZoneId.NordicWarehouse, -188f, 69f, -170f, 69f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_Nordic_1to2", EvadeMallZoneId.NordicWarehouse, -140f, 69f, -158f, 69f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_Botanical_0to1", EvadeMallZoneId.BotanicalPlaza, 42f, 143f, 60f, 143f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_Botanical_1to2", EvadeMallZoneId.BotanicalPlaza, 68f, 143f, 86f, 143f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_SouthHub_0to1", EvadeMallZoneId.SouthLoadingHub, 36f, -137f, 54f, -137f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_SouthHub_1to2", EvadeMallZoneId.SouthLoadingHub, 74f, -137f, 92f, -137f, 6.0f, UpperFloorY, ThirdFloorY),
            new EvadeMallRampDef("ExpRamp_AutoCenter_0to1", EvadeMallZoneId.AutoCenter, 186f, -88f, 186f, -70f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("ExpRamp_AutoCenter_1to2", EvadeMallZoneId.AutoCenter, 174f, -70f, 174f, -88f, 6.0f, UpperFloorY, ThirdFloorY),
        };

        // Passages opened through the core 216x176 outer walls (X=+-108, Z=+-88) on Floors 0 and 1 (each 10m wide)
        public static readonly float[] CoreWestEastPassageZWest = { -58f, 0f, 56f };
        public static readonly float[] CoreWestEastPassageZEast = { -56f, 0f, 58f };
        public static readonly float[] CoreNorthSouthPassageX = { -68f, 0f, 68f };
        public const float CorePassageWidth = 10f;

        public static readonly EvadeMallPortalDef[] ExpansionPortals = BuildExpansionPortals();

        private static EvadeMallPortalDef MakeExpPortal(
            string name,
            EvadeMallZoneId zoneA,
            EvadeMallZoneId zoneB,
            float centerX,
            float centerZ,
            int floorIndex,
            float width)
        {
            float floorY = floorIndex == 0 ? GroundFloorY : (floorIndex == 1 ? UpperFloorY : ThirdFloorY);
            return new EvadeMallPortalDef(name, zoneA, zoneB, centerX, centerZ, floorIndex, floorY, width, MinDoorwayHeight);
        }

        private static EvadeMallPortalDef[] BuildExpansionPortals()
        {
            List<EvadeMallPortalDef> list = new List<EvadeMallPortalDef>();

            // 1. Core outer wall passages on Floor 0 and Floor 1 (Core BackOfHouse <-> Ring Concourse)
            for (int f = 0; f <= 1; f++)
            {
                for (int i = 0; i < CoreWestEastPassageZWest.Length; i++)
                {
                    list.Add(MakeExpPortal($"CorePass_W_{i}_F{f}", EvadeMallZoneId.BackOfHouse, EvadeMallZoneId.WestRingConcourse, -CoreHalfWidthX, CoreWestEastPassageZWest[i], f, CorePassageWidth));
                }

                for (int i = 0; i < CoreWestEastPassageZEast.Length; i++)
                {
                    list.Add(MakeExpPortal($"CorePass_E_{i}_F{f}", EvadeMallZoneId.BackOfHouse, EvadeMallZoneId.EastRingConcourse, CoreHalfWidthX, CoreWestEastPassageZEast[i], f, CorePassageWidth));
                }

                for (int i = 0; i < CoreNorthSouthPassageX.Length; i++)
                {
                    list.Add(MakeExpPortal($"CorePass_N_{i}_F{f}", EvadeMallZoneId.BackOfHouse, EvadeMallZoneId.NorthRingConcourse, CoreNorthSouthPassageX[i], CoreHalfDepthZ, f, CorePassageWidth));
                    list.Add(MakeExpPortal($"CorePass_S_{i}_F{f}", EvadeMallZoneId.BackOfHouse, EvadeMallZoneId.SouthRingConcourse, CoreNorthSouthPassageX[i], -CoreHalfDepthZ, f, CorePassageWidth));
                }
            }

            // 2. All 3 floors (0, 1, 2) inside the expansion ring and outer wings (>= 10m wide openings)
            for (int f = 0; f <= 2; f++)
            {
                // Seamless open ring concourse corners (no wall, 20m wide open loop)
                list.Add(MakeExpPortal($"RingCorner_NW_F{f}", EvadeMallZoneId.NorthRingConcourse, EvadeMallZoneId.WestRingConcourse, -118f, CoreHalfDepthZ, f, 20f));
                list.Add(MakeExpPortal($"RingCorner_NE_F{f}", EvadeMallZoneId.NorthRingConcourse, EvadeMallZoneId.EastRingConcourse, 118f, CoreHalfDepthZ, f, 20f));
                list.Add(MakeExpPortal($"RingCorner_SW_F{f}", EvadeMallZoneId.SouthRingConcourse, EvadeMallZoneId.WestRingConcourse, -118f, -CoreHalfDepthZ, f, 20f));
                list.Add(MakeExpPortal($"RingCorner_SE_F{f}", EvadeMallZoneId.SouthRingConcourse, EvadeMallZoneId.EastRingConcourse, 118f, -CoreHalfDepthZ, f, 20f));

                // West ring boundary wall (X = -128)
                list.Add(MakeExpPortal($"ExpDoor_Nordic_NRing_F{f}", EvadeMallZoneId.NordicWarehouse, EvadeMallZoneId.NorthRingConcourse, RingOuterWestX, 96f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Nordic_WRing_F{f}", EvadeMallZoneId.NordicWarehouse, EvadeMallZoneId.WestRingConcourse, RingOuterWestX, 74f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_WCourt_WRingN_F{f}", EvadeMallZoneId.WestCourt, EvadeMallZoneId.WestRingConcourse, RingOuterWestX, 38f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_WCourt_WRingS_F{f}", EvadeMallZoneId.WestCourt, EvadeMallZoneId.WestRingConcourse, RingOuterWestX, -8f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Kids_WRingN_F{f}", EvadeMallZoneId.KidsPlayZone, EvadeMallZoneId.WestRingConcourse, RingOuterWestX, -46f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Kids_WRingS_F{f}", EvadeMallZoneId.KidsPlayZone, EvadeMallZoneId.WestRingConcourse, RingOuterWestX, -72f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Kids_SRing_F{f}", EvadeMallZoneId.KidsPlayZone, EvadeMallZoneId.SouthRingConcourse, RingOuterWestX, -96f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Nordic_Market_F{f}", EvadeMallZoneId.NordicWarehouse, EvadeMallZoneId.Supermarket, RingOuterWestX, 127f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Kids_Bowling_F{f}", EvadeMallZoneId.KidsPlayZone, EvadeMallZoneId.BowlingAlley, RingOuterWestX, -127f, f, 10f));

                // East ring boundary wall (X = +128)
                list.Add(MakeExpPortal($"ExpDoor_ECourt_NRing_F{f}", EvadeMallZoneId.EastCourt, EvadeMallZoneId.NorthRingConcourse, RingOuterEastX, 96f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_ECourt_ERing_F{f}", EvadeMallZoneId.EastCourt, EvadeMallZoneId.EastRingConcourse, RingOuterEastX, 74f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Anchor_ERingN_F{f}", EvadeMallZoneId.EastAnchorStore, EvadeMallZoneId.EastRingConcourse, RingOuterEastX, 40f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Anchor_ERingS_F{f}", EvadeMallZoneId.EastAnchorStore, EvadeMallZoneId.EastRingConcourse, RingOuterEastX, -40f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Auto_ERing_F{f}", EvadeMallZoneId.AutoCenter, EvadeMallZoneId.EastRingConcourse, RingOuterEastX, -74f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Auto_SRing_F{f}", EvadeMallZoneId.AutoCenter, EvadeMallZoneId.SouthRingConcourse, RingOuterEastX, -96f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_ECourt_Botan_F{f}", EvadeMallZoneId.EastCourt, EvadeMallZoneId.BotanicalPlaza, RingOuterEastX, 127f, f, 10f));
                list.Add(MakeExpPortal($"ExpDoor_Auto_SHub_F{f}", EvadeMallZoneId.AutoCenter, EvadeMallZoneId.SouthLoadingHub, RingOuterEastX, -127f, f, 10f));

                // North ring boundary wall (Z = +104)
                list.Add(MakeExpPortal($"ExpDoor_Market_NRingW_F{f}", EvadeMallZoneId.Supermarket, EvadeMallZoneId.NorthRingConcourse, -92f, RingOuterNorthZ, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Market_NRingE_F{f}", EvadeMallZoneId.Supermarket, EvadeMallZoneId.NorthRingConcourse, -36f, RingOuterNorthZ, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Botan_NRingW_F{f}", EvadeMallZoneId.BotanicalPlaza, EvadeMallZoneId.NorthRingConcourse, 36f, RingOuterNorthZ, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Botan_NRingE_F{f}", EvadeMallZoneId.BotanicalPlaza, EvadeMallZoneId.NorthRingConcourse, 92f, RingOuterNorthZ, f, 12f));

                // South ring boundary wall (Z = -104)
                list.Add(MakeExpPortal($"ExpDoor_Bowling_SRingW_F{f}", EvadeMallZoneId.BowlingAlley, EvadeMallZoneId.SouthRingConcourse, -92f, RingOuterSouthZ, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Bowling_SRingE_F{f}", EvadeMallZoneId.BowlingAlley, EvadeMallZoneId.SouthRingConcourse, -36f, RingOuterSouthZ, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_SHub_SRingW_F{f}", EvadeMallZoneId.SouthLoadingHub, EvadeMallZoneId.SouthRingConcourse, 36f, RingOuterSouthZ, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_SHub_SRingE_F{f}", EvadeMallZoneId.SouthLoadingHub, EvadeMallZoneId.SouthRingConcourse, 92f, RingOuterSouthZ, f, 12f));

                // Outer perimeter wing-to-wing transverse portals
                list.Add(MakeExpPortal($"ExpDoor_Nordic_WCourt_F{f}", EvadeMallZoneId.NordicWarehouse, EvadeMallZoneId.WestCourt, -164f, 60f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_WCourt_Kids_F{f}", EvadeMallZoneId.WestCourt, EvadeMallZoneId.KidsPlayZone, -164f, -30f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_ECourt_Anchor_F{f}", EvadeMallZoneId.EastCourt, EvadeMallZoneId.EastAnchorStore, 164f, 60f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Anchor_Auto_F{f}", EvadeMallZoneId.EastAnchorStore, EvadeMallZoneId.AutoCenter, 164f, -60f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Market_Botan_F{f}", EvadeMallZoneId.Supermarket, EvadeMallZoneId.BotanicalPlaza, 0f, 127f, f, 12f));
                list.Add(MakeExpPortal($"ExpDoor_Bowling_SHub_F{f}", EvadeMallZoneId.BowlingAlley, EvadeMallZoneId.SouthLoadingHub, 0f, -127f, f, 12f));
            }

            return list.ToArray();
        }

        // 28 expansion player spawns across all 14 expansion zones & 3 floors (32 core + 28 expansion = 60 total)
        public static readonly EvadeMallSpawnDef[] ExpansionPlayerSpawns =
        {
            // Ground floor (L1) — 10 spawns
            new EvadeMallSpawnDef("PlayerSpawn_Exp_WestCourt_L1", EvadeMallZoneId.WestCourt, -164f, GroundFloorY + 1.1f, 15f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_EastAnchor_L1", EvadeMallZoneId.EastAnchorStore, 164f, GroundFloorY + 1.1f, 34f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Supermarket_L1", EvadeMallZoneId.Supermarket, -64f, GroundFloorY + 1.1f, 114f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Bowling_L1", EvadeMallZoneId.BowlingAlley, -64f, GroundFloorY + 1.1f, -114f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_NorthRing_L1", EvadeMallZoneId.NorthRingConcourse, -64f, GroundFloorY + 1.1f, 96f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_SouthRing_L1", EvadeMallZoneId.SouthRingConcourse, 64f, GroundFloorY + 1.1f, -96f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_EastRing_L1", EvadeMallZoneId.EastRingConcourse, 118f, GroundFloorY + 1.1f, 30f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Botanical_L1", EvadeMallZoneId.BotanicalPlaza, 64f, GroundFloorY + 1.1f, 112f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_SouthHub_L1", EvadeMallZoneId.SouthLoadingHub, 64f, GroundFloorY + 1.1f, -114f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_AutoCenter_L1", EvadeMallZoneId.AutoCenter, 164f, GroundFloorY + 1.1f, -126f, 0),

            // Second floor (L2) — 9 spawns
            new EvadeMallSpawnDef("PlayerSpawn_Exp_KidsPlay_L2", EvadeMallZoneId.KidsPlayZone, -138f, UpperFloorY + 1.1f, -90f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_EastCourt_L2", EvadeMallZoneId.EastCourt, 138f, UpperFloorY + 1.1f, 105f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Botanical_L2", EvadeMallZoneId.BotanicalPlaza, 22f, UpperFloorY + 1.1f, 127f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_NorthRing_L2", EvadeMallZoneId.NorthRingConcourse, 64f, UpperFloorY + 1.1f, 96f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_WestRing_L2", EvadeMallZoneId.WestRingConcourse, -118f, UpperFloorY + 1.1f, -30f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_SouthRing_L2", EvadeMallZoneId.SouthRingConcourse, -64f, UpperFloorY + 1.1f, -96f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Nordic_L2", EvadeMallZoneId.NordicWarehouse, -164f, UpperFloorY + 1.1f, 105f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_EastAnchor_L2", EvadeMallZoneId.EastAnchorStore, 164f, UpperFloorY + 1.1f, 0f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Bowling_L2", EvadeMallZoneId.BowlingAlley, -22f, UpperFloorY + 1.1f, -114f, 1),

            // Third floor (L3) — 9 spawns
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Nordic_L3", EvadeMallZoneId.NordicWarehouse, -164f, ThirdFloorY + 1.1f, 105f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_EastAnchor_L3", EvadeMallZoneId.EastAnchorStore, 164f, ThirdFloorY + 1.1f, -34f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_SouthHub_L3", EvadeMallZoneId.SouthLoadingHub, 64f, ThirdFloorY + 1.1f, -127f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_WestRing_L3", EvadeMallZoneId.WestRingConcourse, -118f, ThirdFloorY + 1.1f, 60f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_EastRing_L3", EvadeMallZoneId.EastRingConcourse, 118f, ThirdFloorY + 1.1f, -30f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_WestCourt_L3", EvadeMallZoneId.WestCourt, -138f, ThirdFloorY + 1.1f, 38f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Supermarket_L3", EvadeMallZoneId.Supermarket, -64f, ThirdFloorY + 1.1f, 114f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Botanical_L3", EvadeMallZoneId.BotanicalPlaza, 106f, ThirdFloorY + 1.1f, 127f, 2),
            new EvadeMallSpawnDef("PlayerSpawn_Exp_Bowling_L3", EvadeMallZoneId.BowlingAlley, -64f, ThirdFloorY + 1.1f, -114f, 2),
        };

        // 17 expansion chaser spawn candidates across the outer wings & all 3 floors (28 core + 17 expansion = 45 total)
        public static readonly EvadeMallSpawnDef[] ExpansionChaserSpawns =
        {
            // Ground floor (L1) — 6 spawns
            new EvadeMallSpawnDef("ChaserSpawn_Exp_Nordic_L1", EvadeMallZoneId.NordicWarehouse, -184f, GroundFloorY + 1.1f, 134f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_AutoCenter_L1", EvadeMallZoneId.AutoCenter, 184f, GroundFloorY + 1.1f, -134f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_EastCourt_L1", EvadeMallZoneId.EastCourt, 186f, GroundFloorY + 1.1f, 134f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_KidsPlay_L1", EvadeMallZoneId.KidsPlayZone, -186f, GroundFloorY + 1.1f, -138f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_Supermarket_L1", EvadeMallZoneId.Supermarket, -114f, GroundFloorY + 1.1f, 138f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_Bowling_L1", EvadeMallZoneId.BowlingAlley, -114f, GroundFloorY + 1.1f, -124f, 0),

            // Second floor (L2) — 6 spawns
            new EvadeMallSpawnDef("ChaserSpawn_Exp_AutoCenter_L2", EvadeMallZoneId.AutoCenter, 184f, UpperFloorY + 1.1f, -105f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_Supermarket_L2", EvadeMallZoneId.Supermarket, -114f, UpperFloorY + 1.1f, 138f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_WestCourt_L2", EvadeMallZoneId.WestCourt, -188f, UpperFloorY + 1.1f, 38f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_Botanical_L2", EvadeMallZoneId.BotanicalPlaza, 106f, UpperFloorY + 1.1f, 140f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_SouthHub_L2", EvadeMallZoneId.SouthLoadingHub, 120f, UpperFloorY + 1.1f, -126f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_EastAnchor_L2", EvadeMallZoneId.EastAnchorStore, 188f, UpperFloorY + 1.1f, 40f, 1),

            // Third floor (L3) — 5 spawns
            new EvadeMallSpawnDef("ChaserSpawn_Exp_EastCourt_L3", EvadeMallZoneId.EastCourt, 186f, ThirdFloorY + 1.1f, 105f, 2),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_KidsPlay_L3", EvadeMallZoneId.KidsPlayZone, -188f, ThirdFloorY + 1.1f, -90f, 2),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_Nordic_L3", EvadeMallZoneId.NordicWarehouse, -184f, ThirdFloorY + 1.1f, 134f, 2),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_AutoCenter_L3", EvadeMallZoneId.AutoCenter, 184f, ThirdFloorY + 1.1f, -134f, 2),
            new EvadeMallSpawnDef("ChaserSpawn_Exp_NorthRing_L3", EvadeMallZoneId.NorthRingConcourse, 0f, ThirdFloorY + 1.1f, 96f, 2),
        };

        public static EvadeMallRect GetRampFootprintRect(in EvadeMallRampDef ramp)
        {
            float dx = ramp.EndX - ramp.StartX;
            float dz = ramp.EndZ - ramp.StartZ;
            float halfW = ramp.Width * 0.5f;
            if (Math.Abs(dx) >= Math.Abs(dz))
            {
                return new EvadeMallRect(
                    Math.Min(ramp.StartX, ramp.EndX),
                    Math.Max(ramp.StartX, ramp.EndX),
                    ramp.StartZ - halfW,
                    ramp.StartZ + halfW);
            }

            return new EvadeMallRect(
                ramp.StartX - halfW,
                ramp.StartX + halfW,
                Math.Min(ramp.StartZ, ramp.EndZ),
                Math.Max(ramp.StartZ, ramp.EndZ));
        }

        public static EvadeMallRect[] GetExpansionFloorCutouts(int floorIndex)
        {
            if (floorIndex <= 0)
            {
                return Array.Empty<EvadeMallRect>();
            }

            List<EvadeMallRect> cutouts = new List<EvadeMallRect>(ExpansionSkylightVoids);
            float targetUpperY = floorIndex == 1 ? UpperFloorY : ThirdFloorY;
            for (int i = 0; i < ExpansionRamps.Length; i++)
            {
                EvadeMallRampDef ramp = ExpansionRamps[i];
                float rampTopY = Math.Max(ramp.BottomY, ramp.TopY);
                if (Math.Abs(rampTopY - targetUpperY) < 0.5f)
                {
                    cutouts.Add(GetRampFootprintRect(ramp));
                }
            }

            return cutouts.ToArray();
        }

        public static List<EvadeMallRect> SubtractCutouts(EvadeMallRect baseRect, EvadeMallRect[] cutouts)
        {
            List<EvadeMallRect> pieces = new List<EvadeMallRect> { baseRect };
            if (cutouts == null || cutouts.Length == 0)
            {
                return pieces;
            }

            const float eps = 0.02f;
            for (int c = 0; c < cutouts.Length; c++)
            {
                EvadeMallRect cut = cutouts[c];
                List<EvadeMallRect> next = new List<EvadeMallRect>(pieces.Count + 4);
                for (int i = 0; i < pieces.Count; i++)
                {
                    EvadeMallRect r = pieces[i];
                    if (r.MaxX <= cut.MinX + eps || r.MinX >= cut.MaxX - eps
                        || r.MaxZ <= cut.MinZ + eps || r.MinZ >= cut.MaxZ - eps)
                    {
                        next.Add(r);
                        continue;
                    }

                    float cx0 = Math.Max(r.MinX, cut.MinX);
                    float cx1 = Math.Min(r.MaxX, cut.MaxX);
                    float cz0 = Math.Max(r.MinZ, cut.MinZ);
                    float cz1 = Math.Min(r.MaxZ, cut.MaxZ);

                    if (cx0 - r.MinX > eps)
                    {
                        next.Add(new EvadeMallRect(r.MinX, cx0, r.MinZ, r.MaxZ));
                    }

                    if (r.MaxX - cx1 > eps)
                    {
                        next.Add(new EvadeMallRect(cx1, r.MaxX, r.MinZ, r.MaxZ));
                    }

                    if (cz0 - r.MinZ > eps)
                    {
                        next.Add(new EvadeMallRect(cx0, cx1, r.MinZ, cz0));
                    }

                    if (r.MaxZ - cz1 > eps)
                    {
                        next.Add(new EvadeMallRect(cx0, cx1, cz1, r.MaxZ));
                    }
                }

                pieces = next;
            }

            return pieces;
        }

        public static float GetExpansionCeilingY(float x, float z)
        {
            EvadeMallZoneId zone = GetZoneAt(x, z);
            switch (zone)
            {
                case EvadeMallZoneId.WestCourt:
                case EvadeMallZoneId.EastCourt:
                case EvadeMallZoneId.KidsPlayZone:
                case EvadeMallZoneId.BotanicalPlaza:
                    return ExpansionVaultCeilingY;
                default:
                    return ExpansionCeilingY;
            }
        }

        public static bool IsExpansionPointOnWalkableFloor(float x, float z, int floorIndex)
        {
            if (floorIndex < 0 || floorIndex > 2)
            {
                return false;
            }

            if (!Footprint.ContainsPoint(x, z, margin: 1.5f) || CoreFootprint.ContainsPoint(x, z, margin: 0f))
            {
                return false;
            }

            if (floorIndex == 0)
            {
                return true;
            }

            EvadeMallRect[] cutouts = GetExpansionFloorCutouts(floorIndex);
            for (int i = 0; i < cutouts.Length; i++)
            {
                if (cutouts[i].ContainsPoint(x, z, margin: -0.5f))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
