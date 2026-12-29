using System;

namespace Evade
{
    public readonly struct EvadeMallPropFootprint
    {
        public readonly string Name;
        public readonly EvadeMallZoneId ZoneId;
        public readonly int FloorIndex;
        public readonly EvadeMallRect Bounds;

        public EvadeMallPropFootprint(string name, EvadeMallZoneId zoneId, int floorIndex, EvadeMallRect bounds)
        {
            Name = name;
            ZoneId = zoneId;
            FloorIndex = floorIndex;
            Bounds = bounds;
        }
    }

    public static partial class EvadeMallLayout
    {
        // Batch 1 expansion zones dressed in Milestone 3:
        // EastAnchorStore, Supermarket, NordicWarehouse, AutoCenter, BowlingAlley
        public static readonly EvadeMallZoneId[] WingsBatch1ZoneIds =
        {
            EvadeMallZoneId.EastAnchorStore,
            EvadeMallZoneId.Supermarket,
            EvadeMallZoneId.NordicWarehouse,
            EvadeMallZoneId.AutoCenter,
            EvadeMallZoneId.BowlingAlley,
        };

        // --- EastAnchorStore (X: 128..200, Z: -60..60) ---
        public static readonly EvadeMallRect[] EastAnchorDisplayIslands =
        {
            // North apparel & home display rows (aisles >= 8m, clear of central promenade X: 150..173 & spawn at 164,34)
            new EvadeMallRect(140f, 150f, 32.8f, 35.2f),
            new EvadeMallRect(140f, 150f, 43.8f, 46.2f),
            new EvadeMallRect(173f, 181f, 32.8f, 35.2f),
            new EvadeMallRect(173f, 181f, 43.8f, 46.2f),
            // South apparel & home display rows (clear of spawn at 164,-34)
            new EvadeMallRect(140f, 150f, -35.2f, -32.8f),
            new EvadeMallRect(140f, 150f, -46.2f, -43.8f),
            new EvadeMallRect(173f, 181f, -35.2f, -32.8f),
            new EvadeMallRect(173f, 181f, -46.2f, -43.8f),
        };

        public static readonly EvadeMallRect[] EastAnchorCounters =
        {
            new EvadeMallRect(140f, 144f, -5f, 5f),
            new EvadeMallRect(187f, 191f, -5f, 5f),
        };

        // --- Supermarket (X: -128..0, Z: 104..150) ---
        public static readonly EvadeMallRect[] SupermarketGondolas =
        {
            // 3 parallel grocery shelving runs (width 1.8m, 6.2m wide aisles, clear of spawn at -114,138)
            new EvadeMallRect(-107.0f, -105.2f, 118f, 138f),
            new EvadeMallRect(-99.0f, -97.2f, 118f, 138f),
            new EvadeMallRect(-91.0f, -89.2f, 118f, 138f),
        };

        public static readonly EvadeMallRect[] SupermarketCheckoutLanes =
        {
            // 4 checkout lanes (6.4m spacing, clear of Z=104 doors at -92/-36 and spawn at -64,114)
            new EvadeMallRect(-113.8f, -112.2f, 111.5f, 116.5f),
            new EvadeMallRect(-105.8f, -104.2f, 111.5f, 116.5f),
            new EvadeMallRect(-52.8f, -51.2f, 111.5f, 116.5f),
            new EvadeMallRect(-44.8f, -43.2f, 111.5f, 116.5f),
        };

        public static readonly EvadeMallRect[] SupermarketDiningIslands =
        {
            new EvadeMallRect(-21f, -15f, 113f, 117f),
            new EvadeMallRect(-21f, -15f, 133f, 137f),
        };

        // --- NordicWarehouse (X: -200..-128, Z: 60..150) ---
        public static readonly EvadeMallRect[] NordicWarehouseRacks =
        {
            // West high-bay rack runs (Z spacing 14m -> 11.4m drive aisles, clear of spawn at -184,134)
            new EvadeMallRect(-190f, -172f, 76.7f, 79.3f),
            new EvadeMallRect(-190f, -172f, 90.7f, 93.3f),
            new EvadeMallRect(-190f, -172f, 104.7f, 107.3f),
            new EvadeMallRect(-190f, -172f, 118.7f, 121.3f),
            // East high-bay rack runs (leaving 16m central spine X: -172..-156 clear of spawn at -164,105)
            new EvadeMallRect(-156f, -138f, 76.7f, 79.3f),
            new EvadeMallRect(-156f, -138f, 90.7f, 93.3f),
            new EvadeMallRect(-156f, -138f, 104.7f, 107.3f),
            new EvadeMallRect(-156f, -138f, 118.7f, 121.3f),
        };

        // --- AutoCenter (X: 128..200, Z: -150..-60) ---
        public static readonly EvadeMallRect[] AutoCenterLiftBays =
        {
            // 4 west hydraulic service bays (20m center spacing -> >16m cross-aisles, 12m clear of X=128)
            new EvadeMallRect(142f, 150f, -77.6f, -74.4f),
            new EvadeMallRect(142f, 150f, -97.6f, -94.4f),
            new EvadeMallRect(142f, 150f, -117.6f, -114.4f),
            new EvadeMallRect(142f, 150f, -137.6f, -134.4f),
        };

