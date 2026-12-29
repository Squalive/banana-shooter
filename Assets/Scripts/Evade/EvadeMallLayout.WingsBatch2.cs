using System;

namespace Evade
{
    public static partial class EvadeMallLayout
    {
        // Remaining 9 expansion zones dressed in Milestone 4:
        // 4 RingConcourses, WestCourt, EastCourt, KidsPlayZone, BotanicalPlaza, SouthLoadingHub
        public static readonly EvadeMallZoneId[] WingsBatch2ZoneIds =
        {
            EvadeMallZoneId.NorthRingConcourse,
            EvadeMallZoneId.SouthRingConcourse,
            EvadeMallZoneId.WestRingConcourse,
            EvadeMallZoneId.EastRingConcourse,
            EvadeMallZoneId.WestCourt,
            EvadeMallZoneId.EastCourt,
            EvadeMallZoneId.KidsPlayZone,
            EvadeMallZoneId.BotanicalPlaza,
            EvadeMallZoneId.SouthLoadingHub,
        };

        // --- Ring Concourse center kiosks / walk-in booths / planters (shared across all 4 wings, >= 6.8m side lanes) ---
        public static readonly EvadeMallRect[] RingConcourseNorthKiosks =
        {
            new EvadeMallRect(-108f, -100f, 94.8f, 97.2f),
            new EvadeMallRect(-56f, -48f, 94.4f, 97.6f),  // walk-in 2-exit booth
            new EvadeMallRect(46f, 54f, 94.8f, 97.2f),    // clear of spawn at (64,96)
            new EvadeMallRect(100f, 108f, 94.8f, 97.2f),
        };

        public static readonly EvadeMallRect[] RingConcourseSouthKiosks =
        {
            new EvadeMallRect(-108f, -100f, -97.2f, -94.8f),
            new EvadeMallRect(-56f, -48f, -97.2f, -94.8f),
            new EvadeMallRect(48f, 56f, -97.6f, -94.4f),  // walk-in 2-exit booth
            new EvadeMallRect(100f, 108f, -97.2f, -94.8f),
        };

        public static readonly EvadeMallRect[] RingConcourseWestKiosks =
        {
            new EvadeMallRect(-119.6f, -116.4f, -76f, -70f), // walk-in 2-exit booth
            new EvadeMallRect(-119.4f, -116.6f, -44f, -38f),
            new EvadeMallRect(-119.4f, -116.6f, 42f, 48f),   // clear of spawn at (-118,60)
            new EvadeMallRect(-119.4f, -116.6f, 70f, 76f),
        };

        public static readonly EvadeMallRect[] RingConcourseEastKiosks =
        {
            new EvadeMallRect(116.6f, 119.4f, -76f, -70f),
            new EvadeMallRect(116.6f, 119.4f, -51f, -45f),
            new EvadeMallRect(116.6f, 119.4f, 45f, 51f),
            new EvadeMallRect(116.4f, 119.6f, 70f, 76f),     // walk-in 2-exit booth
        };

        // --- WestCourt (X: -200..-128, Z: -30..60, void [-180..-148] x [-4..34]) ---
        public static readonly EvadeMallRect[] WestCourtCenterpieces =
        {
            // Flanking twin landmarks leaving wide plaza clear around spawn at (-164, 15)
            new EvadeMallRect(-168f, -160f, -1f, 7f),   // South tiered dry fountain
            new EvadeMallRect(-168f, -160f, 23f, 31f),  // North clock/directory kiosk
        };

        public static readonly EvadeMallRect[] WestCourtGalleryPlanters =
        {
            new EvadeMallRect(-193f, -187f, 11f, 19f),
            new EvadeMallRect(-141f, -135f, 11f, 19f),
        };

        // --- EastCourt (X: 128..200, Z: 60..150, void [148..180] x [86..124]) ---
        public static readonly EvadeMallRect[] EastCourtCenterpieces =
        {
            new EvadeMallRect(158f, 170f, 99f, 111f),   // Ground-floor grand rotunda fountain/kiosk
        };

