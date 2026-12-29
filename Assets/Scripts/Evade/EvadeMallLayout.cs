using System;
using System.Collections.Generic;

namespace Evade
{
    public enum EvadeMallZoneId : byte
    {
        CentralAtrium = 0,
        FoodCourt = 1,
        DepartmentStore = 2,
        Cinema = 3,
        ArcadePlayZone = 4,
        ParkingGarage = 5,
        BackOfHouse = 6,
        NorthConcourse = 7,
        WestConcourse = 8,
        EastConcourse = 9,
        // Expansion zones wrapping the 216x176 core out to 400x300 (3 floors)
        NorthRingConcourse = 10,
        SouthRingConcourse = 11,
        WestRingConcourse = 12,
        EastRingConcourse = 13,
        EastAnchorStore = 14,
        WestCourt = 15,
        EastCourt = 16,
        KidsPlayZone = 17,
        Supermarket = 18,
        NordicWarehouse = 19,
        BotanicalPlaza = 20,
        BowlingAlley = 21,
        SouthLoadingHub = 22,
        AutoCenter = 23,
    }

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
        public float Area => SizeX * SizeZ;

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

    public readonly struct EvadeMallZoneDef
    {
        public readonly EvadeMallZoneId Id;
        public readonly string Name;
        public readonly string SignLabel;
        public readonly EvadeMallRect Bounds;
        public readonly float CeilingY;
        public readonly int FloorCount;
        public readonly float AccentR;
        public readonly float AccentG;
        public readonly float AccentB;
        public readonly float LightR;
        public readonly float LightG;
        public readonly float LightB;

        public EvadeMallZoneDef(
            EvadeMallZoneId id,
            string name,
            string signLabel,
            EvadeMallRect bounds,
            float ceilingY,
            int floorCount,
            float accentR,
            float accentG,
            float accentB,
            float lightR,
            float lightG,
            float lightB)
        {
            Id = id;
            Name = name;
            SignLabel = signLabel;
            Bounds = bounds;
            CeilingY = ceilingY;
            FloorCount = floorCount;
            AccentR = accentR;
            AccentG = accentG;
            AccentB = accentB;
            LightR = lightR;
            LightG = lightG;
            LightB = lightB;
        }
    }