        public static readonly EvadeMallRect[] AutoCenterTireIslands =
        {
            // South-east tire & workbench islands (clear of spawns at 184,-134 and 184,-105)
            new EvadeMallRect(171f, 177f, -124f, -116f),
            new EvadeMallRect(171f, 177f, -144f, -136f),
        };

        // --- BowlingAlley (X: -128..0, Z: -150..-104) ---
        public static readonly EvadeMallRect[] BowlingSeatingAndCounters =
        {
            // West shoe-rental counter + two concourse booth islands (clear of spawn at -64,-114 & Z=-104 doors)
            new EvadeMallRect(-114f, -102f, -114.2f, -111.8f),
            new EvadeMallRect(-84f, -78f, -115.5f, -112.5f),
            new EvadeMallRect(-49f, -43f, -115.5f, -112.5f),
            // East lounge billiard tables inside the NE sub-room
            new EvadeMallRect(-18f, -13f, -115.5f, -112.5f),
        };

        public static readonly EvadeMallRect[] BowlingLaneDecks =
        {
            // Flush against South wall (Z=-150), clear of Z=-127 ramps & portals
            new EvadeMallRect(-118f, -86f, -149.2f, -134f),
            new EvadeMallRect(-28f, -10f, -149.2f, -134f),
        };

        // Zone signage for the 5 Batch-1 expansion wings (double-sided arch signs matching core style)
        public static readonly EvadeMallSignDef[] WingsBatch1Signs =
        {
            new EvadeMallSignDef("Sign_EastAnchor_N", EvadeMallZoneId.EastAnchorStore, "EAST ANCHOR STORE", 128.4f, 6.2f, 40f, 90f, 11.0f, 1.35f, 0.78f, 0.28f, 0.36f),
            new EvadeMallSignDef("Sign_EastAnchor_S", EvadeMallZoneId.EastAnchorStore, "EAST ANCHOR STORE", 128.4f, 13.2f, -40f, 90f, 11.0f, 1.35f, 0.78f, 0.28f, 0.36f),
            new EvadeMallSignDef("Sign_Supermarket_W", EvadeMallZoneId.Supermarket, "SUPERMARKET & FOOD HALL", -92f, 6.2f, 104.4f, 0f, 11.5f, 1.35f, 0.22f, 0.78f, 0.42f),
            new EvadeMallSignDef("Sign_Supermarket_E", EvadeMallZoneId.Supermarket, "SUPERMARKET & FOOD HALL", -36f, 13.2f, 104.4f, 0f, 11.5f, 1.35f, 0.22f, 0.78f, 0.42f),
            new EvadeMallSignDef("Sign_Nordic_E", EvadeMallZoneId.NordicWarehouse, "NORDIC WAREHOUSE", -128.4f, 6.2f, 74f, 90f, 10.0f, 1.35f, 0.18f, 0.48f, 0.88f),
            new EvadeMallSignDef("Sign_Nordic_N", EvadeMallZoneId.NordicWarehouse, "NORDIC WAREHOUSE", -128.4f, 13.2f, 96f, 90f, 10.0f, 1.35f, 0.96f, 0.80f, 0.16f),
            new EvadeMallSignDef("Sign_AutoCenter_E", EvadeMallZoneId.AutoCenter, "AUTO CENTER", 128.4f, 6.2f, -74f, 90f, 9.5f, 1.35f, 0.94f, 0.66f, 0.16f),
            new EvadeMallSignDef("Sign_AutoCenter_S", EvadeMallZoneId.AutoCenter, "AUTO CENTER", 128.4f, 13.2f, -96f, 90f, 9.5f, 1.35f, 0.94f, 0.66f, 0.16f),
            new EvadeMallSignDef("Sign_Bowling_W", EvadeMallZoneId.BowlingAlley, "BOWLING & LEISURE", -92f, 6.2f, -104.4f, 0f, 11.0f, 1.35f, 0.34f, 0.76f, 0.98f),
            new EvadeMallSignDef("Sign_Bowling_E", EvadeMallZoneId.BowlingAlley, "BOWLING & LEISURE", -36f, 13.2f, -104.4f, 0f, 11.0f, 1.35f, 0.96f, 0.38f, 0.56f),
        };

        public static bool IsPointClearOfWingsBatch1Props(float x, float z, int floorIndex, float margin = 0.8f)
        {
            if (floorIndex < 0 || floorIndex > 2)
            {
                return true;
            }

            EvadeMallRect[][] sharedGroups =
            {
                EastAnchorDisplayIslands,
                EastAnchorCounters,
                SupermarketGondolas,
                SupermarketCheckoutLanes,
                SupermarketDiningIslands,
                AutoCenterLiftBays,
                AutoCenterTireIslands,
                BowlingSeatingAndCounters,
            };

            for (int g = 0; g < sharedGroups.Length; g++)
            {
                EvadeMallRect[] group = sharedGroups[g];
                for (int i = 0; i < group.Length; i++)
                {
                    if (group[i].ContainsPoint(x, z, margin: -margin))
                    {
                        return false;
                    }
                }
            }

            if (floorIndex <= 1)
            {
                for (int i = 0; i < NordicWarehouseRacks.Length; i++)
                {
                    if (NordicWarehouseRacks[i].ContainsPoint(x, z, margin: -margin))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