        public static readonly EvadeMallRect[] EastCourtGalleryPlanters =
        {
            // Clear of spawns at (138,105), (186,134), (186,105)
            new EvadeMallRect(187f, 193f, 78f, 86f),
            new EvadeMallRect(187f, 193f, 116f, 124f),
        };

        // --- KidsPlayZone (X: -200..-128, Z: -150..-30, void [-180..-148] x [-112..-68]) ---
        // Bot-reachable climbable play-structure ramps (all <= 25 deg, >= 4.5m wide, connecting Ground -> 3.5 -> L2 -> 10.5 -> L3)
        public static readonly EvadeMallRampDef[] KidsPlayStructureRamps =
        {
            new EvadeMallRampDef("KidsPlay_Ramp_GtoM_W", EvadeMallZoneId.KidsPlayZone, -181f, -90f, -171f, -90f, 4.5f, GroundFloorY, MidSubLevelY),
            new EvadeMallRampDef("KidsPlay_Ramp_GtoM_E", EvadeMallZoneId.KidsPlayZone, -147f, -90f, -157f, -90f, 4.5f, GroundFloorY, MidSubLevelY),
            new EvadeMallRampDef("KidsPlay_Ramp_MtoL2_N", EvadeMallZoneId.KidsPlayZone, -164f, -83f, -164f, -68f, 5.0f, MidSubLevelY, UpperFloorY),
            new EvadeMallRampDef("KidsPlay_Ramp_MtoL2_S", EvadeMallZoneId.KidsPlayZone, -164f, -97f, -164f, -112f, 5.0f, MidSubLevelY, UpperFloorY),
            new EvadeMallRampDef("KidsPlay_Ramp_L2toU_E", EvadeMallZoneId.KidsPlayZone, -148f, -90f, -158f, -90f, 4.5f, UpperFloorY, GarageTopDeckY),
            new EvadeMallRampDef("KidsPlay_Ramp_UtoL3_W", EvadeMallZoneId.KidsPlayZone, -170f, -90f, -180f, -90f, 4.5f, GarageTopDeckY, ThirdFloorY),
        };

        public static readonly EvadeMallRect[] KidsPlayBalconyBlocks =
        {
            // Low soft-play foam islands on wide north & south balconies (clear of ramps & spawns)
            new EvadeMallRect(-152f, -142f, -44f, -38f),
            new EvadeMallRect(-152f, -142f, -142f, -136f),
        };

        // --- BotanicalPlaza (X: 0..128, Z: 104..150, void [40..88] x [117..137]) ---
        public static readonly EvadeMallRect[] BotanicalGroundGardens =
        {
            // Split dry koi pond & limestone planter beds under skylight (6m center bridge through X=64)
            new EvadeMallRect(48f, 61f, 123f, 131f),
            new EvadeMallRect(67f, 80f, 123f, 131f),
        };

        public static readonly EvadeMallRect[] BotanicalGalleryPlanters =
        {
            // Clear of spawn at (22,127) and X=0/128 portals
            new EvadeMallRect(12f, 20f, 111f, 117f),
            new EvadeMallRect(12f, 20f, 138f, 144f),
            new EvadeMallRect(108f, 116f, 111f, 117f),
            new EvadeMallRect(108f, 116f, 138f, 144f),
        };

        // --- SouthLoadingHub (X: 0..128, Z: -150..-104, 3 floors) ---
        public static readonly EvadeMallRect[] SouthLoadingContainers =
        {
            // Full-height sightline-breaking freight containers with anti-stand ceiling clips (clear of spawn at 64,-127)
            new EvadeMallRect(14f, 28f, -139f, -133f),
            new EvadeMallRect(100f, 114f, -139f, -133f),
        };

        public static readonly EvadeMallRect[] SouthLoadingPalletIslands =
        {
            new EvadeMallRect(14f, 22f, -118.5f, -115.5f),
            new EvadeMallRect(44f, 52f, -118.5f, -115.5f),
            new EvadeMallRect(76f, 84f, -118.5f, -115.5f),
            new EvadeMallRect(106f, 114f, -118.5f, -115.5f),
        };