    public readonly struct EvadeMallPortalDef
    {
        public readonly string Name;
        public readonly EvadeMallZoneId ZoneA;
        public readonly EvadeMallZoneId ZoneB;
        public readonly float CenterX;
        public readonly float CenterZ;
        public readonly int FloorIndex;
        public readonly float FloorY;
        public readonly float Width;
        public readonly float Height;

        public EvadeMallPortalDef(
            string name,
            EvadeMallZoneId zoneA,
            EvadeMallZoneId zoneB,
            float centerX,
            float centerZ,
            int floorIndex,
            float floorY,
            float width,
            float height)
        {
            Name = name;
            ZoneA = zoneA;
            ZoneB = zoneB;
            CenterX = centerX;
            CenterZ = centerZ;
            FloorIndex = floorIndex;
            FloorY = floorY;
            Width = width;
            Height = height;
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
        public readonly EvadeMallZoneId ZoneId;
        public readonly float StartX;
        public readonly float StartZ;
        public readonly float EndX;
        public readonly float EndZ;
        public readonly float Width;
        public readonly float BottomY;
        public readonly float TopY;

        public float HorizontalRun
        {
            get
            {
                float dx = EndX - StartX;
                float dz = EndZ - StartZ;
                return (float)Math.Sqrt(dx * dx + dz * dz);
            }
        }

        public float VerticalRise => Math.Abs(TopY - BottomY);
        public float SlopeDegrees => (float)(Math.Atan2(VerticalRise, HorizontalRun) * (180.0 / Math.PI));

        public EvadeMallRampDef(
            string name,
            EvadeMallZoneId zoneId,
            float startX,
            float startZ,
            float endX,
            float endZ,
            float width,
            float bottomY,
            float topY)
        {
            Name = name;
            ZoneId = zoneId;
            StartX = startX;
            StartZ = startZ;
            EndX = endX;
            EndZ = endZ;
            Width = width;
            BottomY = bottomY;
            TopY = topY;
        }
    }

    public readonly struct EvadeMallSpawnDef
    {
        public readonly string Name;
        public readonly EvadeMallZoneId ZoneId;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly int FloorIndex;

        public EvadeMallSpawnDef(string name, EvadeMallZoneId zoneId, float x, float y, float z, int floorIndex)
        {
            Name = name;
            ZoneId = zoneId;
            X = x;
            Y = y;
            Z = z;
            FloorIndex = floorIndex;
        }
    }

    public readonly struct EvadeMallGrapplePodDef
    {
        public readonly string Name;
        public readonly EvadeMallZoneId ZoneId;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float TrussY;

        public EvadeMallGrapplePodDef(string name, EvadeMallZoneId zoneId, float x, float y, float z, float trussY)
        {
            Name = name;
            ZoneId = zoneId;
            X = x;
            Y = y;
            Z = z;
            TrussY = trussY;
        }
    }

    public readonly struct EvadeMallSignDef
    {
        public readonly string Name;
        public readonly EvadeMallZoneId ZoneId;
        public readonly string Label;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float YawDegrees;
        public readonly float Width;
        public readonly float Height;
        public readonly float AccentR;
        public readonly float AccentG;
        public readonly float AccentB;

        public EvadeMallSignDef(
            string name,
            EvadeMallZoneId zoneId,
            string label,
            float x,
            float y,
            float z,
            float yawDegrees,
            float width,
            float height,
            float accentR,
            float accentG,
            float accentB)
        {
            Name = name;
            ZoneId = zoneId;
            Label = label;
            X = x;
            Y = y;
            Z = z;
            YawDegrees = yawDegrees;
            Width = width;
            Height = height;
            AccentR = accentR;
            AccentG = accentG;
            AccentB = accentB;
        }
    }

    /// <summary>
    /// Pure-C# architectural specification for the massive 400m x 300m Mega Mall (EvadeMegaMall)
    /// pure-indoor map (3 floors, 120,000 m^2 footprint).
    /// Shared by EvadeMallSceneBuilder (Unity Editor), EvadeChaserServer (per-zone ceiling guards),
    /// and RegressionTests (bounds, ceiling, slope, connectivity, loop, and spawn verification).
    /// </summary>
    public static partial class EvadeMallLayout
    {
        public const int LayoutVersion = 14;
        public const string LayoutVersionMarkerPrefix = "EvadeMegaMall_LayoutVersion_";

        public static string GetLayoutVersionMarker(int version = LayoutVersion)
        {
            return LayoutVersionMarkerPrefix + version;
        }

        public static bool IsSceneVersionCurrent(string sceneYamlText, int expectedVersion = LayoutVersion)
        {
            if (string.IsNullOrEmpty(sceneYamlText))
            {
                return false;
            }

            string marker = GetLayoutVersionMarker(expectedVersion);
            int searchFrom = 0;
            while (searchFrom < sceneYamlText.Length)
            {
                int idx = sceneYamlText.IndexOf(marker, searchFrom, StringComparison.Ordinal);
                if (idx < 0)
                {
                    return false;
                }

                int end = idx + marker.Length;
                bool trailingDigit = end < sceneYamlText.Length && char.IsDigit(sceneYamlText[end]);
                if (!trailingDigit)
                {
                    return true;
                }

                searchFrom = end;
            }

            return false;
        }

        public const string SceneName = "EvadeMegaMall";
        public const string DisplayName = "Mega Mall";
        public const string SceneAssetPath = "Assets/Scenes/EvadeMegaMall.unity";
        public const string SceneFolderPath = "Assets/Scenes/EvadeMegaMall";
        public const string NavMeshAssetPath = "Assets/Scenes/EvadeMegaMall/NavMesh.asset";
        public const string MaterialsFolderPath = "Assets/Materials/EvadeMegaMall";

        // 400m x 300m sealed pure-indoor massive mall footprint wrapping the 216m x 176m central core.
        public const float HalfWidthX = 200f;
        public const float HalfDepthZ = 150f;
        public const float TotalWidthX = HalfWidthX * 2f;
        public const float TotalDepthZ = HalfDepthZ * 2f;

        // Inner 216m x 176m core dimensions (preserved inside the 400x300 shell)
        public const float CoreHalfWidthX = 108f;
        public const float CoreHalfDepthZ = 88f;
        public const float CoreTotalWidthX = CoreHalfWidthX * 2f;
        public const float CoreTotalDepthZ = CoreHalfDepthZ * 2f;

        // Primary stories & sub-levels (3 main floors: L1=0, L2=7, L3=14)
        public const float GroundFloorY = 0f;
        public const float MidSubLevelY = 3.5f;
        public const float UpperFloorY = 7f;
        public const float GarageTopDeckY = 10.5f;
        public const float ThirdFloorY = 14f;

        // Per-zone sealed interior ceiling heights (core 14..17.5m, 3-floor expansion 21..23.5m)
        public const float StandardCeilingY = 14.0f;
        public const float PerimeterCeilingY = 14.0f;
        public const float ArcadeCeilingY = 15.0f;
        public const float ConcourseVaultCeilingY = 15.5f;
        public const float FoodCourtVaultCeilingY = 15.5f;
        public const float ParkingGarageCeilingY = 16.5f;
        public const float AtriumCeilingY = 17.5f;
        public const float ExpansionCeilingY = 21.0f;
        public const float ExpansionVaultCeilingY = 23.5f;
        public const float MaxCeilingY = ExpansionVaultCeilingY;

        // Structural grid divisions
        public const float BohWestInnerX = -96f;
        public const float BohEastInnerX = 96f;
        public const float BohNorthInnerZ = 78f;
        public const float BohSouthInnerZ = -78f;
        public const float ServiceCorridorWidth = 10f;
        public const float WestEastBohWidth = 12f;

        public const float SpineHalfX = 34f;
        public const float AtriumOuterHalfZ = 28f;
        public const float AtriumHalfX = 24f;
        public const float AtriumHalfZ = 20f;
        public const float MezzanineWalkwayWidth = 8f;
        public const float ConcourseHalfZ = 14f;
        public const float ConcourseVaultHalfZ = 10f;

        // Strict nextbot & anti-cheese design guarantees
        public const float MinDoorwayWidth = 4.0f;
        public const float MinWalkableClearance = 4.0f;
        public const float MinDoorwayHeight = 5.8f;
        public const float MaxRampSlopeDegrees = 25.0f;
        public const float RailingHeight = 1.05f;
        public const float RailingGapWidth = 8.0f;
        public const float AtriumGrappleTrussY = 14.9f;
        public const float AtriumGrapplePodY = 13.4f;

        // NavMesh bake settings tuned for nextbots (agent radius 0.7, height 2.6, fast bake < 1 min)
        public const float NavAgentRadius = 0.7f;
        public const float NavAgentHeight = 2.6f;
        public const float NavAgentSlope = 35f;
        public const float NavAgentClimb = 0.75f;

        public static readonly EvadeMallRect Footprint = new EvadeMallRect(-HalfWidthX, HalfWidthX, -HalfDepthZ, HalfDepthZ);
        public static readonly EvadeMallRect CoreFootprint = new EvadeMallRect(-CoreHalfWidthX, CoreHalfWidthX, -CoreHalfDepthZ, CoreHalfDepthZ);
        public static readonly EvadeMallRect AtriumOpening = new EvadeMallRect(-AtriumHalfX, AtriumHalfX, -AtriumHalfZ, AtriumHalfZ);
        public static readonly EvadeMallRect AtriumZoneBounds = new EvadeMallRect(-SpineHalfX, SpineHalfX, -AtriumOuterHalfZ, AtriumOuterHalfZ);

        // Vaulted sub-regions inside zones with higher skylight ceilings
        public static readonly EvadeMallRect FoodCourtVaultBounds = new EvadeMallRect(-24f, 24f, -70f, -28f);
        public static readonly EvadeMallRect NorthConcourseVaultBounds = new EvadeMallRect(-14f, 14f, 28f, 78f);
        public static readonly EvadeMallRect WestConcourseVaultBounds = new EvadeMallRect(-96f, -34f, -10f, 10f);
        public static readonly EvadeMallRect EastConcourseVaultBounds = new EvadeMallRect(34f, 96f, -10f, 10f);
        public static readonly EvadeMallRect DeptStoreEscalatorWell = new EvadeMallRect(-74f, -56f, 39f, 53f);
        public static readonly EvadeMallRect ArcadePlayVoid = new EvadeMallRect(-88f, -42f, -70f, -22f);
        public static readonly EvadeMallRect GarageRampCore = new EvadeMallRect(59f, 71f, -78f, -14f);

        // Complete partition of the 216m x 176m interior into distinct themed zones
        public static readonly EvadeMallZoneDef[] Zones =
        {
            new EvadeMallZoneDef(
                EvadeMallZoneId.CentralAtrium, "Central Atrium", "CENTRAL ATRIUM",
                AtriumZoneBounds, AtriumCeilingY, 2,
                0.28f, 0.74f, 0.92f, 0.78f, 0.88f, 1.00f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.FoodCourt, "Food Court", "FOOD COURT",
                new EvadeMallRect(-34f, 34f, -78f, -28f), FoodCourtVaultCeilingY, 2,
                0.96f, 0.56f, 0.24f, 1.00f, 0.88f, 0.72f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.DepartmentStore, "Department Store", "DEPARTMENT STORE",
                new EvadeMallRect(-96f, -34f, 14f, 78f), StandardCeilingY, 2,
                0.78f, 0.30f, 0.42f, 1.00f, 0.94f, 0.86f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.Cinema, "Starlight Cinema", "CINEMA",
                new EvadeMallRect(34f, 96f, 14f, 78f), StandardCeilingY, 2,
                0.86f, 0.18f, 0.24f, 0.96f, 0.76f, 0.52f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.ArcadePlayZone, "Arcade & Play Zone", "ARCADE & PLAY ZONE",
                new EvadeMallRect(-96f, -34f, -78f, -14f), ArcadeCeilingY, 3,
                0.82f, 0.24f, 0.96f, 0.78f, 0.62f, 1.00f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.ParkingGarage, "Indoor Parking Garage", "PARKING GARAGE",
                new EvadeMallRect(34f, 96f, -78f, -14f), ParkingGarageCeilingY, 4,
                0.95f, 0.78f, 0.18f, 0.84f, 0.90f, 0.86f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.NorthConcourse, "North Retail Concourse", "NORTH CONCOURSE",
                new EvadeMallRect(-34f, 34f, 28f, 78f), ConcourseVaultCeilingY, 2,
                0.24f, 0.84f, 0.74f, 0.88f, 0.95f, 0.98f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.WestConcourse, "West Grand Concourse", "WEST CONCOURSE",
                new EvadeMallRect(-96f, -34f, -14f, 14f), ConcourseVaultCeilingY, 2,
                0.30f, 0.76f, 0.88f, 0.88f, 0.94f, 0.98f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.EastConcourse, "East Grand Concourse", "EAST CONCOURSE",
                new EvadeMallRect(34f, 96f, -14f, 14f), ConcourseVaultCeilingY, 2,
                0.92f, 0.64f, 0.26f, 0.96f, 0.92f, 0.86f),
            new EvadeMallZoneDef(
                EvadeMallZoneId.BackOfHouse, "Back-of-House & Loading Dock", "SERVICE / LOADING DOCK",
                Footprint, StandardCeilingY, 2,
                0.96f, 0.58f, 0.16f, 1.00f, 0.70f, 0.36f),
        };

        // Central Atrium dry tiered fountain landmark (x:[-3.2..3.2], z:[-3.2..3.2]) + 4 quadrant planter islands (>= 9.7m edge clearance!)
        public static readonly EvadeMallRect AtriumFountainBounds = new EvadeMallRect(-3.2f, 3.2f, -3.2f, 3.2f);
        public static readonly EvadeMallRect[] AtriumPlanterIslands =
        {
            new EvadeMallRect(-16.1f, -12.9f, 6.2f, 8.8f),
            new EvadeMallRect(12.9f, 16.1f, 6.2f, 8.8f),
            new EvadeMallRect(-16.1f, -12.9f, -8.8f, -6.2f),
            new EvadeMallRect(12.9f, 16.1f, -8.8f, -6.2f),
        };

        // Freestanding center concourse kiosks (leaves >= 4.5m chase lanes on BOTH sides, matching Canton Centre & Northridge)
        public static readonly EvadeMallRect[] ConcourseKiosks =
        {
            new EvadeMallRect(-2.0f, 2.0f, 40.5f, 44.5f),   // North Concourse South Kiosk
            new EvadeMallRect(-2.0f, 2.0f, 61.5f, 65.5f),   // North Concourse North Kiosk
            new EvadeMallRect(-58.0f, -54.0f, -1.8f, 1.8f), // West Concourse Center Kiosk
            new EvadeMallRect(54.0f, 58.0f, -1.8f, 1.8f),   // East Concourse Center Kiosk
        };

        // Department Store fitting-room cubicle strips along West interior wall (open-ended corridors, zero dead ends)
        public static readonly EvadeMallRect[] DeptStoreFittingRoomStrips =
        {
            new EvadeMallRect(-95.6f, -92.6f, 52.0f, 60.0f),
            new EvadeMallRect(-95.6f, -92.6f, 32.0f, 40.0f),
        };

        // Abandoned parked cars inside outer Parking Garage stalls (waist-to-head cover, clear of >= 7m drive aisles & ramps)
        public static readonly EvadeMallRect[] GarageParkedCarsDeck1A =
        {
            new EvadeMallRect(36.2f, 41.2f, -33.5f, -31.1f),
            new EvadeMallRect(36.2f, 41.2f, -55.5f, -53.1f),
        };
        public static readonly EvadeMallRect[] GarageParkedCarsDeck1B =
        {
            new EvadeMallRect(89.5f, 94.5f, -36.5f, -34.1f),
            new EvadeMallRect(89.5f, 94.5f, -58.5f, -56.1f),
        };
        public static readonly EvadeMallRect[] GarageParkedCarsDeck2A =
        {
            new EvadeMallRect(36.2f, 41.2f, -43.5f, -41.1f),
            new EvadeMallRect(36.2f, 41.2f, -66.5f, -64.1f),
        };
        public static readonly EvadeMallRect[] GarageParkedCarsDeck2B =
        {
            new EvadeMallRect(89.5f, 94.5f, -29.5f, -27.1f),
            new EvadeMallRect(89.5f, 94.5f, -52.5f, -50.1f),
        };

        // South Food Court wide open dining table islands (6 clusters, edge-to-edge >= 8.5m for clean chases & knockback)
        public static readonly EvadeMallRect[] FoodCourtIslands =
        {
            new EvadeMallRect(-18.0f, -14.0f, -42.0f, -39.0f),
            new EvadeMallRect(-2.0f, 2.0f, -42.0f, -39.0f),
            new EvadeMallRect(14.0f, 18.0f, -42.0f, -39.0f),
            new EvadeMallRect(-18.0f, -14.0f, -60.0f, -57.0f),
            new EvadeMallRect(-2.0f, 2.0f, -60.0f, -57.0f),
            new EvadeMallRect(14.0f, 18.0f, -60.0f, -57.0f),
        };

        // Department Store clothing rack / display aisle rows (both floors, >= 5.0m lanes, tight sightlines)
        public static readonly EvadeMallRect[] DeptStoreRackIslands =
        {
            // North apparel rows (z: 61..68)
            new EvadeMallRect(-88f, -79f, 62f, 64.2f),
            new EvadeMallRect(-70f, -60f, 62f, 64.2f),
            new EvadeMallRect(-51f, -42f, 62f, 64.2f),
            // West flanking rows around escalator well
            new EvadeMallRect(-88f, -81f, 44f, 46.2f),
            new EvadeMallRect(-88f, -81f, 31f, 33.2f),
            // East flanking rows around escalator well
            new EvadeMallRect(-49f, -42f, 44f, 46.2f),
            new EvadeMallRect(-49f, -42f, 31f, 33.2f),
            // South cosmetics / apparel rows (z: 22..24.2)
            new EvadeMallRect(-88f, -79f, 22f, 24.2f),
            new EvadeMallRect(-70f, -60f, 22f, 24.2f),
            new EvadeMallRect(-51f, -42f, 22f, 24.2f),
        };

        // Arcade ground-floor cabinet banks (spaced >= 4.5m apart around the central play structure)
        public static readonly EvadeMallRect[] ArcadeCabinetBanks =
        {
            new EvadeMallRect(-90f, -84f, -29f, -26.5f),
            new EvadeMallRect(-90f, -84f, -47f, -44.5f),
            new EvadeMallRect(-90f, -84f, -65f, -62.5f),
            new EvadeMallRect(-46f, -40f, -29f, -26.5f),
            new EvadeMallRect(-46f, -40f, -47f, -44.5f),
            new EvadeMallRect(-46f, -40f, -65f, -62.5f),
            new EvadeMallRect(-72f, -64f, -73f, -70.5f),
            new EvadeMallRect(-58f, -50f, -73f, -70.5f),
        };

        // 3 Dark Cinema Auditoriums side-by-side (Lobby occupies x: 34..52, Theaters x: 52..96)
        public static readonly EvadeMallRect[] CinemaTheaters =
        {
            new EvadeMallRect(52f, 96f, 14f, 35f), // Theater 1 (South)
            new EvadeMallRect(52f, 96f, 35f, 57f), // Theater 2 (Center)
            new EvadeMallRect(52f, 96f, 57f, 78f), // Theater 3 (North)
        };

        // All navigable ramps across the entire Mega-Mall (EVERY ramp <= 25 deg slope & >= 4.5m wide!)
        public static readonly EvadeMallRampDef[] AllRamps =
        {
            // 1. Central Atrium 4 Escalators (18m run, 7m rise => 21.25 deg, width 7.0m)
            new EvadeMallRampDef("Atrium_Escalator_NW", EvadeMallZoneId.CentralAtrium, -6f, 16.5f, -24f, 16.5f, 7.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Atrium_Escalator_NE", EvadeMallZoneId.CentralAtrium, 6f, 16.5f, 24f, 16.5f, 7.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Atrium_Escalator_SW", EvadeMallZoneId.CentralAtrium, -6f, -16.5f, -24f, -16.5f, 7.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Atrium_Escalator_SE", EvadeMallZoneId.CentralAtrium, 6f, -16.5f, 24f, -16.5f, 7.0f, GroundFloorY, UpperFloorY),

            // 2. Department Store Internal Criss-Cross Escalators (18m run, 7m rise => 21.25 deg, width 6.0m)
            new EvadeMallRampDef("DeptStore_Escalator_Up", EvadeMallZoneId.DepartmentStore, -74f, 49.5f, -56f, 49.5f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("DeptStore_Escalator_Down", EvadeMallZoneId.DepartmentStore, -56f, 42.5f, -74f, 42.5f, 6.0f, GroundFloorY, UpperFloorY),

            // 3. Cinema Lobby Escalator + 3 Sloped Dark Theater Ramps (34m run, 7m rise => 11.63 deg!)
            new EvadeMallRampDef("Cinema_Lobby_Ramp", EvadeMallZoneId.Cinema, 41f, 36f, 41f, 54f, 6.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Cinema_Theater1_Slope", EvadeMallZoneId.Cinema, 86f, 24.5f, 52f, 24.5f, 19.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Cinema_Theater2_Slope", EvadeMallZoneId.Cinema, 86f, 46.0f, 52f, 46.0f, 20.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("Cinema_Theater3_Slope", EvadeMallZoneId.Cinema, 86f, 67.5f, 52f, 67.5f, 19.0f, GroundFloorY, UpperFloorY),

            // 4. Arcade Climbable Play Structure Ramps (9.5m run, 3.5m rise => 20.22 deg, width 4.5m; 2 per tier => full loop!)
            new EvadeMallRampDef("Arcade_PlayRamp_GtoM_W", EvadeMallZoneId.ArcadePlayZone, -82.5f, -46f, -73f, -46f, 4.5f, GroundFloorY, MidSubLevelY),
            new EvadeMallRampDef("Arcade_PlayRamp_GtoM_E", EvadeMallZoneId.ArcadePlayZone, -47.5f, -46f, -57f, -46f, 4.5f, GroundFloorY, MidSubLevelY),
            new EvadeMallRampDef("Arcade_PlayRamp_MtoU_N", EvadeMallZoneId.ArcadePlayZone, -65f, -38f, -65f, -28.5f, 4.5f, MidSubLevelY, UpperFloorY),
            new EvadeMallRampDef("Arcade_PlayRamp_MtoU_S", EvadeMallZoneId.ArcadePlayZone, -65f, -54f, -65f, -63.5f, 4.5f, MidSubLevelY, UpperFloorY),

            // 5. Indoor Parking Garage 5-Ramp Spiral Concrete Helix (12m run, 3.5m rise => 16.26 deg, width 7.0m)
            new EvadeMallRampDef("Garage_Spiral_1A_to_1B_N", EvadeMallZoneId.ParkingGarage, 59f, -21f, 71f, -21f, 7.0f, GroundFloorY, MidSubLevelY),
            new EvadeMallRampDef("Garage_Spiral_1B_to_2A", EvadeMallZoneId.ParkingGarage, 71f, -33f, 59f, -33f, 7.0f, MidSubLevelY, UpperFloorY),
            new EvadeMallRampDef("Garage_Spiral_2A_to_2B_N", EvadeMallZoneId.ParkingGarage, 59f, -46f, 71f, -46f, 7.0f, UpperFloorY, GarageTopDeckY),
            new EvadeMallRampDef("Garage_Spiral_2B_to_2A_S", EvadeMallZoneId.ParkingGarage, 71f, -59f, 59f, -59f, 7.0f, GarageTopDeckY, UpperFloorY),
            new EvadeMallRampDef("Garage_Spiral_1A_to_1B_S", EvadeMallZoneId.ParkingGarage, 59f, -71f, 71f, -71f, 7.0f, GroundFloorY, MidSubLevelY),

            // 6. Back-of-House Service Tunnels 2 Wide Ramps (18m run, 7m rise => 21.25 deg, width 5.0m)
            new EvadeMallRampDef("BOH_ServiceRamp_West", EvadeMallZoneId.BackOfHouse, -102f, -38f, -102f, -20f, 5.0f, GroundFloorY, UpperFloorY),
            new EvadeMallRampDef("BOH_ServiceRamp_East", EvadeMallZoneId.BackOfHouse, 102f, 20f, 102f, 38f, 5.0f, GroundFloorY, UpperFloorY),
        };

        // 12 Interconnected 3-Exit Storefronts along North Retail Concourse (8) + West/East Concourses (4)
        // Reuses the proven 3-exit storefront loop pattern (Front >= 7m, Rear >= 6m, Side >= 6m)
        public static readonly EvadeMallStorefrontDef[] Storefronts =
        {
            // North Retail Wing - Ground Floor (y = 0)
            new EvadeMallStorefrontDef(
                "Banana Mart", 0, GroundFloorY,
                new EvadeMallRect(-34f, -14f, 30f, 51f),
                0.95f, 0.82f, 0.22f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Mega Electronics", 0, GroundFloorY,
                new EvadeMallRect(-34f, -14f, 55f, 76f),
                0.24f, 0.56f, 0.96f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Vinyl & VHS Vault", 0, GroundFloorY,
                new EvadeMallRect(14f, 34f, 30f, 51f),
                0.88f, 0.26f, 0.42f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Shoe Locker", 0, GroundFloorY,
                new EvadeMallRect(14f, 34f, 55f, 76f),
                0.95f, 0.48f, 0.18f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),

            // North Retail Wing - Upper Floor (y = 7)
            new EvadeMallStorefrontDef(
                "Retro Fashion Loft", 1, UpperFloorY,
                new EvadeMallRect(-34f, -14f, 30f, 51f),
                0.92f, 0.42f, 0.68f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Toy Emporium", 1, UpperFloorY,
                new EvadeMallRect(-34f, -14f, 55f, 76f),
                0.38f, 0.92f, 0.62f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Book Nook", 1, UpperFloorY,
                new EvadeMallRect(14f, 34f, 30f, 51f),
                0.84f, 0.68f, 0.36f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),
            new EvadeMallStorefrontDef(
                "Sports Outlet", 1, UpperFloorY,
                new EvadeMallRect(14f, 34f, 55f, 76f),
                0.20f, 0.80f, 0.56f,
                frontDoorWidth: 7.5f, rearDoorWidth: 6.5f, sideDoorWidth: 6.5f,
                islandWidthX: 2.2f, islandDepthZ: 4.5f),

            // West & East Grand Concourse Inline Boutiques (Ground Floor + Upper Floor, 3 exits each)
            // West boutiques sit at x:[-88..-68] with RearWall opening straight into flat Arcade (S) & Dept Store (N)
            new EvadeMallStorefrontDef(
                "West Tech Kiosk Shop", 0, GroundFloorY,
                new EvadeMallRect(-88f, -68f, -14f, -7.5f),
                0.18f, 0.84f, 0.94f,
                frontDoorWidth: 6.5f, rearDoorWidth: 6.0f, sideDoorWidth: 4.5f,
                islandWidthX: 2.0f, islandDepthZ: 1.8f),
            new EvadeMallStorefrontDef(
                "West Jewelry Gallery", 1, UpperFloorY,
                new EvadeMallRect(-88f, -68f, 7.5f, 14f),
                0.90f, 0.78f, 0.32f,
                frontDoorWidth: 6.5f, rearDoorWidth: 6.0f, sideDoorWidth: 4.5f,
                islandWidthX: 2.0f, islandDepthZ: 1.8f),
            // East boutiques are 3-exit concourse pavilions (Front, West, East exits - never clipping Theater slopes or Garage decks)
            new EvadeMallStorefrontDef(
                "East Candy Palace", 0, GroundFloorY,
                new EvadeMallRect(66f, 86f, 7.5f, 13.5f),
                0.96f, 0.36f, 0.64f,
                frontDoorWidth: 6.5f, rearDoorWidth: 4.5f, sideDoorWidth: 4.5f,
                islandWidthX: 2.0f, islandDepthZ: 1.6f),
            new EvadeMallStorefrontDef(
                "East Auto & Parts Lounge", 1, UpperFloorY,
                new EvadeMallRect(66f, 86f, -13.5f, -7.5f),
                0.95f, 0.66f, 0.18f,
                frontDoorWidth: 6.5f, rearDoorWidth: 4.5f, sideDoorWidth: 4.5f,
                islandWidthX: 2.0f, islandDepthZ: 1.6f),
        };

        // Explicit inter-zone portals (>= 4.5m wide, >= 5.8m tall) proving every zone is a multi-exit loop
        public static readonly EvadeMallPortalDef[] Portals =
        {
            // Central Atrium <-> 4 Main Wings (Ground & Upper)
            new EvadeMallPortalDef("Atrium_to_NorthConcourse_GF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.NorthConcourse, 0f, 28f, 0, GroundFloorY, 20f, 6.4f),
            new EvadeMallPortalDef("Atrium_to_NorthConcourse_UF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.NorthConcourse, 0f, 28f, 1, UpperFloorY, 20f, 6.8f),
            new EvadeMallPortalDef("Atrium_to_FoodCourt_GF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.FoodCourt, 0f, -28f, 0, GroundFloorY, 28f, 6.4f),
            new EvadeMallPortalDef("Atrium_to_FoodCourt_UF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.FoodCourt, 0f, -28f, 1, UpperFloorY, 16f, 6.8f),
            new EvadeMallPortalDef("Atrium_to_WestConcourse_GF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.WestConcourse, -34f, 0f, 0, GroundFloorY, 18f, 6.4f),
            new EvadeMallPortalDef("Atrium_to_WestConcourse_UF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.WestConcourse, -34f, 0f, 1, UpperFloorY, 18f, 6.8f),
            new EvadeMallPortalDef("Atrium_to_EastConcourse_GF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.EastConcourse, 34f, 0f, 0, GroundFloorY, 18f, 6.4f),
            new EvadeMallPortalDef("Atrium_to_EastConcourse_UF", EvadeMallZoneId.CentralAtrium, EvadeMallZoneId.EastConcourse, 34f, 0f, 1, UpperFloorY, 18f, 6.8f),

            // Department Store <-> WestConcourse, NorthConcourse (via stores), BackOfHouse (W & N)
            new EvadeMallPortalDef("DeptStore_to_WestConcourse_GF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.WestConcourse, -52f, 14f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("DeptStore_to_WestConcourse_UF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.WestConcourse, -52f, 14f, 1, UpperFloorY, 10f, 6.4f),
            new EvadeMallPortalDef("DeptStore_to_NorthConcourse_GF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.NorthConcourse, -34f, 40.5f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("DeptStore_to_NorthConcourse_UF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.NorthConcourse, -34f, 65.5f, 1, UpperFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("DeptStore_to_BOH_West_GF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.BackOfHouse, -96f, 46f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("DeptStore_to_BOH_North_GF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.BackOfHouse, -65f, 78f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("DeptStore_to_BOH_North_UF", EvadeMallZoneId.DepartmentStore, EvadeMallZoneId.BackOfHouse, -65f, 78f, 1, UpperFloorY, 6.5f, 6.0f),

            // Cinema <-> EastConcourse, NorthConcourse (via stores), BackOfHouse (E & N)
            new EvadeMallPortalDef("Cinema_to_EastConcourse_GF", EvadeMallZoneId.Cinema, EvadeMallZoneId.EastConcourse, 43f, 14f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("Cinema_to_EastConcourse_UF", EvadeMallZoneId.Cinema, EvadeMallZoneId.EastConcourse, 43f, 14f, 1, UpperFloorY, 10f, 6.4f),
            new EvadeMallPortalDef("Cinema_to_NorthConcourse_GF", EvadeMallZoneId.Cinema, EvadeMallZoneId.NorthConcourse, 34f, 40.5f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("Cinema_to_NorthConcourse_UF", EvadeMallZoneId.Cinema, EvadeMallZoneId.NorthConcourse, 34f, 65.5f, 1, UpperFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("Cinema_to_BOH_East_GF", EvadeMallZoneId.Cinema, EvadeMallZoneId.BackOfHouse, 96f, 46f, 0, GroundFloorY, 6.0f, 6.0f),
            new EvadeMallPortalDef("Cinema_to_BOH_North_GF", EvadeMallZoneId.Cinema, EvadeMallZoneId.BackOfHouse, 43f, 78f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("Cinema_to_BOH_North_UF", EvadeMallZoneId.Cinema, EvadeMallZoneId.BackOfHouse, 43f, 78f, 1, UpperFloorY, 6.5f, 6.0f),

            // Arcade & Kids Play Zone <-> WestConcourse, FoodCourt, BackOfHouse (W & S)
            new EvadeMallPortalDef("Arcade_to_WestConcourse_GF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.WestConcourse, -52f, -14f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("Arcade_to_WestConcourse_UF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.WestConcourse, -52f, -14f, 1, UpperFloorY, 10f, 6.4f),
            new EvadeMallPortalDef("Arcade_to_FoodCourt_GF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.FoodCourt, -34f, -46f, 0, GroundFloorY, 8.0f, 6.2f),
            new EvadeMallPortalDef("Arcade_to_FoodCourt_UF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.FoodCourt, -34f, -46f, 1, UpperFloorY, 8.0f, 6.2f),
            new EvadeMallPortalDef("Arcade_to_BOH_West_GF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.BackOfHouse, -96f, -46f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("Arcade_to_BOH_South_GF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.BackOfHouse, -65f, -78f, 0, GroundFloorY, 6.5f, 6.0f),
            new EvadeMallPortalDef("Arcade_to_BOH_South_UF", EvadeMallZoneId.ArcadePlayZone, EvadeMallZoneId.BackOfHouse, -65f, -78f, 1, UpperFloorY, 6.5f, 6.0f),

            // Indoor Parking Garage <-> EastConcourse, FoodCourt, BackOfHouse (S & E)
            new EvadeMallPortalDef("Garage_to_EastConcourse_GF", EvadeMallZoneId.ParkingGarage, EvadeMallZoneId.EastConcourse, 46f, -14f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("Garage_to_EastConcourse_UF", EvadeMallZoneId.ParkingGarage, EvadeMallZoneId.EastConcourse, 46f, -14f, 1, UpperFloorY, 10f, 6.4f),
            new EvadeMallPortalDef("Garage_to_FoodCourt_GF", EvadeMallZoneId.ParkingGarage, EvadeMallZoneId.FoodCourt, 34f, -46f, 0, GroundFloorY, 8.0f, 6.2f),
            new EvadeMallPortalDef("Garage_to_FoodCourt_UF", EvadeMallZoneId.ParkingGarage, EvadeMallZoneId.FoodCourt, 34f, -46f, 1, UpperFloorY, 8.0f, 6.2f),
            new EvadeMallPortalDef("Garage_to_BOH_South_GF", EvadeMallZoneId.ParkingGarage, EvadeMallZoneId.BackOfHouse, 46f, -78f, 0, GroundFloorY, 8.0f, 6.0f),
            new EvadeMallPortalDef("Garage_to_BOH_South_UF", EvadeMallZoneId.ParkingGarage, EvadeMallZoneId.BackOfHouse, 46f, -78f, 1, UpperFloorY, 8.0f, 6.0f),

            // Concourses <-> BackOfHouse & FoodCourt <-> South BOH
            new EvadeMallPortalDef("NorthConcourse_to_BOH_GF", EvadeMallZoneId.NorthConcourse, EvadeMallZoneId.BackOfHouse, 0f, 78f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("NorthConcourse_to_BOH_UF", EvadeMallZoneId.NorthConcourse, EvadeMallZoneId.BackOfHouse, 0f, 78f, 1, UpperFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("FoodCourt_to_BOH_GF", EvadeMallZoneId.FoodCourt, EvadeMallZoneId.BackOfHouse, 0f, -78f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("FoodCourt_to_BOH_UF", EvadeMallZoneId.FoodCourt, EvadeMallZoneId.BackOfHouse, 0f, -78f, 1, UpperFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("WestConcourse_to_BOH_GF", EvadeMallZoneId.WestConcourse, EvadeMallZoneId.BackOfHouse, -96f, 0f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("WestConcourse_to_BOH_UF", EvadeMallZoneId.WestConcourse, EvadeMallZoneId.BackOfHouse, -96f, 0f, 1, UpperFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("EastConcourse_to_BOH_GF", EvadeMallZoneId.EastConcourse, EvadeMallZoneId.BackOfHouse, 96f, 0f, 0, GroundFloorY, 10f, 6.2f),
            new EvadeMallPortalDef("EastConcourse_to_BOH_UF", EvadeMallZoneId.EastConcourse, EvadeMallZoneId.BackOfHouse, 96f, 0f, 1, UpperFloorY, 10f, 6.2f),
        };

        // 32 Player Spawns distributed evenly across all zones and stories (16 Ground/Sub, 16 Upper)
        public static readonly EvadeMallSpawnDef[] PlayerSpawns =
        {
            // Central Atrium (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_AtriumN", EvadeMallZoneId.CentralAtrium, 0f, 1.0f, 8.5f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_AtriumS", EvadeMallZoneId.CentralAtrium, 0f, 1.0f, -8.5f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_AtriumN", EvadeMallZoneId.CentralAtrium, 0f, 8.0f, 24f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_AtriumS", EvadeMallZoneId.CentralAtrium, 0f, 8.0f, -24f, 1),

            // Food Court (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_FoodCourtW", EvadeMallZoneId.FoodCourt, -10f, 1.0f, -49f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_FoodCourtE", EvadeMallZoneId.FoodCourt, 10f, 1.0f, -49f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_FoodCourtBalcW", EvadeMallZoneId.FoodCourt, -29f, 8.0f, -50f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_FoodCourtBalcE", EvadeMallZoneId.FoodCourt, 29f, 8.0f, -50f, 1),

            // Department Store (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_DeptStoreSW", EvadeMallZoneId.DepartmentStore, -84f, 1.0f, 38f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_DeptStoreNE", EvadeMallZoneId.DepartmentStore, -46f, 1.0f, 54f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_DeptStoreNW", EvadeMallZoneId.DepartmentStore, -84f, 8.0f, 56f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_DeptStoreSE", EvadeMallZoneId.DepartmentStore, -46f, 8.0f, 38f, 1),

            // Cinema (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_CinemaLobby", EvadeMallZoneId.Cinema, 46f, 1.0f, 28f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_CinemaTheater2Front", EvadeMallZoneId.Cinema, 90f, 1.0f, 46f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_CinemaLobbyN", EvadeMallZoneId.Cinema, 46f, 8.0f, 62f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_CinemaLobbyS", EvadeMallZoneId.Cinema, 46f, 8.0f, 22f, 1),

            // Arcade & Play Zone (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_ArcadeN", EvadeMallZoneId.ArcadePlayZone, -65f, 1.0f, -24f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_ArcadeS", EvadeMallZoneId.ArcadePlayZone, -78f, 1.0f, -66f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_ArcadeCatwalkW", EvadeMallZoneId.ArcadePlayZone, -92f, 8.0f, -46f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_ArcadeCatwalkE", EvadeMallZoneId.ArcadePlayZone, -38f, 8.0f, -46f, 1),

            // Indoor Parking Garage (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_GarageDeck1A", EvadeMallZoneId.ParkingGarage, 46f, 1.0f, -38f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_Mid_GarageDeck1B", EvadeMallZoneId.ParkingGarage, 83f, 4.5f, -46f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_GarageDeck2A", EvadeMallZoneId.ParkingGarage, 46f, 8.0f, -54f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_Top_GarageDeck2B", EvadeMallZoneId.ParkingGarage, 83f, 11.5f, -46f, 1),

            // Main Concourses & Inline Stores (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_NorthConcourse", EvadeMallZoneId.NorthConcourse, 0f, 1.0f, 52f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_NorthConcourse", EvadeMallZoneId.NorthConcourse, 0f, 8.0f, 52f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_GF_WestConcourse", EvadeMallZoneId.WestConcourse, -64f, 1.0f, 0f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_EastConcourse", EvadeMallZoneId.EastConcourse, 64f, 8.0f, 10.5f, 1),

            // Back-of-House & Loading Dock (4)
            new EvadeMallSpawnDef("PlayerSpawn_GF_LoadingDockW", EvadeMallZoneId.BackOfHouse, -102f, 1.0f, 6f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_GF_ServiceEast", EvadeMallZoneId.BackOfHouse, 102f, 1.0f, -18f, 0),
            new EvadeMallSpawnDef("PlayerSpawn_UF_ServiceNorth", EvadeMallZoneId.BackOfHouse, 0f, 8.0f, 83f, 1),
            new EvadeMallSpawnDef("PlayerSpawn_UF_ServiceSouth", EvadeMallZoneId.BackOfHouse, 0f, 8.0f, -83f, 1),
        };

        // 28 Chaser Spawns spread across every zone, perimeter loop, and floor (14 Ground/Sub, 14 Upper)
        public static readonly EvadeMallSpawnDef[] ChaserSpawns =
        {
            // Ground / Mid Floor (14)
            new EvadeMallSpawnDef("ChaserSpawn_GF_AtriumCenter", EvadeMallZoneId.CentralAtrium, -11.0f, 0.2f, 0f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_FoodCourtCenter", EvadeMallZoneId.FoodCourt, 0f, 0.2f, -50f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_DeptStoreNW", EvadeMallZoneId.DepartmentStore, -84f, 0.2f, 70f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_DeptStoreSE", EvadeMallZoneId.DepartmentStore, -46f, 0.2f, 18f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_CinemaTheater1", EvadeMallZoneId.Cinema, 90f, 0.2f, 24.5f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_CinemaTheater3", EvadeMallZoneId.Cinema, 90f, 0.2f, 67.5f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ArcadeSW", EvadeMallZoneId.ArcadePlayZone, -86f, 0.2f, -72f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_ArcadeNE", EvadeMallZoneId.ArcadePlayZone, -44f, 0.2f, -20f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_GarageDeck1A_S", EvadeMallZoneId.ParkingGarage, 46f, 0.2f, -64f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_Mid_GarageDeck1B_N", EvadeMallZoneId.ParkingGarage, 83f, 3.7f, -24f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_NorthConcourse", EvadeMallZoneId.NorthConcourse, 6.5f, 0.2f, 64f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_BOH_NW", EvadeMallZoneId.BackOfHouse, -102f, 0.2f, 83f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_BOH_SE", EvadeMallZoneId.BackOfHouse, 102f, 0.2f, -83f, 0),
            new EvadeMallSpawnDef("ChaserSpawn_GF_BOH_SW", EvadeMallZoneId.BackOfHouse, -102f, 0.2f, -83f, 0),

            // Upper / Top Floor (14)
            new EvadeMallSpawnDef("ChaserSpawn_UF_AtriumW", EvadeMallZoneId.CentralAtrium, -29f, 7.2f, 0f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_AtriumE", EvadeMallZoneId.CentralAtrium, 29f, 7.2f, 0f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_FoodCourtS", EvadeMallZoneId.FoodCourt, 0f, 7.2f, -74f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_DeptStoreN", EvadeMallZoneId.DepartmentStore, -65f, 7.2f, 70f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_CinemaLobby", EvadeMallZoneId.Cinema, 46f, 7.2f, 46f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ArcadeN", EvadeMallZoneId.ArcadePlayZone, -65f, 7.2f, -18f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_ArcadePlayBridge", EvadeMallZoneId.ArcadePlayZone, -65f, 7.2f, -25.5f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_GarageDeck2A_N", EvadeMallZoneId.ParkingGarage, 46f, 7.2f, -24f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_Top_GarageDeck2B_S", EvadeMallZoneId.ParkingGarage, 83f, 10.7f, -64f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_WestConcourse", EvadeMallZoneId.WestConcourse, -50f, 7.2f, 10.5f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_EastConcourse", EvadeMallZoneId.EastConcourse, 50f, 7.2f, -10.5f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_BOH_NE", EvadeMallZoneId.BackOfHouse, 102f, 7.2f, 83f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_BOH_West", EvadeMallZoneId.BackOfHouse, -102f, 7.2f, 0f, 1),
            new EvadeMallSpawnDef("ChaserSpawn_UF_BOH_South", EvadeMallZoneId.BackOfHouse, -40f, 7.2f, -83f, 1),
        };

        // 36 Overhead Grapple Anchor Pods across ALL tall vaulted spaces (with anti-stand ceiling clips)
        public static readonly EvadeMallGrapplePodDef[] GrapplePods =
        {
            // Central Atrium (12 pods under 17.5m skylight)
            new EvadeMallGrapplePodDef("AtriumPod_00", EvadeMallZoneId.CentralAtrium, -16f, AtriumGrapplePodY, -10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_01", EvadeMallZoneId.CentralAtrium, -16f, AtriumGrapplePodY, 0f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_02", EvadeMallZoneId.CentralAtrium, -16f, AtriumGrapplePodY, 10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_03", EvadeMallZoneId.CentralAtrium, -5.5f, AtriumGrapplePodY, -10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_04", EvadeMallZoneId.CentralAtrium, -5.5f, AtriumGrapplePodY, 0f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_05", EvadeMallZoneId.CentralAtrium, -5.5f, AtriumGrapplePodY, 10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_06", EvadeMallZoneId.CentralAtrium, 5.5f, AtriumGrapplePodY, -10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_07", EvadeMallZoneId.CentralAtrium, 5.5f, AtriumGrapplePodY, 0f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_08", EvadeMallZoneId.CentralAtrium, 5.5f, AtriumGrapplePodY, 10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_09", EvadeMallZoneId.CentralAtrium, 16f, AtriumGrapplePodY, -10f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_10", EvadeMallZoneId.CentralAtrium, 16f, AtriumGrapplePodY, 0f, AtriumGrappleTrussY),
            new EvadeMallGrapplePodDef("AtriumPod_11", EvadeMallZoneId.CentralAtrium, 16f, AtriumGrapplePodY, 10f, AtriumGrappleTrussY),

            // Food Court Open Hall (6 pods under 15.5m vault)
            new EvadeMallGrapplePodDef("FoodCourtPod_00", EvadeMallZoneId.FoodCourt, -12f, 12.2f, -38f, 13.5f),
            new EvadeMallGrapplePodDef("FoodCourtPod_01", EvadeMallZoneId.FoodCourt, 0f, 12.2f, -38f, 13.5f),
            new EvadeMallGrapplePodDef("FoodCourtPod_02", EvadeMallZoneId.FoodCourt, 12f, 12.2f, -38f, 13.5f),
            new EvadeMallGrapplePodDef("FoodCourtPod_03", EvadeMallZoneId.FoodCourt, -12f, 12.2f, -58f, 13.5f),
            new EvadeMallGrapplePodDef("FoodCourtPod_04", EvadeMallZoneId.FoodCourt, 0f, 12.2f, -58f, 13.5f),
            new EvadeMallGrapplePodDef("FoodCourtPod_05", EvadeMallZoneId.FoodCourt, 12f, 12.2f, -58f, 13.5f),

            // Arcade & Kids Play Hall (6 pods under 15.0m hall over play structure)
            new EvadeMallGrapplePodDef("ArcadePod_00", EvadeMallZoneId.ArcadePlayZone, -76f, 11.9f, -36f, 13.1f),
            new EvadeMallGrapplePodDef("ArcadePod_01", EvadeMallZoneId.ArcadePlayZone, -65f, 11.9f, -36f, 13.1f),
            new EvadeMallGrapplePodDef("ArcadePod_02", EvadeMallZoneId.ArcadePlayZone, -54f, 11.9f, -36f, 13.1f),
            new EvadeMallGrapplePodDef("ArcadePod_03", EvadeMallZoneId.ArcadePlayZone, -76f, 11.9f, -56f, 13.1f),
            new EvadeMallGrapplePodDef("ArcadePod_04", EvadeMallZoneId.ArcadePlayZone, -65f, 11.9f, -56f, 13.1f),
            new EvadeMallGrapplePodDef("ArcadePod_05", EvadeMallZoneId.ArcadePlayZone, -54f, 11.9f, -56f, 13.1f),

            // North Retail Concourse (4 pods under 15.5m vault)
            new EvadeMallGrapplePodDef("NorthConcoursePod_00", EvadeMallZoneId.NorthConcourse, -5f, 12.2f, 40f, 13.5f),
            new EvadeMallGrapplePodDef("NorthConcoursePod_01", EvadeMallZoneId.NorthConcourse, 5f, 12.2f, 40f, 13.5f),
            new EvadeMallGrapplePodDef("NorthConcoursePod_02", EvadeMallZoneId.NorthConcourse, -5f, 12.2f, 64f, 13.5f),
            new EvadeMallGrapplePodDef("NorthConcoursePod_03", EvadeMallZoneId.NorthConcourse, 5f, 12.2f, 64f, 13.5f),

            // West & East Grand Concourses (4 pods each under 15.5m vault)
            new EvadeMallGrapplePodDef("WestConcoursePod_00", EvadeMallZoneId.WestConcourse, -50f, 12.2f, -3f, 13.5f),
            new EvadeMallGrapplePodDef("WestConcoursePod_01", EvadeMallZoneId.WestConcourse, -50f, 12.2f, 3f, 13.5f),
            new EvadeMallGrapplePodDef("WestConcoursePod_02", EvadeMallZoneId.WestConcourse, -78f, 12.2f, -3f, 13.5f),
            new EvadeMallGrapplePodDef("WestConcoursePod_03", EvadeMallZoneId.WestConcourse, -78f, 12.2f, 3f, 13.5f),

            new EvadeMallGrapplePodDef("EastConcoursePod_00", EvadeMallZoneId.EastConcourse, 50f, 12.2f, -3f, 13.5f),
            new EvadeMallGrapplePodDef("EastConcoursePod_01", EvadeMallZoneId.EastConcourse, 50f, 12.2f, 3f, 13.5f),
            new EvadeMallGrapplePodDef("EastConcoursePod_02", EvadeMallZoneId.EastConcourse, 78f, 12.2f, -3f, 13.5f),
            new EvadeMallGrapplePodDef("EastConcoursePod_03", EvadeMallZoneId.EastConcourse, 78f, 12.2f, 3f, 13.5f),
        };

        // Colored overhead & wall signage naming every themed zone for instant player orientation
        public static readonly EvadeMallSignDef[] ZoneSigns =
        {
            new EvadeMallSignDef("Sign_FoodCourt_Atrium", EvadeMallZoneId.FoodCourt, "FOOD COURT", 0f, 5.45f, -20.0f, 180f, 12f, 1.4f, 0.96f, 0.56f, 0.24f),
            new EvadeMallSignDef("Sign_FoodCourt_Upper", EvadeMallZoneId.FoodCourt, "FOOD COURT", 0f, 12.2f, -20.0f, 180f, 12f, 1.4f, 0.96f, 0.56f, 0.24f),
            new EvadeMallSignDef("Sign_NorthConcourse_Atrium", EvadeMallZoneId.NorthConcourse, "NORTH SHOPS", 0f, 6.1f, 28.4f, 0f, 12f, 1.4f, 0.24f, 0.84f, 0.74f),
            new EvadeMallSignDef("Sign_WestConcourse_Atrium", EvadeMallZoneId.WestConcourse, "DEPT STORE  |  ARCADE", -34.4f, 6.1f, 0f, -90f, 13f, 1.4f, 0.30f, 0.76f, 0.88f),
            new EvadeMallSignDef("Sign_EastConcourse_Atrium", EvadeMallZoneId.EastConcourse, "CINEMA  |  PARKING", 34.4f, 6.1f, 0f, 90f, 13f, 1.4f, 0.92f, 0.64f, 0.26f),
            new EvadeMallSignDef("Sign_DeptStore_Concourse", EvadeMallZoneId.DepartmentStore, "DEPARTMENT STORE", -62.5f, 6.1f, 13.6f, 0f, 9.4f, 1.3f, 0.78f, 0.30f, 0.42f),
            new EvadeMallSignDef("Sign_DeptStore_Upper", EvadeMallZoneId.DepartmentStore, "DEPARTMENT STORE L2", -62.5f, 13.0f, 13.6f, 0f, 9.4f, 1.3f, 0.78f, 0.30f, 0.42f),
            new EvadeMallSignDef("Sign_Cinema_Concourse", EvadeMallZoneId.Cinema, "STARLIGHT CINEMA", 43f, 6.1f, 13.6f, 0f, 11f, 1.3f, 0.86f, 0.18f, 0.24f),
            new EvadeMallSignDef("Sign_Cinema_Upper", EvadeMallZoneId.Cinema, "THEATERS 1 - 3", 43f, 13.0f, 13.6f, 0f, 11f, 1.3f, 0.86f, 0.18f, 0.24f),
            new EvadeMallSignDef("Sign_Arcade_Concourse", EvadeMallZoneId.ArcadePlayZone, "ARCADE & PLAY ZONE", -62.5f, 6.1f, -13.6f, 180f, 9.4f, 1.3f, 0.82f, 0.24f, 0.96f),
            new EvadeMallSignDef("Sign_Arcade_FoodCourt", EvadeMallZoneId.ArcadePlayZone, "ARCADE & PLAY ZONE", -34.4f, 6.1f, -46f, -90f, 10f, 1.3f, 0.82f, 0.24f, 0.96f),
            new EvadeMallSignDef("Sign_Garage_Concourse", EvadeMallZoneId.ParkingGarage, "PARKING GARAGE", 46f, 6.1f, -13.6f, 180f, 11f, 1.3f, 0.95f, 0.78f, 0.18f),
            new EvadeMallSignDef("Sign_Garage_FoodCourt", EvadeMallZoneId.ParkingGarage, "PARKING GARAGE", 34.4f, 6.1f, -46f, 90f, 10f, 1.3f, 0.95f, 0.78f, 0.18f),
            new EvadeMallSignDef("Sign_BOH_WestDock", EvadeMallZoneId.BackOfHouse, "LOADING DOCK / SERVICE", -95.6f, 6.1f, 0f, -90f, 10f, 1.2f, 0.96f, 0.58f, 0.16f),
            new EvadeMallSignDef("Sign_BOH_EastTunnel", EvadeMallZoneId.BackOfHouse, "SERVICE TUNNEL", 95.6f, 6.1f, 0f, 90f, 10f, 1.2f, 0.96f, 0.58f, 0.16f),
            // Sub-zone wayfinding markers (Theater numbers & Parking Garage concrete deck markers)
            new EvadeMallSignDef("Sign_Cinema_T1", EvadeMallZoneId.Cinema, "THEATER 1", 51.5f, 13.0f, 24.5f, -90f, 6.2f, 1.0f, 0.86f, 0.18f, 0.24f),
            new EvadeMallSignDef("Sign_Cinema_T2", EvadeMallZoneId.Cinema, "THEATER 2", 51.5f, 13.0f, 46.0f, -90f, 6.2f, 1.0f, 0.86f, 0.18f, 0.24f),
            new EvadeMallSignDef("Sign_Cinema_T3", EvadeMallZoneId.Cinema, "THEATER 3", 51.5f, 13.0f, 67.5f, -90f, 6.2f, 1.0f, 0.86f, 0.18f, 0.24f),
            new EvadeMallSignDef("Sign_Garage_1A", EvadeMallZoneId.ParkingGarage, "DECK 1A", 58.2f, 5.2f, -38f, 90f, 5.5f, 1.0f, 0.95f, 0.78f, 0.18f),
            new EvadeMallSignDef("Sign_Garage_1B", EvadeMallZoneId.ParkingGarage, "DECK 1B", 71.8f, 8.7f, -38f, -90f, 5.5f, 1.0f, 0.95f, 0.78f, 0.18f),
            new EvadeMallSignDef("Sign_Garage_2A", EvadeMallZoneId.ParkingGarage, "DECK 2A", 58.2f, 12.2f, -54f, 90f, 5.5f, 1.0f, 0.95f, 0.78f, 0.18f),
            new EvadeMallSignDef("Sign_Garage_2B", EvadeMallZoneId.ParkingGarage, "DECK 2B", 71.8f, 15.2f, -54f, -90f, 5.5f, 1.0f, 0.95f, 0.78f, 0.18f),
        };

        public static EvadeMallZoneId GetZoneAt(float x, float z)
        {
            if (!CoreFootprint.ContainsPoint(x, z, margin: 0f))
            {
                for (int i = 0; i < ExpansionZones.Length; i++)
                {
                    if (ExpansionZones[i].Bounds.ContainsPoint(x, z, margin: 0f))
                    {
                        return ExpansionZones[i].Id;
                    }
                }

                return EvadeMallZoneId.BackOfHouse;
            }

            if (x < BohWestInnerX || x > BohEastInnerX || z < BohSouthInnerZ || z > BohNorthInnerZ)
            {
                return EvadeMallZoneId.BackOfHouse;
            }

            for (int i = 0; i < Zones.Length; i++)
            {
                EvadeMallZoneDef zone = Zones[i];
                if (zone.Id == EvadeMallZoneId.BackOfHouse)
                {
                    continue;
                }

                if (zone.Bounds.ContainsPoint(x, z, margin: 0f))
                {
                    return zone.Id;
                }
            }

            return EvadeMallZoneId.BackOfHouse;
        }

        public static float GetInteriorCeilingY(float x, float z)
        {
            if (!CoreFootprint.ContainsPoint(x, z, margin: 0f))
            {
                return GetExpansionCeilingY(x, z);
            }

            if (AtriumOpening.ContainsPoint(x, z, margin: 0f))
            {
                return AtriumCeilingY;
            }

            if (FoodCourtVaultBounds.ContainsPoint(x, z, margin: 0f))
            {
                return FoodCourtVaultCeilingY;
            }

            if (NorthConcourseVaultBounds.ContainsPoint(x, z, margin: 0f)
                || WestConcourseVaultBounds.ContainsPoint(x, z, margin: 0f)
                || EastConcourseVaultBounds.ContainsPoint(x, z, margin: 0f))
            {
                return ConcourseVaultCeilingY;
            }

            EvadeMallZoneId zone = GetZoneAt(x, z);
            switch (zone)
            {
                case EvadeMallZoneId.ParkingGarage:
                    return ParkingGarageCeilingY;
                case EvadeMallZoneId.ArcadePlayZone:
                    return ArcadeCeilingY;
                default:
                    return StandardCeilingY;
            }
        }

        public static float GetMaxChaserPivotY(float x, float z)
        {
            return GetInteriorCeilingY(x, z) - EvadeChaserBrain.CeilingHeadClearance;
        }

        public static bool IsPointOnWalkableFloor(float x, float z, int floorIndex)
        {
            if (!Footprint.ContainsPoint(x, z, margin: 1.5f))
            {
                return false;
            }

            if (!CoreFootprint.ContainsPoint(x, z, margin: 0f))
            {
                return IsExpansionPointOnWalkableFloor(x, z, floorIndex);
            }

            if (floorIndex >= 2)
            {
                // Core 216x176 is 2-story (floors 0 and 1); floor 2 (L3) spans the outer expansion ring.
                return false;
            }

            if (floorIndex == 1)
            {
                if (AtriumOpening.ContainsPoint(x, z, margin: -0.5f))
                {
                    return false;
                }

                if (FoodCourtVaultBounds.ContainsPoint(x, z, margin: -0.5f))
                {
                    return false;
                }

                if (DeptStoreEscalatorWell.ContainsPoint(x, z, margin: -0.5f))
                {
                    return false;
                }

                // Arcade upper floor is a perimeter catwalk around the play void EXCEPT the N/S play ramp bridges
                if (ArcadePlayVoid.ContainsPoint(x, z, margin: -0.5f))
                {
                    EvadeMallRect northBridge = new EvadeMallRect(-69f, -61f, -29f, -21.5f);
                    EvadeMallRect southBridge = new EvadeMallRect(-69f, -61f, -70.5f, -63f);
                    if (!northBridge.ContainsPoint(x, z, margin: 0.5f)
                        && !southBridge.ContainsPoint(x, z, margin: 0.5f))
                    {
                        return false;
                    }
                }
            }

            if (floorIndex == 0)
            {
                for (int i = 0; i < AtriumPlanterIslands.Length; i++)
                {
                    if (AtriumPlanterIslands[i].ContainsPoint(x, z, margin: -0.8f))
                    {
                        return false;
                    }
                }

                for (int i = 0; i < FoodCourtIslands.Length; i++)
                {
                    if (FoodCourtIslands[i].ContainsPoint(x, z, margin: -0.8f))
                    {
                        return false;
                    }
                }

                for (int i = 0; i < ArcadeCabinetBanks.Length; i++)
                {
                    if (ArcadeCabinetBanks[i].ContainsPoint(x, z, margin: -0.8f))
                    {
                        return false;
                    }
                }
            }

            for (int i = 0; i < DeptStoreRackIslands.Length; i++)
            {
                if (DeptStoreRackIslands[i].ContainsPoint(x, z, margin: -0.8f))
                {
                    return false;
                }
            }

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

        public static float GetMinEdgeGapBetweenRects(EvadeMallRect[] rects)
        {
            if (rects == null || rects.Length < 2)
            {
                return float.MaxValue;
            }

            float minGap = float.MaxValue;
            for (int i = 0; i < rects.Length; i++)
            {
                for (int j = i + 1; j < rects.Length; j++)
                {
                    float gapX = Math.Max(0f, Math.Max(rects[i].MinX - rects[j].MaxX, rects[j].MinX - rects[i].MaxX));
                    float gapZ = Math.Max(0f, Math.Max(rects[i].MinZ - rects[j].MaxZ, rects[j].MinZ - rects[i].MaxZ));
                    float gap = (float)Math.Sqrt(gapX * gapX + gapZ * gapZ);
                    if (gap < minGap)
                    {
                        minGap = gap;
                    }
                }
            }

            return minGap;
        }

        public static float GetMinEdgeGapBetweenFoodCourtIslands()
        {
            return GetMinEdgeGapBetweenRects(FoodCourtIslands);
        }

        public static bool AreAllZonesReachableOnFloor(int floorIndex, out List<EvadeMallZoneId> unreachable)
        {
            unreachable = new List<EvadeMallZoneId>();
            HashSet<EvadeMallZoneId> visited = new HashSet<EvadeMallZoneId>();
            Queue<EvadeMallZoneId> queue = new Queue<EvadeMallZoneId>();
            EvadeMallZoneId seed = floorIndex >= 2 ? EvadeMallZoneId.NorthRingConcourse : EvadeMallZoneId.CentralAtrium;
            visited.Add(seed);
            queue.Enqueue(seed);

            while (queue.Count > 0)
            {
                EvadeMallZoneId current = queue.Dequeue();
                TraversePortals(Portals, floorIndex, current, visited, queue);
                TraversePortals(ExpansionPortals, floorIndex, current, visited, queue);
            }

            if (floorIndex < 2)
            {
                for (int i = 0; i < Zones.Length; i++)
                {
                    if (!visited.Contains(Zones[i].Id))
                    {
                        unreachable.Add(Zones[i].Id);
                    }
                }
            }

            for (int i = 0; i < ExpansionZones.Length; i++)
            {
                if (!visited.Contains(ExpansionZones[i].Id))
                {
                    unreachable.Add(ExpansionZones[i].Id);
                }
            }

            return unreachable.Count == 0;
        }

        private static void TraversePortals(
            EvadeMallPortalDef[] portals,
            int floorIndex,
            EvadeMallZoneId current,
            HashSet<EvadeMallZoneId> visited,
            Queue<EvadeMallZoneId> queue)
        {
            for (int i = 0; i < portals.Length; i++)
            {
                EvadeMallPortalDef p = portals[i];
                if (p.FloorIndex != floorIndex)
                {
                    continue;
                }

                if (p.ZoneA == current && visited.Add(p.ZoneB))
                {
                    queue.Enqueue(p.ZoneB);
                }
                else if (p.ZoneB == current && visited.Add(p.ZoneA))
                {
                    queue.Enqueue(p.ZoneA);
                }
            }
        }

        public static int CountZoneExits(EvadeMallZoneId zoneId, int floorIndex)
        {
            int count = 0;
            for (int i = 0; i < Portals.Length; i++)
            {
                EvadeMallPortalDef p = Portals[i];
                if (p.FloorIndex == floorIndex && (p.ZoneA == zoneId || p.ZoneB == zoneId))
                {
                    count++;
                }
            }

            for (int i = 0; i < ExpansionPortals.Length; i++)
            {
                EvadeMallPortalDef p = ExpansionPortals[i];
                if (p.FloorIndex == floorIndex && (p.ZoneA == zoneId || p.ZoneB == zoneId))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
