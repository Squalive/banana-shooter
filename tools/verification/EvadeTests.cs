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

    public static void RunCheckpoint4(DirectoryInfo repoRoot)
    {
        var sys = new EvadeDownedSystem();
        sys.EnsurePlayer(1);
        sys.EnsurePlayer(2);
        sys.EnsurePlayer(3);

        var closePositions = new[]
        {
            new EvadePlayerPosition(1, 0f, 0f, 0f),
            new EvadePlayerPosition(2, 1.5f, 0f, 0f),
            new EvadePlayerPosition(3, 12f, 0f, 0f),
        };

        // 1. Contact downs instead of kills (1st down -> Downed, DownCount == 1)
        EvadeDownOutcome d1 = sys.TryDownPlayer(1, out EvadePlayerDownState p1);
        Assert(d1 == EvadeDownOutcome.Downed && p1.IsDowned && p1.DownCount == 1,
            "1st contact must down player instead of killing");
        Assert(EvadeDownedSystem.CrawlSpeedFactor > 0.1f && EvadeDownedSystem.CrawlSpeedFactor < 0.4f,
            "crawl speed factor must be slow crawl");

        // Downed player cannot be downed again while already downed
        Assert(sys.TryDownPlayer(1, out _) == EvadeDownOutcome.Ignored,
            "already downed player must ignore additional chaser contact");

        // 2. Q carry picks up nearby downed teammate; Q again sets them down
        Assert(sys.TryToggleCarry(2, closePositions, out ushort carriedId, out bool carrying)
            && carriedId == 1 && carrying, "Q must pick up nearby downed teammate");
        Assert(sys.TryGetState(2, out EvadePlayerDownState p2) && p2.CarryingPlayerId == 1 && p1.CarriedByPlayerId == 2,
            "carry links must be symmetric");

        // Player 3 too far away cannot pick up already-carried player
        Assert(!sys.TryToggleCarry(3, closePositions, out _, out _),
            "far/already-carried target must not be picked up");

        // Q again sets down
        Assert(sys.TryToggleCarry(2, closePositions, out ushort droppedId, out bool stillCarrying)
            && droppedId == 1 && !stillCarrying, "Q again must set down carried teammate");
        Assert(p2.CarryingPlayerId == 0 && p1.CarriedByPlayerId == 0 && p1.IsDowned,
            "set down must clear carry links while keeping player downed");

        // 3. Hold E revive progresses over 3 seconds and cancels if released early
        Assert(sys.SetReviveHold(2, true, closePositions), "holding E near downed teammate must start revive");
        var revived = new List<ushort>();
        var changed = new List<ushort>();
        sys.Tick(1.5f, closePositions, revived, changed);
        Assert(revived.Count == 0 && p1.ReviveProgress >= 0.49f && p1.ReviveProgress <= 0.51f,
            $"halfway revive progress expected ~0.5, got {p1.ReviveProgress}");

        // Releasing E cancels revive and resets progress
        Assert(sys.SetReviveHold(2, false, closePositions), "releasing E must cancel revive");
        Assert(p1.ReviveProgress == 0f && p1.IsDowned, "canceling revive must reset progress");

        // Hold E for full duration completes revive and grants post-revive grace
        Assert(sys.SetReviveHold(2, true, closePositions), "restarting revive must succeed");
        sys.Tick(3.1f, closePositions, revived, changed);
        Assert(revived.Count == 1 && revived[0] == 1 && p1.IsStanding && p1.PostReviveGraceRemaining > 0f,
            "holding E for full duration must revive player with brief grace window");
        Assert(sys.TryDownPlayer(1, out _) == EvadeDownOutcome.Ignored,
            "post-revive grace must prevent instant re-down");

        // 4. Advance past grace -> 2nd down -> carry -> carrier gets downed (auto-drops!) -> revive -> 3rd down eliminates
        sys.Tick(2.5f, closePositions, revived, changed);
        EvadeDownOutcome d2 = sys.TryDownPlayer(1, out _);
        Assert(d2 == EvadeDownOutcome.Downed && p1.DownCount == 2, "2nd down must still allow crawl/revive");

        Assert(sys.TryToggleCarry(2, closePositions, out _, out bool nowCarrying2) && nowCarrying2, "carry before drop test");
        Assert(sys.TryDownPlayer(2, out _) == EvadeDownOutcome.Downed, "carrier can be downed");
        Assert(p2.CarryingPlayerId == 0 && p1.CarriedByPlayerId == 0, "downing carrier must automatically set carried player down");

        // Player 3 moves closest to player 1 and revives player 1
        var p3Close = new[]
        {
            new EvadePlayerPosition(1, 0f, 0f, 0f),
            new EvadePlayerPosition(2, 2.5f, 0f, 0f),
            new EvadePlayerPosition(3, -0.5f, 0f, 0f),
        };
        revived.Clear();
        Assert(sys.SetReviveHold(3, true, p3Close), "player 3 should start reviving player 1");
        sys.Tick(3.1f, p3Close, revived, changed);
        Assert(revived.Contains(1) && p1.IsStanding, "player 1 should be standing after 2nd revive");

        // Expire grace and take 3rd down -> ELIMINATED for the round!
        sys.Tick(2.5f, p3Close, revived, changed);
        EvadeDownOutcome d3 = sys.TryDownPlayer(1, out _);
        Assert(d3 == EvadeDownOutcome.Eliminated && p1.IsEliminated && p1.DownCount == 3 && sys.IsEliminated(1),
            "3rd down must eliminate player for the round");
    }

    public static void RunCheckpoint5(DirectoryInfo repoRoot)
    {
        // 1. Special rounds trigger every 3rd round (3, 6, 9, ...) and NOT on non-multiples
        for (int round = 1; round <= 12; round++)
        {
            bool expectedSpecial = (round % 3) == 0;
            Assert(EvadeSpecialRounds.IsSpecialRound(round) == expectedSpecial,
                $"round {round} special check mismatch");
            EvadeSpecialRoundType picked = EvadeSpecialRounds.PickSpecialRound(round, round, EvadeSpecialRoundType.None);
            Assert((picked != EvadeSpecialRoundType.None) == expectedSpecial,
                $"round {round} PickSpecialRound mismatch: got {picked}");
        }

        // 2. All 5 required special rounds exist and avoid immediate back-to-back repeats
        Assert(EvadeSpecialRounds.AllModifiers.Length == 5, "expected all 5 special rounds");
        foreach (EvadeSpecialRoundType modifier in EvadeSpecialRounds.AllModifiers)
        {
            EvadeSpecialRoundType next = EvadeSpecialRounds.PickSpecialRound(3, Array.IndexOf(EvadeSpecialRounds.AllModifiers, modifier), modifier);
            Assert(next != modifier && next != EvadeSpecialRoundType.None,
                $"back-to-back repeat prevention failed for {modifier}");
        }

        // 3. Verify each modifier's exact gameplay config
        EvadeSpecialRoundConfig extra = EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.ExtraBots);
        Assert(extra.ExtraChaserCount >= 2 && !string.IsNullOrEmpty(extra.BannerText), "ExtraBots must add extra bots");

        EvadeSpecialRoundConfig faster = EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.FasterBots);
        Assert(faster.ChaserSpeedMultiplier > 1.1f && EvadeChaserBrain.BaseChaseSpeed * faster.ChaserSpeedMultiplier > EvadeChaserBrain.PlayerSprintReferenceSpeed,
            "FasterBots must make chasers faster than normal chase/sprint");

        EvadeSpecialRoundConfig dark = EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.Darkness);
        Assert(dark.EnableDarkness, "Darkness must enable darkness effect");

        EvadeSpecialRoundConfig moon = EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.MoonJump);
        Assert(moon.GravityScale < 0.7f && moon.JumpMultiplier > 1.25f, "MoonJump must lower gravity and boost jump");

        EvadeSpecialRoundConfig invis = EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.InvisibleBots);
        Assert(invis.ChaserVisibilityAlpha <= 0.01f, "InvisibleBots must make chasers invisible");
    }

    public static void RunCheckpoint6(DirectoryInfo repoRoot)
    {
        // 1. Knockback shove cooldown enforcement
        var kb = new EvadeKnockbackSystem();
        Assert(kb.TryConsumeCooldown(1, 10.0, out _), "initial shove must succeed");
        Assert(!kb.TryConsumeCooldown(1, 12.0, out float rem) && rem > 2.0f, "shove during cooldown must be rejected");
        Assert(kb.TryConsumeCooldown(1, 10.0 + EvadeKnockbackSystem.ShoveCooldownSeconds + 0.01, out _),
            "shove after cooldown must succeed");

        // 2. Hit detection: hits chaser in front & point-blank behind, ignores chaser far away or behind beyond close radius
        var chasers = new[]
        {
            new EvadeShoveTarget(1, 0f, 0f, 4.0f),    // directly in front, within ShoveRange -> HIT
            new EvadeShoveTarget(2, 0f, 0f, 12.0f),   // too far -> MISS
            new EvadeShoveTarget(3, 0f, 0f, -4.5f),   // behind beyond close range -> MISS
            new EvadeShoveTarget(4, 0f, 0f, -1.8f),   // point-blank behind -> HIT (close omnidirectional save)
            new EvadeShoveTarget(5, 0f, 8.0f, 2.0f),  // too high vertically -> MISS
        };
        List<EvadeShoveHit> hits = EvadeKnockbackSystem.EvaluateShoveHits(0f, 0f, 0f, 0f, 1f, chasers);
        Assert(hits.Count == 2, $"expected 2 shove hits, got {hits.Count}");
        Assert(hits.Any(h => h.ChaserId == 1 && h.DirZ > 0.9f), "front chaser must be shoved away along +Z");
        Assert(hits.Any(h => h.ChaserId == 4), "point-blank chaser must be hit by close-range shove");

        // 3. Guns off & grapple kept hooks verified in source
        string serverPlayerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "Entity", "Server", "ServerPlayer.cs"));
        Assert(serverPlayerSrc.Contains("case GameMode.Evade:\n                            Weapons[0] = -1;")
            || serverPlayerSrc.Contains("case GameMode.Evade:\r\n                            Weapons[0] = -1;"),
            "ServerPlayer.ProcessWeapon must clear all weapons to -1 for Evade");

        string grapplingSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Grappling.cs"));
        Assert(grapplingSrc.Contains("IsLocalPlayerDownedOrCarried"),
            "Grappling.cs must keep grapple active while standing in Evade and only block while downed");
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
