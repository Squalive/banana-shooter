using System;
using System.Collections.Generic;

namespace Evade
{
    public readonly struct EvadeMallRect
    {
        public readonly float MinX;
        public readonly float MaxX;
        public readonly float MinZ;
        public readonly float MaxZ;

        public float CenterX => (MinX + MaxX) * 0.5f;
        public float CenterZ => (MinZ + MaxZ) * 0.5f;
        public float SizeX => MaxX - MinX;
        public float SizeZ => MaxZ - MinZ;

        public EvadeMallRect(float minX, float maxX, float minZ, float maxZ)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }

        public bool ContainsPoint(float x, float z, float margin = 0f)
        {
            return x >= MinX + margin && x <= MaxX - margin && z >= MinZ + margin && z <= MaxZ - margin;
        }

        public bool Overlaps(EvadeMallRect other, float padding = 0f)
        {
            return MinX - padding < other.MaxX
                && MaxX + padding > other.MinX
                && MinZ - padding < other.MaxZ
                && MaxZ + padding > other.MinZ;
        }
    }

    public readonly struct EvadeMallStorefrontDef
    {
        public readonly string Name;
        public readonly int FloorIndex;
        public readonly float FloorY;
        public readonly EvadeMallRect Bounds;
        public readonly float AccentR;
        public readonly float AccentG;
        public readonly float AccentB;
        public readonly float FrontDoorWidth;
        public readonly float RearDoorWidth;
        public readonly float SideDoorWidth;
        public readonly float IslandWidthX;
        public readonly float IslandDepthZ;

        public int ExitCount => (FrontDoorWidth > 0f ? 1 : 0) + (RearDoorWidth > 0f ? 1 : 0) + (SideDoorWidth > 0f ? 1 : 0);

        public EvadeMallStorefrontDef(
            string name,
            int floorIndex,
            float floorY,
            EvadeMallRect bounds,
            float accentR,
            float accentG,
            float accentB,
            float frontDoorWidth,
            float rearDoorWidth,
            float sideDoorWidth,
            float islandWidthX,
            float islandDepthZ)
        {
            Name = name;
            FloorIndex = floorIndex;
            FloorY = floorY;
            Bounds = bounds;
            AccentR = accentR;
            AccentG = accentG;
            AccentB = accentB;
            FrontDoorWidth = frontDoorWidth;
            RearDoorWidth = rearDoorWidth;
            SideDoorWidth = sideDoorWidth;
            IslandWidthX = islandWidthX;
            IslandDepthZ = islandDepthZ;
        }
    }

    public readonly struct EvadeMallRampDef
    {
        public readonly string Name;
        public readonly float BottomX;
        public readonly float TopX;
        public readonly float CenterZ;
        public readonly float WidthZ;
        public readonly float BottomY;
        public readonly float TopY;

        public float HorizontalRun => Math.Abs(TopX - BottomX);
        public float VerticalRise => Math.Abs(TopY - BottomY);
        public float SlopeDegrees => (float)(Math.Atan2(VerticalRise, HorizontalRun) * (180.0 / Math.PI));

        public EvadeMallRampDef(string name, float bottomX, float topX, float centerZ, float widthZ, float bottomY, float topY)
        {
            Name = name;
            BottomX = bottomX;
            TopX = topX;
            CenterZ = centerZ;
            WidthZ = widthZ;
            BottomY = bottomY;
            TopY = topY;
        }
    }

    public readonly struct EvadeMallSpawnDef
    {
        public readonly string Name;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly int FloorIndex;

        public EvadeMallSpawnDef(string name, float x, float y, float z, int floorIndex)
        {
            Name = name;
            X = x;
            Y = y;
            Z = z;
            FloorIndex = floorIndex;
        }
    }

    /// <summary>
    /// Pure-C# architectural specification for the Abandoned Mega-Mall (EvadeMall) indoor map.
    /// Shared by EvadeMallSceneBuilder (Unity Editor) and RegressionTests to enforce
    /// pure-indoor bounds, >= 6m clearances, gentle escalator slopes, zero dead ends, and anti-cheese geometry.
    /// </summary>
    public static class EvadeMallLayout
    {
        public const string SceneName = "EvadeMall";
        public const string DisplayName = "Abandoned Mall";
        public const string SceneAssetPath = "Assets/Scenes/EvadeMall.unity";
        public const string MaterialsFolderPath = "Assets/Materials/EvadeMall";

        // 108m x 88m pure indoor footprint, 2 full levels, 16m central atrium ceiling.
        public const float HalfWidthX = 54f;
        public const float HalfDepthZ = 44f;
        public const float TotalWidthX = HalfWidthX * 2f;
        public const float TotalDepthZ = HalfDepthZ * 2f;

        public const float GroundFloorY = 0f;
        public const float UpperFloorY = 7f;
        public const float FloorCeilingClearHeight = 7f;
        public const float PerimeterCeilingY = 14f;
        public const float AtriumCeilingY = 16f;

        // Inner concentric bands
        public const float ServiceCorridorWidth = 8f;
        public const float ServiceInnerX = 46f;
        public const float ServiceInnerZ = 36f;

        public const float MezzanineOuterX = 32f;
        public const float MezzanineOuterZ = 28f;
        public const float AtriumHalfX = 24f;
        public const float AtriumHalfZ = 20f;
        public const float MezzanineWalkwayWidth = 8f;

        // Strict nextbot & anti-cheese design guarantees
        public const float MinWalkableClearance = 6.0f;
        public const float MinDoorwayHeight = 6.0f;
        public const float MaxRampSlopeDegrees = 28.0f;
        public const float RailingHeight = 1.05f;
        public const float RailingGapWidth = 8.0f;
        public const float GrappleTrussY = 13.4f;
        public const float GrapplePodY = 12.1f;

        // NavMesh bake settings tuned for 4.5m nextbots (collider radius 0.55m, height 2.4m)
        public const float NavAgentRadius = 0.7f;
        public const float NavAgentHeight = 2.6f;
        public const float NavAgentSlope = 38f;
        public const float NavAgentClimb = 0.75f;

        public static readonly EvadeMallRect Footprint = new EvadeMallRect(-HalfWidthX, HalfWidthX, -HalfDepthZ, HalfDepthZ);
        public static readonly EvadeMallRect AtriumOpening = new EvadeMallRect(-AtriumHalfX, AtriumHalfX, -AtriumHalfZ, AtriumHalfZ);

        // 4 loopable food-court planter/seating islands spaced >= 8.4m edge-to-edge in every direction.
        public static readonly EvadeMallRect[] FoodCourtIslands =
        {
            new EvadeMallRect(-17.8f, -15.2f, -3.1f, 0.1f),
            new EvadeMallRect(-6.8f, -4.2f, -0.1f, 3.1f),
            new EvadeMallRect(4.2f, 6.8f, -3.1f, 0.1f),
            new EvadeMallRect(15.2f, 17.8f, -0.1f, 3.1f),
        };

        // 4 wide 7m smooth escalator ramps (18m run, 7m rise => 21.25 deg slope).
        public static readonly EvadeMallRampDef[] EscalatorRamps =
        {
            new EvadeMallRampDef("Escalator_NW", -6f, -24f, 16.5f, 7.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Escalator_NE", 6f, 24f, 16.5f, 7.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Escalator_SW", -6f, -24f, -16.5f, 7.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Escalator_SE", 6f, 24f, -16.5f, 7.0f, GroundFloorY, UpperFloorY),
        };

        // 8 interconnected storefronts (4 Ground Floor, 4 Upper Mezzanine), each with 3 wide exits (>= 6.5m) => zero dead ends.
        public static readonly EvadeMallStorefrontDef[] Storefronts =
        {
            // Ground Floor (y = 0)
            new EvadeMallStorefrontDef(
                "Neon Arcade", 0, GroundFloorY,
                new EvadeMallRect(-46f, -32f, -26f, -4f),
                0.15f, 0.85f, 0.95f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Banana Mart", 0, GroundFloorY,
                new EvadeMallRect(-46f, -32f, 4f, 26f),
                0.95f, 0.82f, 0.22f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Retro Cinema Lobby", 0, GroundFloorY,
                new EvadeMallRect(32f, 46f, 4f, 26f),
                0.88f, 0.24f, 0.28f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Food Court Kitchen", 0, GroundFloorY,
                new EvadeMallRect(32f, 46f, -26f, -4f),
                0.22f, 0.78f, 0.68f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),

            // Upper Mezzanine (y = 7)
            new EvadeMallStorefrontDef(
                "Mega Electronics", 1, UpperFloorY,
                new EvadeMallRect(-46f, -32f, -26f, -4f),
                0.24f, 0.52f, 0.96f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Abandoned Department Store", 1, UpperFloorY,
                new EvadeMallRect(-46f, -32f, 4f, 26f),
                0.84f, 0.68f, 0.42f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Shoe Locker", 1, UpperFloorY,
                new EvadeMallRect(32f, 46f, 4f, 26f),
                0.95f, 0.48f, 0.18f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Toy Emporium", 1, UpperFloorY,
                new EvadeMallRect(32f, 46f, -26f, -4f),
                0.38f, 0.92f, 0.62f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.0f, islandDepthZ: 4.5f),
        };

        // 16 well-spaced player spawns (8 Ground Floor, 8 Upper Mezzanine).
        public static readonly EvadeMallSpawnDef[] PlayerSpawns =
        {
            // Ground Floor (y = 1.0)
            new EvadeMallSpawnDef("PlayerSpawn_GF_AtriumCenterN", 0f, 1.0f, 8.5f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_AtriumCenterS", 0f, 1.0f, -8.5f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_ConcourseW", -28f, 1.0f, 0f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_ConcourseE", 28f, 1.0f, 0f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_Arcade", -39f, 1.0f, -10f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_BananaMart", -39f, 1.0f, 10f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_Cinema", 39f, 1.0f, 10f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_Kitchen", 39f, 1.0f, -10f, 0),

            // Upper Mezzanine (y = 8.0)
            new EvadeMallSpawnDef("PlayerSpawn_UF_BalconyN", 0f, 8.0f, 24f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_BalconyS", 0f, 8.0f, -24f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_BalconyW", -28f, 8.0f, 0f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_BalconyE", 28f, 8.0f, 0f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_Electronics", -39f, 8.0f, -10f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_DeptStore", -39f, 8.0f, 10f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_ShoeLocker", 39f, 8.0f, 10f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_ToyEmporium", 39f, 8.0f, -10f, 1),
        };

        // 14 dedicated nextbot spawns (7 Ground Floor, 7 Upper Mezzanine) across service corridors, concourses, and corners.
        public static readonly EvadeMallSpawnDef[] ChaserSpawns =
        {
            // Ground Floor (y = 0.2)
            new EvadeMallSpawnDef("ChaserSpawn_GF_ServiceNW", -50f, 0.2f, 38f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ServiceNE", 50f, 0.2f, 38f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ServiceSW", -50f, 0.2f, -38f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ServiceSE", 50f, 0.2f, -38f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ServiceN", 0f, 0.2f, 40f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ServiceS", 0f, 0.2f, -40f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_AtriumCenter", 0f, 0.2f, 0f, 0),

            // Upper Mezzanine (y = 7.2)
            new EvadeMallSpawnDef("ChaserSpawn_UF_ServiceNW", -50f, 7.2f, 38f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ServiceNE", 50f, 7.2f, 38f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ServiceSW", -50f, 7.2f, -38f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ServiceSE", 50f, 7.2f, -38f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ServiceW", -50f, 7.2f, 0f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ServiceE", 50f, 7.2f, 0f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ConcourseN", -16f, 7.2f, 24f, 1),
        };

        // 12 overhead grapple anchor pod positions suspended from the central atrium steel trusses.
        public static readonly (float X, float Y, float Z)[] GrapplePods =
        {
            (-16f, GrapplePodY, -10f),
            (-16f, GrapplePodY, 0f),
            (-16f, GrapplePodY, 10f),
            (-5.5f, GrapplePodY, -10f),
            (-5.5f, GrapplePodY, 0f),
            (-5.5f, GrapplePodY, 10f),
            (5.5f, GrapplePodY, -10f),
            (5.5f, GrapplePodY, 0f),
            (5.5f, GrapplePodY, 10f),
            (16f, GrapplePodY, -10f),
            (16f, GrapplePodY, 0f),
            (16f, GrapplePodY, 10f),
        };

        public static float GetInteriorCeilingY(float x, float z)
        {
            return AtriumOpening.ContainsPoint(x, z, margin: 0f)
                ? AtriumCeilingY
                : PerimeterCeilingY;
        }

        public static float GetMaxChaserPivotY(float x, float z)
        {
            return GetInteriorCeilingY(x, z) - EvadeChaserBrain.CeilingHeadClearance;
        }

        public static bool IsPointOnWalkableFloor(float x, float z, int floorIndex)
        {
            // Must be strictly inside the sealed indoor footprint (inside outer walls).
            if (!Footprint.ContainsPoint(x, z, margin: 1.5f))
            {
                return false;
            }

            // Upper floor has the open 2-story atrium cutout.
            if (floorIndex == 1 && AtriumOpening.ContainsPoint(x, z, margin: -0.5f))
            {
                return false;
            }

            // Ground floor: must not overlap any food-court planter island.
            if (floorIndex == 0)
            {
                for (int i = 0; i < FoodCourtIslands.Length; i++)
                {
                    if (FoodCourtIslands[i].ContainsPoint(x, z, margin: -0.8f))
                    {
                        return false;
                    }
                }
            }

            // Must not overlap any storefront center island on that floor.
            for (int i = 0; i < Storefronts.Length; i++)
            {
                EvadeMallStorefrontDef store = Storefronts[i];
                if (store.FloorIndex != floorIndex)
                {
                    continue;
                }

                EvadeMallRect island = GetStoreIslandRect(store);
                if (island.ContainsPoint(x, z, margin: -0.8f))
                {
                    return false;
                }
            }

            return true;
        }

        public static EvadeMallRect GetStoreIslandRect(in EvadeMallStorefrontDef store)
        {
            float cx = store.Bounds.CenterX;
            float cz = store.Bounds.CenterZ;
            float hx = store.IslandWidthX * 0.5f;
            float hz = store.IslandDepthZ * 0.5f;
            return new EvadeMallRect(cx - hx, cx + hx, cz - hz, cz + hz);
        }

        public static float GetMinEdgeGapBetweenFoodCourtIslands()
        {
            float minGap = float.MaxValue;
            for (int i = 0; i < FoodCourtIslands.Length; i++)
            {
                for (int j = i + 1; j < FoodCourtIslands.Length; j++)
                {
                    float gapX = Math.Max(0f, Math.Max(FoodCourtIslands[i].MinX - FoodCourtIslands[j].MaxX, FoodCourtIslands[j].MinX - FoodCourtIslands[i].MaxX));
                    float gapZ = Math.Max(0f, Math.Max(FoodCourtIslands[i].MinZ - FoodCourtIslands[j].MaxZ, FoodCourtIslands[j].MinZ - FoodCourtIslands[i].MaxZ));
                    float gap = (float)Math.Sqrt(gapX * gapX + gapZ * gapZ);
                    if (gap < minGap)
                    {
                        minGap = gap;
                    }
                }
            }

            return minGap;
        }
    }
}
