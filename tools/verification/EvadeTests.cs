using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Evade;

static class EvadeTests
{
    public static void RunCheckpoint1(DirectoryInfo repoRoot)
    {
        // 1. Map catalog ordering and NavMesh filtering
        var allMultiplayerMaps = new[]
        {
            "InDoor", "Water", "Backroom", "BananaTown", "Dast2",
            "Grass", "IMALL", "KARLSON", "Pool Banana", "Special Banana", "WeirdCore",
        };
        List<string> ordered = EvadeMapCatalog.OrderNavMeshMapNames(allMultiplayerMaps);
        Assert(ordered.Count == 9, $"expected 9 NavMesh multiplayer maps, got {ordered.Count}");
        Assert(ordered[0] == "Backroom", $"expected Backroom first, got {ordered[0]}");
        Assert(ordered[1] == "WeirdCore", $"expected WeirdCore second, got {ordered[1]}");
        Assert(!ordered.Contains("IMALL"), "IMALL lacks a baked NavMesh and must be excluded");
        Assert(!ordered.Contains("KARLSON"), "KARLSON lacks a baked NavMesh and must be excluded");
        Assert(!EvadeMapCatalog.IsNavMeshMap("IMALL"), "IsNavMeshMap should reject IMALL");
        Assert(!EvadeMapCatalog.IsNavMeshMap("KARLSON"), "IsNavMeshMap should reject KARLSON");
        Assert(!EvadeMapCatalog.IsNavMeshMap("Endless"), "IsNavMeshMap should exclude special Endless map");
        Assert(!EvadeMapCatalog.IsNavMeshMap("ShootingRange"), "IsNavMeshMap should exclude ShootingRange");

        // 2. Every map in EvadeMapCatalog.PriorityOrder has a baked NavMesh.asset in Assets/Scenes/
        foreach (string mapName in EvadeMapCatalog.PriorityOrder)
        {
            string navMeshPath = Path.Combine(repoRoot.FullName, "Assets", "Scenes", mapName, "NavMesh.asset");
            Assert(File.Exists(navMeshPath), $"registered Evade map '{mapName}' is missing baked NavMesh at {navMeshPath}");
        }

        // 3. NetworkProtocol.Version stayed 2
        string protocolSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "NetworkProtocol.cs"));
        Assert(protocolSrc.Contains("public const int Version = 2;"), "NetworkProtocol.Version must remain 2");

        // 4. Placeholder vote icon asset exists under Assets/Resources/Evade and all Evade files have unique .meta GUIDs
        string resourcesEvade = Path.Combine(repoRoot.FullName, "Assets", "Resources", "Evade");
        string scriptsEvade = Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade");
        Assert(File.Exists(Path.Combine(resourcesEvade, "VoteIcon.bmp")), "missing VoteIcon.bmp placeholder");
        Assert(File.Exists(Path.Combine(resourcesEvade, "README.txt")), "missing Assets/Resources/Evade/README.txt");

        var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        VerifyMetaFiles(scriptsEvade, seenGuids);
        VerifyMetaFiles(resourcesEvade, seenGuids);
        Assert(File.Exists(scriptsEvade + ".meta"), "missing Assets/Scripts/Evade.meta");
        Assert(File.Exists(Path.Combine(repoRoot.FullName, "Assets", "Resources.meta")), "missing Assets/Resources.meta");
        Assert(File.Exists(resourcesEvade + ".meta"), "missing Assets/Resources/Evade.meta");
    }

    public static void RunCheckpoint2(DirectoryInfo repoRoot)
    {
        // 1. Chaser count always stays in [2, 4] for normal rounds.
        for (int players = 1; players <= 12; players++)
        {
            for (int roll = -5; roll <= 20; roll++)
            {
                int count = EvadeChaserBrain.ChooseNormalChaserCount(players, roll);
                Assert(count >= 2 && count <= 4, $"normal chaser count out of [2,4]: {count} for players={players}, roll={roll}");
            }
        }

        // 2. Chase speed is slightly slower than player sprint (16.0), and faster than wander.
        Assert(EvadeChaserBrain.BaseChaseSpeed < EvadeChaserBrain.PlayerSprintReferenceSpeed,
            "base chase speed must be slightly slower than sprint (16.0)");
        Assert(EvadeChaserBrain.BaseChaseSpeed >= 12.0f && EvadeChaserBrain.BaseChaseSpeed <= 14.8f,
            $"base chase speed {EvadeChaserBrain.BaseChaseSpeed} is not calibrated slightly below sprint");
        Assert(EvadeChaserBrain.BaseWanderSpeed < EvadeChaserBrain.BaseChaseSpeed,
            "wander speed must be slower than chase speed");

        // 3. Wander until spotting someone (LOS or close sense), then chase; lose target after memory expires.
        var brain = new EvadeChaserBrain();
        Assert(brain.State == EvadeChaserState.Wander, "initial state must be Wander");

        // Player within SightRange but blocked by wall -> stays Wander
        brain.Update(0.5f, new[] { new EvadeChaserCandidate(10, 18f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget, "blocked player at 18m should not trigger Chase");

        // Player within SightRange with clear LOS -> transitions to Chase
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(10, 18f, hasLineOfSight: true, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.HasTarget && brain.TargetPlayerId == 10,
            "visible player at 18m must trigger Chase");
        Assert(Math.Abs(brain.GetMoveSpeed(1f) - EvadeChaserBrain.BaseChaseSpeed) < 0.001f,
            "chasing move speed mismatch");

        // Target breaks LOS -> retains chase within memory window, then returns to Wander after TargetMemorySeconds
        brain.Update(2.0f, new[] { new EvadeChaserCandidate(10, 22f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase, "should keep chasing while within memory window");

        brain.Update(2.5f, new[] { new EvadeChaserCandidate(10, 22f, hasLineOfSight: false, canBeTargeted: true) }, false, out bool needWander);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget && needWander,
            "should return to Wander and request a new waypoint after losing target");

        // Close sense spots a player within CloseSenseRange even without LOS
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(11, 4.5f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.TargetPlayerId == 11,
            "close-range player must trigger Chase via close sense");

        // Downed / non-targetable player immediately drops target
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(11, 2.0f, hasLineOfSight: true, canBeTargeted: false) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget,
            "downed/untargetable player must not be chased");

        // Stagger pauses movement and recovers cleanly
        brain.TriggerStagger(1.2f);
        Assert(brain.State == EvadeChaserState.Staggered && brain.GetMoveSpeed(1f) == 0f, "staggered chaser must pause speed");
        brain.Update(0.6f, null, false, out _);
        Assert(brain.State == EvadeChaserState.Staggered, "chaser should remain staggered mid-duration");
        brain.Update(0.7f, null, false, out _);
        Assert(brain.State == EvadeChaserState.Wander, "chaser should recover after stagger expires");

        // 4. Red proximity screen filter ramps monotonically stronger as chaser approaches
        float far = EvadeProximityMath.ComputeRedFilterIntensity(35f);
        float mid = EvadeProximityMath.ComputeRedFilterIntensity(14f);
        float near = EvadeProximityMath.ComputeRedFilterIntensity(6f);
        float pointBlank = EvadeProximityMath.ComputeRedFilterIntensity(2f);
        Assert(far == 0f, $"far intensity must be 0, got {far}");
        Assert(mid > 0f && near > mid && pointBlank > near,
            $"red filter must strengthen monotonically: far={far}, mid={mid}, near={near}, close={pointBlank}");
        Assert(Math.Abs(pointBlank - 1f) < 0.001f, $"point-blank intensity must reach 1, got {pointBlank}");

        float alphaNear = EvadeProximityMath.ComputeRedOverlayAlpha(5f, 1.0f);
        Assert(alphaNear > 0.25f && alphaNear <= EvadeProximityMath.MaxTotalAlpha,
            $"near overlay alpha out of range: {alphaNear}");

        // 5. Placeholder chaser BMP assets exist in Assets/Resources/Evade/Chasers
        string chasersDir = Path.Combine(repoRoot.FullName, "Assets", "Resources", "Evade", "Chasers");
        string[] chaserFiles = Directory.GetFiles(chasersDir, "*.bmp");
        Assert(chaserFiles.Length >= 4, $"expected at least 4 placeholder chaser images, found {chaserFiles.Length}");
        Assert(File.Exists(Path.Combine(repoRoot.FullName, "Assets", "Resources", "Evade", "Audio", "README.txt")),
            "missing Assets/Resources/Evade/Audio/README.txt");
    }

    public static void RunCheckpoint3(DirectoryInfo repoRoot)
    {
        // 1. Countdown and 3-minute survival duration constants
        Assert(Math.Abs(EvadeRoundLogic.DefaultCountdownSeconds - 5f) < 0.001f, "countdown should be 5s");
        Assert(Math.Abs(EvadeRoundLogic.DefaultSurvivalDurationSeconds - 180f) < 0.001f, "round duration should be 180s (3 min)");

        // 2. Full survival timer completion
        var survivalRound = new EvadeRoundLogic();
        survivalRound.BeginRound(1, EvadeRoundLogic.DefaultSurvivalDurationSeconds, new ushort[] { 1, 2 });
        Assert(!survivalRound.Tick(90f), "round must still be running at 90s");
        Assert(Math.Abs(survivalRound.RemainingSeconds - 90f) < 0.01f, "remaining time mismatch at 90s");
        Assert(survivalRound.Tick(90f), "round must end at 180s");
        Assert(survivalRound.Ended && survivalRound.EndedBySurvivalTimer && !survivalRound.EndedEarlyAllOut,
            "round should record survival timer completion");

        // 3. Early end when everyone is out (downed or eliminated)
        var wipeRound = new EvadeRoundLogic();
        wipeRound.BeginRound(2, EvadeRoundLogic.DefaultSurvivalDurationSeconds, new ushort[] { 1, 2 });
        Assert(!wipeRound.Tick(10f), "round continues while players stand");
        wipeRound.SetPlayerStatus(1, EvadeSurvivalStatus.Downed, 1);
        Assert(!wipeRound.Tick(5f), "round continues while player 2 is still standing");
        wipeRound.SetPlayerStatus(2, EvadeSurvivalStatus.Eliminated, 3);
        // Settle delay before stopping
        Assert(!wipeRound.Tick(1.0f), "round waits brief settle delay after last standing player goes out");
        Assert(wipeRound.Tick(0.6f), "round must end early once everyone is out past settle delay");
        Assert(wipeRound.Ended && wipeRound.EndedEarlyAllOut && !wipeRound.EndedBySurvivalTimer,
            "round should record early all-out end");

        // 4. Reviving before settle delay resets all-out timer and keeps round going
        var clutchRound = new EvadeRoundLogic();
        clutchRound.BeginRound(3, 180f, new ushort[] { 10 });
        clutchRound.Tick(5f);
        clutchRound.SetPlayerStatus(10, EvadeSurvivalStatus.Downed, 1);
        Assert(!clutchRound.Tick(1.0f), "should not end before settle delay");
        clutchRound.SetPlayerStatus(10, EvadeSurvivalStatus.Standing, 1);
        Assert(!clutchRound.Tick(2.0f), "revived player must cancel early wipe");

        // 5. Empty lobby does not false-trigger early end
        var emptyRound = new EvadeRoundLogic();
        emptyRound.BeginRound(1, 180f, Array.Empty<ushort>());
        Assert(!emptyRound.Tick(5f), "empty round with no participants must not falsely end early");

        // 6. Winner ranking prefers standing > downed > eliminated, then survival time, then fewer downs
        var rankRound = new EvadeRoundLogic();
        rankRound.BeginRound(1, 180f, new ushort[] { 1, 2, 3, 4 });
        rankRound.Tick(20f);
        rankRound.SetPlayerStatus(4, EvadeSurvivalStatus.Eliminated, 3);
        rankRound.Tick(40f);
        rankRound.SetPlayerStatus(3, EvadeSurvivalStatus.Downed, 2);
        rankRound.SetPlayerStatus(2, EvadeSurvivalStatus.Standing, 1);
        rankRound.SetPlayerStatus(1, EvadeSurvivalStatus.Standing, 0);
        rankRound.Tick(10f);

        List<ushort> ranked = rankRound.RankPlayerIds(new ushort[] { 4, 3, 2, 1 });
        Assert(ranked.SequenceEqual(new ushort[] { 1, 2, 3, 4 }),
            $"unexpected survival ranking: {string.Join(",", ranked)}");

        // 7. HUD alive status formatting
        Assert(EvadeRoundLogic.FormatAliveStatus(3, 0, 4) == "ALIVE: 3/4", "unexpected alive status format");
        Assert(EvadeRoundLogic.FormatAliveStatus(2, 1, 4) == "ALIVE: 2/4  |  DOWNED: 1", "unexpected downed status format");
    }

    private static void VerifyMetaFiles(string rootDir, HashSet<string> seenGuids)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(rootDir, "*", SearchOption.AllDirectories))
        {
            if (entry.EndsWith(".meta", StringComparison.Ordinal))
            {
                string content = File.ReadAllText(entry);
                Match m = Regex.Match(content, @"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);
                Assert(m.Success, $"invalid or missing 32-hex guid in {entry}");
                Assert(seenGuids.Add(m.Groups[1].Value), $"duplicate meta GUID {m.Groups[1].Value} in {entry}");
                continue;
            }

            Assert(File.Exists(entry + ".meta"), $"missing Unity .meta file for {entry}");
        }
    }

    internal static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