        // Overhead Layer-10 grapple pods hanging across the 4 vaulted 23.5m expansion skylight voids
        public static readonly EvadeMallGrapplePodDef[] ExpansionGrapplePods =
        {
            // WestCourt skylight void ([-180..-148] x [-4..34])
            new EvadeMallGrapplePodDef("ExpPod_WestCourt_0", EvadeMallZoneId.WestCourt, -170f, 18.5f, 4f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_WestCourt_1", EvadeMallZoneId.WestCourt, -158f, 18.5f, 4f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_WestCourt_2", EvadeMallZoneId.WestCourt, -164f, 18.5f, 15f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_WestCourt_3", EvadeMallZoneId.WestCourt, -170f, 18.5f, 26f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_WestCourt_4", EvadeMallZoneId.WestCourt, -158f, 18.5f, 26f, 21.5f),

            // EastCourt skylight void ([148..180] x [86..124])
            new EvadeMallGrapplePodDef("ExpPod_EastCourt_0", EvadeMallZoneId.EastCourt, 158f, 18.5f, 94f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_EastCourt_1", EvadeMallZoneId.EastCourt, 170f, 18.5f, 94f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_EastCourt_2", EvadeMallZoneId.EastCourt, 164f, 18.5f, 105f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_EastCourt_3", EvadeMallZoneId.EastCourt, 158f, 18.5f, 116f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_EastCourt_4", EvadeMallZoneId.EastCourt, 170f, 18.5f, 116f, 21.5f),

            // KidsPlayZone skylight void ([-180..-148] x [-112..-68])
            new EvadeMallGrapplePodDef("ExpPod_KidsPlay_0", EvadeMallZoneId.KidsPlayZone, -170f, 18.5f, -78f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_KidsPlay_1", EvadeMallZoneId.KidsPlayZone, -158f, 18.5f, -78f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_KidsPlay_2", EvadeMallZoneId.KidsPlayZone, -170f, 18.5f, -102f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_KidsPlay_3", EvadeMallZoneId.KidsPlayZone, -158f, 18.5f, -102f, 21.5f),

            // BotanicalPlaza skylight void ([40..88] x [117..137])
            new EvadeMallGrapplePodDef("ExpPod_Botanical_0", EvadeMallZoneId.BotanicalPlaza, 52f, 18.5f, 127f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_Botanical_1", EvadeMallZoneId.BotanicalPlaza, 64f, 18.5f, 127f, 21.5f),
            new EvadeMallGrapplePodDef("ExpPod_Botanical_2", EvadeMallZoneId.BotanicalPlaza, 76f, 18.5f, 127f, 21.5f),
        };

        // Zone signage for the 9 Batch-2 zones (double-sided arch signs matching core style)
        public static readonly EvadeMallSignDef[] WingsBatch2Signs =
        {
            new EvadeMallSignDef("Sign_WestCourt_N", EvadeMallZoneId.WestCourt, "WEST COURT", -128.4f, 6.2f, 38f, 90f, 10.5f, 1.35f, 0.42f, 0.78f, 0.96f),
            new EvadeMallSignDef("Sign_WestCourt_S", EvadeMallZoneId.WestCourt, "WEST COURT", -128.4f, 13.2f, -8f, 90f, 10.5f, 1.35f, 0.42f, 0.78f, 0.96f),
            new EvadeMallSignDef("Sign_EastCourt_N", EvadeMallZoneId.EastCourt, "EAST COURT", 128.4f, 6.2f, 96f, 90f, 10.5f, 1.35f, 0.92f, 0.62f, 0.34f),
            new EvadeMallSignDef("Sign_EastCourt_S", EvadeMallZoneId.EastCourt, "EAST COURT", 128.4f, 13.2f, 74f, 90f, 10.5f, 1.35f, 0.92f, 0.62f, 0.34f),
            new EvadeMallSignDef("Sign_KidsPlay_N", EvadeMallZoneId.KidsPlayZone, "KIDS PLAY ZONE", -128.4f, 6.2f, -46f, 90f, 10.5f, 1.35f, 0.92f, 0.30f, 0.78f),
            new EvadeMallSignDef("Sign_KidsPlay_S", EvadeMallZoneId.KidsPlayZone, "KIDS PLAY ZONE", -128.4f, 13.2f, -72f, 90f, 10.5f, 1.35f, 0.24f, 0.86f, 0.92f),
            new EvadeMallSignDef("Sign_Botanical_W", EvadeMallZoneId.BotanicalPlaza, "BOTANICAL PLAZA", 36f, 6.2f, 104.4f, 0f, 11.0f, 1.35f, 0.30f, 0.82f, 0.46f),
            new EvadeMallSignDef("Sign_Botanical_E", EvadeMallZoneId.BotanicalPlaza, "BOTANICAL PLAZA", 92f, 13.2f, 104.4f, 0f, 11.0f, 1.35f, 0.30f, 0.82f, 0.46f),
            new EvadeMallSignDef("Sign_SouthHub_W", EvadeMallZoneId.SouthLoadingHub, "SOUTH TRANSIT HUB", 36f, 6.2f, -104.4f, 0f, 11.0f, 1.35f, 0.88f, 0.56f, 0.22f),
            new EvadeMallSignDef("Sign_SouthHub_E", EvadeMallZoneId.SouthLoadingHub, "SOUTH TRANSIT HUB", 92f, 13.2f, -104.4f, 0f, 11.0f, 1.35f, 0.88f, 0.56f, 0.22f),
            new EvadeMallSignDef("Sign_NorthRing", EvadeMallZoneId.NorthRingConcourse, "NORTH RING CONCOURSE", 0f, 6.2f, 88.4f, 0f, 10.0f, 1.25f, 0.68f, 0.82f, 0.96f),
            new EvadeMallSignDef("Sign_SouthRing", EvadeMallZoneId.SouthRingConcourse, "SOUTH RING CONCOURSE", 0f, 6.2f, -88.4f, 0f, 10.0f, 1.25f, 0.68f, 0.82f, 0.96f),
            new EvadeMallSignDef("Sign_WestRing", EvadeMallZoneId.WestRingConcourse, "WEST RING CONCOURSE", -108.4f, 6.2f, 0f, 90f, 10.0f, 1.25f, 0.68f, 0.82f, 0.96f),
            new EvadeMallSignDef("Sign_EastRing", EvadeMallZoneId.EastRingConcourse, "EAST RING CONCOURSE", 108.4f, 6.2f, 0f, 90f, 10.0f, 1.25f, 0.68f, 0.82f, 0.96f),
        };

        public static bool IsPointClearOfWingsBatch2Props(float x, float z, int floorIndex, float margin = 0.8f)
        {
            if (floorIndex < 0 || floorIndex > 2)
            {
                return true;
            }

            EvadeMallRect[][] sharedGroups =
            {
                RingConcourseNorthKiosks,
                RingConcourseSouthKiosks,
                RingConcourseWestKiosks,
                RingConcourseEastKiosks,
                WestCourtGalleryPlanters,
                EastCourtGalleryPlanters,
                KidsPlayBalconyBlocks,
                BotanicalGalleryPlanters,
                SouthLoadingContainers,
                SouthLoadingPalletIslands,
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

            if (floorIndex == 0)
            {
                EvadeMallRect[][] groundOnly =
                {
                    WestCourtCenterpieces,
                    EastCourtCenterpieces,
                    BotanicalGroundGardens,
                };
                for (int g = 0; g < groundOnly.Length; g++)
                {
                    EvadeMallRect[] group = groundOnly[g];
                    for (int i = 0; i < group.Length; i++)
                    {
                        if (group[i].ContainsPoint(x, z, margin: -margin))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }
    }
}
