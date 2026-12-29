using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Evade;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

static class EvadeTests
{
    public static void RunCheckpoint1(DirectoryInfo repoRoot)
    {
        // 1. Map catalog ordering and NavMesh filtering
        var allMultiplayerMaps = new[]
        {
            "InDoor", "Water", "Backroom", "BananaTown", "Dast2",
            "Grass", "IMALL", "KARLSON", "Pool Banana", "Special Banana", "WeirdCore",
            EvadeMapCatalog.AbandonedMallMapName,
            EvadeMapCatalog.MegaMallMapName,
        };
        List<string> ordered = EvadeMapCatalog.OrderNavMeshMapNames(allMultiplayerMaps);
        Assert(ordered.Count == 11, $"expected 11 NavMesh multiplayer maps including EvadeMall and EvadeMegaMall, got {ordered.Count}");
        Assert(ordered[0] == EvadeMapCatalog.AbandonedMallMapName, $"expected EvadeMall first, got {ordered[0]}");
        Assert(ordered[1] == EvadeMapCatalog.MegaMallMapName, $"expected EvadeMegaMall second, got {ordered[1]}");
        Assert(ordered[2] == "Backroom", $"expected Backroom third, got {ordered[2]}");
        Assert(ordered[3] == "WeirdCore", $"expected WeirdCore fourth, got {ordered[3]}");
        Assert(EvadeMapCatalog.DefaultMapName == EvadeMapCatalog.AbandonedMallMapName,
            "DefaultMapName must prioritize EvadeMall");
        Assert(EvadeMapCatalog.HasCustomDisplayName("EvadeMall")
            && EvadeMapCatalog.GetDisplayName("EvadeMall") == "Abandoned Mall"
            && EvadeMapCatalog.HasCustomDisplayName("EvadeMegaMall")
            && EvadeMapCatalog.GetDisplayName("EvadeMegaMall") == "Mega Mall"
            && !EvadeMapCatalog.HasCustomDisplayName("EvadeMall2")
            && !EvadeMapCatalog.HasCustomDisplayName("EvadeMega")
            && !EvadeMapCatalog.HasCustomDisplayName("Backroom")
            && EvadeMapCatalog.GetDisplayName("Backroom") == "Backroom",
            "EvadeMall and EvadeMegaMall display names must resolve distinctly with exact matching");

        // Pre-bake fallback: when neither mall scene is present, Backroom remains first
        List<string> fallbackOrdered = EvadeMapCatalog.OrderNavMeshMapNames(
            allMultiplayerMaps.Where(n => n != EvadeMapCatalog.AbandonedMallMapName && n != EvadeMapCatalog.MegaMallMapName));
        Assert(fallbackOrdered.Count == 9 && fallbackOrdered[0] == "Backroom" && fallbackOrdered[1] == "WeirdCore",
            "fallback ordering without mall scenes must prioritize Backroom then WeirdCore");

        Assert(!ordered.Contains("IMALL"), "IMALL lacks a baked NavMesh and must be excluded");
        Assert(!ordered.Contains("KARLSON"), "KARLSON lacks a baked NavMesh and must be excluded");
        Assert(!EvadeMapCatalog.IsNavMeshMap("IMALL"), "IsNavMeshMap should reject IMALL");
        Assert(!EvadeMapCatalog.IsNavMeshMap("KARLSON"), "IsNavMeshMap should reject KARLSON");
        Assert(!EvadeMapCatalog.IsNavMeshMap("Endless"), "IsNavMeshMap should exclude special Endless map");
        Assert(!EvadeMapCatalog.IsNavMeshMap("ShootingRange"), "IsNavMeshMap should exclude ShootingRange");

        // 2. Every map in EvadeMapCatalog.PriorityOrder has a baked NavMesh.asset (or Editor builder for EvadeMall / EvadeMegaMall)
        foreach (string mapName in EvadeMapCatalog.PriorityOrder)
        {
            string navMeshPath = Path.Combine(repoRoot.FullName, "Assets", "Scenes", mapName, "NavMesh.asset");
            if (mapName == EvadeMapCatalog.AbandonedMallMapName)
            {
                string builderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeClassicMallSceneBuilder.cs");
                Assert(File.Exists(builderPath) && File.Exists(builderPath + ".meta"),
                    "EvadeMall must have Assets/Editor/EvadeClassicMallSceneBuilder.cs + .meta");
                if (File.Exists(Path.Combine(repoRoot.FullName, "Assets", "Scenes", "EvadeMall.unity")))
                {
                    Assert(File.Exists(navMeshPath), $"built EvadeMall scene is missing baked NavMesh at {navMeshPath}");
                }
            }
            else if (mapName == EvadeMapCatalog.MegaMallMapName)
            {
                string builderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.cs");
                Assert(File.Exists(builderPath) && File.Exists(builderPath + ".meta"),
                    "EvadeMegaMall must have Assets/Editor/EvadeMallSceneBuilder.cs + .meta");
                if (File.Exists(Path.Combine(repoRoot.FullName, "Assets", "Scenes", "EvadeMegaMall.unity")))
                {
                    Assert(File.Exists(navMeshPath), $"built EvadeMegaMall scene is missing baked NavMesh at {navMeshPath}");
                }
            }
            else
            {
                Assert(File.Exists(navMeshPath), $"registered Evade map '{mapName}' is missing baked NavMesh at {navMeshPath}");
            }
        }

        // 3. NetworkProtocol.Version stayed 2
        string protocolSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "NetworkProtocol.cs"));
        Assert(protocolSrc.Contains("public const int Version = 2;"), "NetworkProtocol.Version must remain 2");

        // 4. Placeholder vote icon asset exists under Assets/Resources/Evade as RGBA PNG and all Evade files have unique .meta GUIDs
        string resourcesEvade = Path.Combine(repoRoot.FullName, "Assets", "Resources", "Evade");
        string scriptsEvade = Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade");
        string voteIconPath = Path.Combine(resourcesEvade, "VoteIcon.png");
        Assert(File.Exists(voteIconPath), "missing VoteIcon.png placeholder");
        VerifyRgbaPng(voteIconPath);
        Assert(Directory.GetFiles(resourcesEvade, "*.bmp", SearchOption.AllDirectories).Length == 0,
            "legacy .bmp placeholder files must be replaced with RGBA .png files");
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
        // 1. Chaser count always stays in [4, 6] for normal rounds, and [5, 6] for 6+ player lobbies.
        Assert(EvadeChaserBrain.MinNormalChaserCount == 4 && EvadeChaserBrain.MaxNormalChaserCount == 6,
            "normal chaser count bounds must be [4, 6]");
        for (int players = 1; players <= 12; players++)
        {
            for (int roll = -5; roll <= 20; roll++)
            {
                int count = EvadeChaserBrain.ChooseNormalChaserCount(players, roll);
                int minExpected = players >= 6 ? 5 : 4;
                Assert(count >= minExpected && count <= 6,
                    $"normal chaser count out of [{minExpected},6]: {count} for players={players}, roll={roll}");
            }
        }

        // 2. Chase speed sits just below plain sprint (15.8 vs 16.0) so skilled running/bhopping/grappling can survive,
        // while 4-6 bots with ledge drops and airborne tracking punish mistakes and corner players.
        Assert(EvadeChaserBrain.BaseChaseSpeed < EvadeChaserBrain.PlayerSprintReferenceSpeed
            && EvadeChaserBrain.BaseChaseSpeed >= 15.5f,
            "base chase speed must sit just below plain sprint (16.0)");
        Assert(Math.Abs(EvadeChaserBrain.BaseChaseSpeed - 15.8f) < 0.001f,
            $"base chase speed {EvadeChaserBrain.BaseChaseSpeed} should be 15.8f");
        Assert(Math.Abs(EvadeChaserBrain.BaseWanderSpeed - 9.5f) < 0.001f,
            $"base wander speed {EvadeChaserBrain.BaseWanderSpeed} should be 9.5f");
        Assert(EvadeChaserBrain.BaseWanderSpeed < EvadeChaserBrain.BaseChaseSpeed,
            "wander speed must be slower than chase speed");
        Assert(Math.Abs(EvadeChaserBrain.ClimbSpeedRatio - 0.75f) < 0.001f
            && Math.Abs(EvadeChaserBrain.GetClimbVerticalSpeed(EvadeChaserBrain.BaseChaseSpeed) - 11.85f) < 0.001f,
            "climb vertical speed must be 0.75x chase speed (11.85 m/s at base 15.8)");
        Assert(EvadeChaserBrain.ClimbMaxDurationSeconds >= 15.0f
            && EvadeChaserBrain.ClimbMaxHorizontalTriggerRange <= EvadeChaserBrain.LoseTargetRange
            && EvadeChaserBrain.ClimbMaxHorizontalTriggerRange >= 55.0f,
            "tall climb duration and horizontal trigger range must allow scaling high walls within LoseTargetRange");
        Assert(Math.Abs(EvadeChaserBrain.SightRange - 40f) < 0.001f
            && Math.Abs(EvadeChaserBrain.CloseSenseRange - 12f) < 0.001f
            && Math.Abs(EvadeChaserBrain.LoseTargetRange - 55f) < 0.001f
            && Math.Abs(EvadeChaserBrain.TargetMemorySeconds - 5f) < 0.001f,
            "aggro sight/close-sense/lose-target/memory constants must match Fix 5 tuning");
        Assert(Math.Abs(EvadeChaserBrain.ContactDownRadius - 1.05f) < 0.001f
            && Math.Abs(EvadeChaserBrain.ContactDownMaxAboveY - 2.6f) < 0.001f
            && Math.Abs(EvadeChaserBrain.ContactDownMaxBelowY - 1.2f) < 0.001f,
            "contact bounds must be a small player-sized pill in the center of the billboard");

        // 3. Wander until spotting someone (LOS or close sense), then chase; lose target after memory expires.
        var brain = new EvadeChaserBrain();
        Assert(brain.State == EvadeChaserState.Wander, "initial state must be Wander");

        // Player within SightRange but blocked by wall (beyond CloseSenseRange=12m) -> stays Wander
        brain.Update(0.5f, new[] { new EvadeChaserCandidate(10, 24f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget, "blocked player at 24m should not trigger Chase");

        // Player within SightRange with clear LOS -> transitions to Chase
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(10, 24f, hasLineOfSight: true, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.HasTarget && brain.TargetPlayerId == 10,
            "visible player at 24m must trigger Chase");
        Assert(Math.Abs(brain.GetMoveSpeed(1f) - EvadeChaserBrain.BaseChaseSpeed) < 0.001f,
            "chasing move speed mismatch");

        // Target breaks LOS -> retains chase within 5s memory window, then returns to Wander after TargetMemorySeconds
        brain.Update(3.5f, new[] { new EvadeChaserCandidate(10, 28f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase, "should keep chasing while within 5s memory window");

        brain.Update(2.0f, new[] { new EvadeChaserCandidate(10, 28f, hasLineOfSight: false, canBeTargeted: true) }, false, out bool needWander);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget && needWander,
            "should return to Wander and request a new waypoint after losing target");

        // Close sense spots a player within CloseSenseRange (12m) even without LOS
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(11, 10.5f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.TargetPlayerId == 11,
            "close-range player within 12m must trigger Chase via close sense");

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

        // 5. All 13 real nextbots (15 chaser RGBA PNG textures + 19 MP3 clips, including Hunter's 7 audio variants) exist with zero placeholders left
        string chasersDir = Path.Combine(repoRoot.FullName, "Assets", "Resources", "Evade", "Chasers");
        string audioDir = Path.Combine(repoRoot.FullName, "Assets", "Resources", "Evade", "Audio");
        string[] expectedChaserTextures =
        {
            "01_whistle", "02_saul", "03_yippee", "04_heheheha",
            "05_mrbeast", "06_amogus__01", "06_amogus__02", "06_amogus__03", "07_johncena",
            "08_hunter", "09_hagrid", "10_verity", "11_jynxi",
            "12_katyperry", "13_caramelldansen",
        };
        string[] expectedAudioStems =
        {
            "01_whistle", "02_saul", "03_yippee", "04_heheheha",
            "05_mrbeast", "06_amogus", "07_johncena",
            "08_hunter__01", "08_hunter__02", "08_hunter__03", "08_hunter__04",
            "08_hunter__05", "08_hunter__06", "08_hunter__07",
            "09_hagrid", "10_verity", "11_jynxi",
            "12_katyperry", "13_caramelldansen",
        };

        string[] chaserFiles = Directory.GetFiles(chasersDir, "*.png");
        Assert(chaserFiles.Length >= expectedChaserTextures.Length,
            $"expected at least {expectedChaserTextures.Length} nextbot chaser PNG images, found {chaserFiles.Length}");
        Assert(Directory.GetFiles(chasersDir, "placeholder_*").Length == 0,
            "placeholder chaser images must be removed once real nextbots are installed");

        foreach (string texStem in expectedChaserTextures)
        {
            string pngPath = Path.Combine(chasersDir, texStem + ".png");
            string pngMetaPath = pngPath + ".meta";

            Assert(File.Exists(pngPath), $"missing nextbot chaser image: {pngPath}");
            Assert(File.Exists(pngMetaPath), $"missing nextbot chaser image meta: {pngMetaPath}");
            VerifyRgbaPng(pngPath);
            string pngMeta = File.ReadAllText(pngMetaPath);
            Assert(pngMeta.Contains("alphaIsTransparency: 1") && pngMeta.Contains("nPOTScale: 0"),
                $"chaser PNG meta must preserve alpha and NPOT dimensions: {pngMetaPath}");
            if (texStem == "07_johncena" || texStem == "09_hagrid")
            {
                Assert(pngMeta.Contains("filterMode: 0"),
                    $"{texStem}.png.meta must use Point filtering (filterMode: 0) to preserve pixelated look");
            }
            else
            {
                Assert(pngMeta.Contains("filterMode: 1"),
                    $"{texStem}.png.meta must use Bilinear filtering (filterMode: 1)");
            }
        }

        string[] audioFiles = Directory.GetFiles(audioDir, "*.mp3");
        Assert(audioFiles.Length >= expectedAudioStems.Length,
            $"expected at least {expectedAudioStems.Length} nextbot audio MP3 files, found {audioFiles.Length}");
        Assert(!File.Exists(Path.Combine(audioDir, "08_hunter.mp3")),
            "08_hunter must use 08_hunter__01..07.mp3 audio variants with no single 08_hunter.mp3");

        foreach (string audioStem in expectedAudioStems)
        {
            string mp3Path = Path.Combine(audioDir, audioStem + ".mp3");
            string mp3MetaPath = mp3Path + ".meta";

            Assert(File.Exists(mp3Path), $"missing nextbot chaser audio: {mp3Path}");
            Assert(File.Exists(mp3MetaPath), $"missing nextbot chaser audio meta: {mp3MetaPath}");
            VerifyMp3File(mp3Path);
            string mp3Meta = File.ReadAllText(mp3MetaPath);
            Assert(mp3Meta.Contains("AudioImporter:")
                && mp3Meta.Contains("3D: 1")
                && mp3Meta.Contains("forceToMono: 1")
                && mp3Meta.Contains("normalize: 1")
                && mp3Meta.Contains("preloadAudioData: 1"),
                $"chaser MP3 meta must be a valid 3D AudioImporter: {mp3MetaPath}");
        }

        // Verify strict base-stem pairing for all 15 textures -> 19 clips (even when clip list order is shuffled)
        string[] shuffledClips =
        {
            "13_caramelldansen", "11_jynxi", "08_hunter__04", "07_johncena", "04_heheheha",
            "08_hunter__01", "12_katyperry", "09_hagrid", "06_amogus", "08_hunter__07",
            "02_saul", "08_hunter__02", "01_whistle", "10_verity", "08_hunter__06",
            "05_mrbeast", "08_hunter__03", "03_yippee", "08_hunter__05",
        };
        for (int i = 0; i < expectedChaserTextures.Length; i++)
        {
            string texStem = expectedChaserTextures[i];
            string expectedBase = EvadeAssetPairing.GetBaseStem(texStem);
            List<int> resolvedIndices = EvadeAssetPairing.ResolveClipIndices(texStem, shuffledClips, expectedChaserTextures, i);

            if (expectedBase == "08_hunter")
            {
                Assert(resolvedIndices.Count == 7,
                    $"08_hunter must resolve to all 7 audio variants, got {resolvedIndices.Count}");
                var resolvedNames = resolvedIndices.Select(idx => shuffledClips[idx]).ToHashSet(StringComparer.OrdinalIgnoreCase);
                for (int v = 1; v <= 7; v++)
                {
                    Assert(resolvedNames.Contains($"08_hunter__0{v}"),
                        $"08_hunter missing audio variant 08_hunter__0{v}");
                }
            }
            else
            {
                Assert(resolvedIndices.Count == 1,
                    $"single-audio nextbot {texStem} must resolve to exactly 1 clip, got {resolvedIndices.Count}");
                int resolved = EvadeAssetPairing.ResolveClipIndex(texStem, shuffledClips, expectedChaserTextures, i);
                Assert(resolved == resolvedIndices[0]
                    && string.Equals(shuffledClips[resolved], expectedBase, StringComparison.OrdinalIgnoreCase),
                    $"expected 1-to-1 stem/base-stem pairing {texStem} -> {expectedBase}, got index {resolved}");
            }
        }

        // Verify actual sorted disk assets resolve 13 distinct nextbots and pair every texture with its matching audio stem
        string[] diskChaserStems = chaserFiles
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        string[] diskAudioStems = audioFiles
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        Assert(diskChaserStems.SequenceEqual(expectedChaserTextures),
            $"sorted disk chaser textures mismatch: [{string.Join(", ", diskChaserStems)}]");
        Assert(diskAudioStems.SequenceEqual(expectedAudioStems),
            $"sorted disk audio clips mismatch: [{string.Join(", ", diskAudioStems)}]");
        for (int i = 0; i < diskChaserStems.Length; i++)
        {
            string texStem = diskChaserStems[i];
            string expectedBase = EvadeAssetPairing.GetBaseStem(texStem);
            List<int> diskResolved = EvadeAssetPairing.ResolveClipIndices(texStem, diskAudioStems, diskChaserStems, i);
            Assert(diskResolved.Count >= 1
                && diskResolved.All(idx => string.Equals(EvadeAssetPairing.GetBaseStem(diskAudioStems[idx]), expectedBase, StringComparison.OrdinalIgnoreCase)),
                $"disk texture {texStem} paired with mismatched audio");
        }

        // Verify no-immediate-repeat random audio variant picker across Hunter's 7 variants
        var pickerRng = new Random(2026);
        var seenHunterClips = new HashSet<int>();
        int lastClip = -1;
        for (int step = 0; step < 500; step++)
        {
            int nextClip = EvadeAssetPairing.PickNextAudioVariantIndex(7, lastClip, max => pickerRng.Next(max));
            Assert(nextClip >= 0 && nextClip < 7, $"picked audio variant out of bounds: {nextClip}");
            if (lastClip >= 0)
            {
                Assert(nextClip != lastClip, $"multi-variant audio must not repeat clip {lastClip} twice in a row");
            }

            seenHunterClips.Add(nextClip);
            lastClip = nextClip;
        }
        Assert(seenHunterClips.Count == 7, $"all 7 Hunter audio variants must be reachable, saw {seenHunterClips.Count}");
        Assert(EvadeAssetPairing.PickNextAudioVariantIndex(0, -1, _ => 0) == -1, "empty audio list must return -1");
        Assert(EvadeAssetPairing.PickNextAudioVariantIndex(1, 0, _ => 0) == 0, "single-clip audio must return 0");
        Assert(EvadeAssetPairing.PickNextAudioVariantIndex(7, 0, _ => 0) != 0,
            "constant-zero RNG must still avoid repeating lastPlayedIndex");
        Assert(EvadeAssetPairing.PickNextAudioVariantIndex(7, 3, _ => -5) != 3,
            "negative RNG roll must wrap safely and avoid repeating lastPlayedIndex");

        // Verify GroupNextbots treats all 3 Amogus variants as ONE nextbot (13 distinct nextbots total)
        List<EvadeNextbotGroup> groups = EvadeAssetPairing.GroupNextbots(expectedChaserTextures);
        Assert(groups.Count == 13, $"expected 13 distinct nextbot groups, got {groups.Count}");
        EvadeNextbotGroup amogusGroup = groups.FirstOrDefault(g => g.BaseStem == "06_amogus");
        Assert(amogusGroup != null && amogusGroup.TextureIndices.SequenceEqual(new[] { 5, 6, 7 }),
            "06_amogus must group texture indices 5, 6, 7 under one nextbot");
        EvadeNextbotGroup katyGroup = groups.FirstOrDefault(g => g.BaseStem == "12_katyperry");
        Assert(katyGroup != null && katyGroup.TextureIndices.SequenceEqual(new[] { 13 }),
            "12_katyperry must occupy texture index 13 under its own nextbot group");
        EvadeNextbotGroup caramellGroup = groups.FirstOrDefault(g => g.BaseStem == "13_caramelldansen");
        Assert(caramellGroup != null && caramellGroup.TextureIndices.SequenceEqual(new[] { 14 }),
            "13_caramelldansen must occupy texture index 14 under its own nextbot group");

        // Verify SelectRoundTextureIndices picks ONE synced Amogus variant per round (even across >13 chasers in ExtraBots)
        var seenAmogusVariantsAcrossRounds = new HashSet<byte>();
        for (int seed = 0; seed < 30; seed++)
        {
            var rng = new Random(seed + 100);
            List<byte> roundPicks = EvadeAssetPairing.SelectRoundTextureIndices(
                expectedChaserTextures,
                26,
                max => rng.Next(max));
            Assert(roundPicks.Count == 26, "expected 26 picks for ExtraBots stress check");

            // First 13 picks must contain every distinct nextbot exactly once (no duplicate nextbots in normal rounds)
            var first13BaseStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < 13; k++)
            {
                first13BaseStems.Add(EvadeAssetPairing.GetBaseStem(expectedChaserTextures[roundPicks[k]]));
            }
            Assert(first13BaseStems.Count == 13, $"first 13 round picks should cover all 13 distinct nextbots, got {first13BaseStems.Count}");

            // Every Amogus spawn in this round must use the exact same chosen variant index
            byte[] amogusInRound = roundPicks.Where(idx => idx == 5 || idx == 6 || idx == 7).Distinct().ToArray();
            Assert(amogusInRound.Length == 1,
                $"expected exactly 1 Amogus variant per round, got {amogusInRound.Length}");
            seenAmogusVariantsAcrossRounds.Add(amogusInRound[0]);
        }
        Assert(seenAmogusVariantsAcrossRounds.SetEquals(new byte[] { 5, 6, 7 }),
            "all 3 Amogus variants (06_amogus__01/02/03) must be selectable across rounds");

        // Normal rounds (4..6 chasers) must always return zero duplicate nextbot base stems and reach all 13 variants (including 12_katyperry and 13_caramelldansen)
        var seenNormalRoundBaseStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int desired = EvadeChaserBrain.MinNormalChaserCount; desired <= EvadeChaserBrain.MaxNormalChaserCount; desired++)
        {
            for (int roundSeed = 0; roundSeed < 40; roundSeed++)
            {
                var rng = new Random((desired * 1000) + roundSeed);
                List<byte> picks = EvadeAssetPairing.SelectRoundTextureIndices(expectedChaserTextures, desired, max => rng.Next(max));
                Assert(picks.Count == desired, $"expected {desired} picks, got {picks.Count}");
                var uniqueStems = new HashSet<string>(
                    picks.Select(idx => EvadeAssetPairing.GetBaseStem(expectedChaserTextures[idx])),
                    StringComparer.OrdinalIgnoreCase);
                Assert(uniqueStems.Count == desired,
                    $"normal round with {desired} chasers must have zero duplicate nextbot variants");
                foreach (string stem in uniqueStems)
                {
                    seenNormalRoundBaseStems.Add(stem);
                }
            }
        }
        Assert(seenNormalRoundBaseStems.Count == 13
            && seenNormalRoundBaseStems.Contains("12_katyperry")
            && seenNormalRoundBaseStems.Contains("13_caramelldansen"),
            $"normal rounds must reach all 13 distinct nextbots including 12_katyperry and 13_caramelldansen, saw {seenNormalRoundBaseStems.Count}");

        // Extra dropped-in image without a matching stem picks an unclaimed clip first instead of stealing a paired clip (including __NN audio variants)
        var extendedTextures = expectedChaserTextures.Concat(new[] { "14_custom_bot" }).ToArray();
        var extendedClips = expectedAudioStems.Concat(new[] { "bonus_unpaired_loop" }).ToArray();
        int customClipIdx = EvadeAssetPairing.ResolveClipIndex("14_custom_bot", extendedClips, extendedTextures, 15);
        Assert(customClipIdx == extendedClips.Length - 1 && extendedClips[customClipIdx] == "bonus_unpaired_loop",
            $"extra unpaired image should prefer unclaimed audio clip over paired/variant clips, got index {customClipIdx}");

        // Verify short-clip looping policy & billboard aspect ratio sizing
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(8.04f), "01_whistle (8.04s) should use native seamless loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(18.75f), "02_saul (18.75s) should use native seamless loop");
        Assert(!EvadeAssetPairing.ShouldUseNativeLoop(1.358f), "03_yippee (1.36s) should use short-clip repeat breath");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(1.968f), "04_heheheha (1.97s with 0.5s tail) should use native loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(2.040f), "05_mrbeast (2.04s) should use native loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(2.273f), "06_amogus (2.27s) should use native loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(20.297f), "07_johncena (20.30s) should use native loop");
        Assert(!EvadeAssetPairing.ShouldUseNativeLoop(1.045f), "09_hagrid (1.05s) should use short-clip repeat breath");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(2.691f), "10_verity (2.69s) should use native seamless loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(10.475f), "11_jynxi (10.48s) should use native seamless loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(3.553f), "12_katyperry (3.55s) should use native seamless loop");
        Assert(EvadeAssetPairing.ShouldUseNativeLoop(13.192f), "13_caramelldansen (13.19s) should use native seamless loop");

        EvadeAssetPairing.ComputeBillboardScale(264, 377, 4.5f, out float saulW, out float saulH);
        Assert(saulH > saulW && saulH >= 4.4f && saulH <= EvadeAssetPairing.MaxBillboardHeight,
            $"portrait texture (02_saul) should keep taller aspect ratio at 4.5m scale within ceiling clamp: {saulW}x{saulH}");
        EvadeAssetPairing.ComputeBillboardScale(320, 240, 4.5f, out float yipW, out float yipH);
        Assert(yipW > yipH && yipH >= 3.8f, $"landscape texture (03_yippee) should keep wider aspect ratio at 4.5m scale: {yipW}x{yipH}");
        EvadeAssetPairing.ComputeBillboardScale(222, 429, 4.5f, out float katyW, out float katyH);
        Assert(katyH > katyW && katyH >= 4.4f && katyH <= EvadeAssetPairing.MaxBillboardHeight,
            $"portrait texture (12_katyperry) should stay within ceiling clamp: {katyW}x{katyH}");
        EvadeAssetPairing.ComputeBillboardScale(289, 294, 4.5f, out float caramellW, out float caramellH);
        Assert(Math.Abs(caramellW - 4.5f) < 0.25f && Math.Abs(caramellH - 4.5f) < 0.25f,
            $"near-square texture (13_caramelldansen) should scale close to 4.5m x 4.5m: {caramellW}x{caramellH}");

        string evadeModeSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeMode.cs"));
        Assert(evadeModeSrc.Contains("EvadeAssetLibrary.SelectRoundVariantIndices("),
            "EvadeMode.SpawnRoundChasers must use SelectRoundVariantIndices for synced per-round multi-variant selection");

        // Ensure Evade scripts always treat ServerPlayer.list values as IPlayerServer (matching ServerPlayer.cs)
        string chaserServerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeChaserServer.cs"));
        foreach (string src in new[] { evadeModeSrc, chaserServerSrc })
        {
            Assert(!src.Contains("KeyValuePair<ushort, ServerPlayer>")
                && !src.Contains("out ServerPlayer ")
                && !src.Contains("foreach (ServerPlayer ")
                && !src.Contains("IEnumerable<ServerPlayer>"),
                "ServerPlayer.list holds IPlayerServer values; do not type-bind entries directly to ServerPlayer");
        }

        Assert(File.Exists(Path.Combine(audioDir, "README.txt")),
            "missing Assets/Resources/Evade/Audio/README.txt");
    }

    public static void RunCheckpoint3(DirectoryInfo repoRoot)
    {
        // 1. Countdown and 3-minute survival duration constants
        Assert(Math.Abs(EvadeRoundLogic.DefaultCountdownSeconds - 5f) < 0.001f, "countdown should be 5s");
        Assert(Math.Abs(EvadeRoundLogic.DefaultSurvivalDurationSeconds - 180f) < 0.001f, "round duration should be 180s (3 min)");

        // 2. Full survival timer completion (with 0s head-start override for isolated survival timer check)
        var survivalRound = new EvadeRoundLogic();
        survivalRound.BeginRound(1, EvadeRoundLogic.DefaultSurvivalDurationSeconds, new ushort[] { 1, 2 }, 0f);
        Assert(!survivalRound.Tick(90f), "round must still be running at 90s");
        Assert(Math.Abs(survivalRound.RemainingSeconds - 90f) < 0.01f, "remaining time mismatch at 90s");
        Assert(survivalRound.Tick(90f), "round must end at 180s");
        Assert(survivalRound.Ended && survivalRound.EndedBySurvivalTimer && !survivalRound.EndedEarlyAllOut,
            "round should record survival timer completion");

        // 3. Early end when everyone is out (downed or eliminated)
        var wipeRound = new EvadeRoundLogic();
        wipeRound.BeginRound(2, EvadeRoundLogic.DefaultSurvivalDurationSeconds, new ushort[] { 1, 2 }, 0f);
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
        clutchRound.BeginRound(3, 180f, new ushort[] { 10 }, 0f);
        clutchRound.Tick(5f);
        clutchRound.SetPlayerStatus(10, EvadeSurvivalStatus.Downed, 1);
        Assert(!clutchRound.Tick(1.0f), "should not end before settle delay");
        clutchRound.SetPlayerStatus(10, EvadeSurvivalStatus.Standing, 1);
        Assert(!clutchRound.Tick(2.0f), "revived player must cancel early wipe");

        // 5. Empty lobby does not false-trigger early end
        var emptyRound = new EvadeRoundLogic();
        emptyRound.BeginRound(1, 180f, Array.Empty<ushort>(), 0f);
        Assert(!emptyRound.Tick(5f), "empty round with no participants must not falsely end early");

        // 6. Winner ranking prefers standing > downed > eliminated, then survival time, then fewer downs
        var rankRound = new EvadeRoundLogic();
        rankRound.BeginRound(1, 180f, new ushort[] { 1, 2, 3, 4 }, 0f);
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

    public static void RunDisconnectAndEdgeCaseTests()
    {
        var positions = new[]
        {
            new EvadePlayerPosition(1, 0f, 0f, 0f),
            new EvadePlayerPosition(2, 1.0f, 0f, 0f),
            new EvadePlayerPosition(3, 1.4f, 0f, 0f),
            new EvadePlayerPosition(4, 1.8f, 0f, 0f),
        };
        var affected = new List<ushort>();
        var revived = new List<ushort>();
        var changed = new List<ushort>();

        // 1. Carrier disconnects mid-carry -> carried player is released and reported in affectedPlayers
        var sys = new EvadeDownedSystem();
        sys.EnsurePlayer(1);
        sys.EnsurePlayer(2);
        sys.EnsurePlayer(3);
        Assert(sys.TryDownPlayer(1, out EvadePlayerDownState p1) == EvadeDownOutcome.Downed, "setup down failed");
        Assert(sys.TryToggleCarry(2, positions, out ushort cId, out bool carrying) && cId == 1 && carrying, "carry start failed");
        Assert(sys.IsBeingCarried(1), "IsBeingCarried must be true while carried");

        affected.Clear();
        sys.HandleDisconnect(2, affected);
        Assert(!sys.IsBeingCarried(1) && p1.CarriedByPlayerId == 0 && p1.IsDowned, "disconnecting carrier must drop carried player cleanly");
        Assert(affected.Contains(1), "dropped player must be reported in affectedPlayers for network broadcast");

        // Another teammate can now carry or revive the dropped player
        Assert(sys.TryToggleCarry(3, positions, out ushort cId2, out bool carrying2) && cId2 == 1 && carrying2,
            "another teammate must be able to pick up dropped player after carrier disconnects");

        // 2. Carried player disconnects mid-carry -> carrier is freed and reported in affectedPlayers
        affected.Clear();
        sys.HandleDisconnect(1, affected);
        Assert(sys.TryGetState(3, out EvadePlayerDownState p3) && p3.CarryingPlayerId == 0,
            "disconnecting carried player must clear carrier's CarryingPlayerId");
        Assert(affected.Contains(3), "freed carrier must be reported in affectedPlayers");

        // 3. Releasing E returns affectedTargetId so server resets client progress bar
        sys.EnsurePlayer(10);
        sys.EnsurePlayer(11);
        sys.EnsurePlayer(12);
        var revPositions = new[]
        {
            new EvadePlayerPosition(10, 0f, 0f, 0f),
            new EvadePlayerPosition(11, 1.0f, 0f, 0f),
            new EvadePlayerPosition(12, 1.2f, 0f, 0f),
        };
        Assert(sys.TryDownPlayer(10, out EvadePlayerDownState p10) == EvadeDownOutcome.Downed, "p10 down failed");
        Assert(sys.SetReviveHold(11, true, revPositions, out ushort startedTarget) && startedTarget == 10, "revive start failed");
        sys.Tick(1.2f, revPositions, revived, changed);
        Assert(p10.ReviveProgress > 0.35f, "revive progress did not advance");
        Assert(sys.SetReviveHold(11, false, revPositions, out ushort canceledTarget) && canceledTarget == 10,
            "releasing E must return canceled target ID for broadcast");
        Assert(p10.ReviveProgress == 0f, "revive progress must reset on release");

        // 4. Chaser downing an active reviver cancels revive and reports target in affectedPlayers
        Assert(sys.SetReviveHold(11, true, revPositions, out _), "revive restart failed");
        sys.Tick(1.0f, revPositions, revived, changed);
        affected.Clear();
        Assert(sys.TryDownPlayer(11, out _, affected) == EvadeDownOutcome.Downed, "downing reviver failed");
        Assert(p10.ReviveProgress == 0f && affected.Contains(10),
            "downing reviver must reset target revive progress and report target in affectedPlayers");

        // 5. Picking up a downed player being revived by a 3rd player cancels that revive and reports the 3rd player
        sys.EnsurePlayer(13);
        var fourPos = new[]
        {
            new EvadePlayerPosition(10, 0f, 0f, 0f),
            new EvadePlayerPosition(12, 1.0f, 0f, 0f),
            new EvadePlayerPosition(13, 1.1f, 0f, 0f),
        };
        Assert(sys.SetReviveHold(12, true, fourPos, out _), "p12 revive start failed");
        sys.Tick(1.0f, fourPos, revived, changed);
        affected.Clear();
        Assert(sys.TryToggleCarry(13, fourPos, out ushort pickedUp, out bool nowCarrying, affected) && pickedUp == 10 && nowCarrying,
            "p13 carry should pick up p10");
        Assert(p10.ReviveProgress == 0f && affected.Contains(12)
            && sys.TryGetState(12, out EvadePlayerDownState p12) && p12.RevivingTargetId == 0,
            "picking up a player being revived must cancel the reviver and report them in affectedPlayers");

        // 6. Void death (ForceEliminate) and entering spectator (SetSpectating) mid-carry release carried partner
        affected.Clear();
        sys.ForceEliminate(13, affected);
        Assert(p10.CarriedByPlayerId == 0 && affected.Contains(10) && sys.IsEliminated(13),
            "ForceEliminate on carrier must release carried player");

        Assert(sys.TryToggleCarry(12, fourPos, out ushort pickedUp2, out bool nowCarrying2) && pickedUp2 == 10 && nowCarrying2,
            "p12 carry failed");
        affected.Clear();
        EvadePlayerDownState specState = sys.SetSpectating(12, affected);
        Assert(specState.Status == EvadeSurvivalStatus.Spectating && p10.CarriedByPlayerId == 0 && affected.Contains(10),
            "SetSpectating on carrier must release carried player and set Spectating status");

        // 7. Spectators do not count as active participants or trigger false early all-out wipes
        var specRound = new EvadeRoundLogic();
        specRound.BeginRound(1, 180f, new ushort[] { 1, 2 });
        specRound.SetPlayerStatus(1, EvadeSurvivalStatus.Spectating, 0);
        specRound.SetPlayerStatus(2, EvadeSurvivalStatus.Spectating, 0);
        Assert(specRound.ActiveParticipantCount() == 0, "spectators must not count toward ActiveParticipantCount");
        Assert(!specRound.Tick(5f), "all-spectating lobby must not falsely end early as AllOut");

        // 8. NaN / Infinity / negative inputs cannot corrupt state machines
        Assert(!specRound.Tick(float.NaN) && !specRound.Tick(float.PositiveInfinity) && !specRound.Tick(-10f),
            "EvadeRoundLogic.Tick must ignore non-finite and negative deltaTime");
        var brain = new EvadeChaserBrain();
        brain.TriggerStagger(float.NaN);
        Assert(brain.State == EvadeChaserState.Wander, "NaN stagger must be ignored");
        brain.Update(float.NaN, new[] { new EvadeChaserCandidate(1, float.NaN, true, true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget, "NaN candidate distance must not trigger Chase");
        Assert(brain.GetMoveSpeed(float.NaN) > 0f, "NaN speed multiplier must fall back to 1f");
        List<EvadeShoveHit> badHits = EvadeKnockbackSystem.EvaluateShoveHits(
            float.NaN, 0f, 0f, 0f, 1f, new[] { new EvadeShoveTarget(1, 0f, 0f, 2f) });
        Assert(badHits.Count == 0, "NaN actor origin must return 0 shove hits");
        List<EvadeShoveHit> badTargetHits = EvadeKnockbackSystem.EvaluateShoveHits(
            0f, 0f, 0f, float.NaN, float.NaN,
            new[] { new EvadeShoveTarget(1, float.PositiveInfinity, 0f, 2f), new EvadeShoveTarget(2, 0f, 0f, 1.5f) });
        Assert(badTargetHits.Count == 1 && badTargetHits[0].ChaserId == 2,
            "non-finite target skipped while valid close target still hit safely");

        // 7. World-space 3D audio rolloff curve (loud Roblox Evade blast: 1.0 out to 14m, audible out to 75m)
        Assert(Math.Abs(EvadeProximityMath.DefaultChaserAudioMinDistance - 14f) < 0.001f
            && Math.Abs(EvadeProximityMath.DefaultChaserAudioMaxDistance - 75f) < 0.001f,
            "chaser audio min/max distance must be 14m..75m");
        EvadeProximityMath.AudioRolloffPoint[] rolloff = EvadeProximityMath.BuildChaserAudioRolloffPoints(14f, 75f);
        Assert(rolloff.Length >= 5, "rolloff curve must have at least 5 control points");
        Assert(Math.Abs(rolloff[0].DistanceMeters - 0f) < 0.001f && Math.Abs(rolloff[0].Volume - 1f) < 0.001f,
            "rolloff must start at (0m, 1.0)");
        Assert(Math.Abs(rolloff[1].DistanceMeters - 14f) < 0.001f && Math.Abs(rolloff[1].Volume - 1f) < 0.001f,
            "rolloff must stay at full 1.0 volume out to 14m");
        Assert(Math.Abs(rolloff[rolloff.Length - 1].DistanceMeters - 75f) < 0.001f
            && Math.Abs(rolloff[rolloff.Length - 1].Volume - 0f) < 0.001f,
            "rolloff must reach 0 volume at maxDistance (75m), not 1.0m");
        for (int i = 1; i < rolloff.Length; i++)
        {
            Assert(rolloff[i].DistanceMeters > rolloff[i - 1].DistanceMeters,
                "rolloff distances must strictly increase in world meters");
            Assert(rolloff[i].Volume <= rolloff[i - 1].Volume,
                "rolloff volume must monotonically decrease with distance");
        }

        Assert(rolloff.Any(p => p.DistanceMeters >= 23f && p.Volume >= 0.70f),
            "chaser audio must still be loud (>=0.70) around 24m");
        Assert(rolloff.Any(p => p.DistanceMeters >= 39f && p.Volume >= 0.35f),
            "chaser audio must remain audible (>=0.35) around 40m");
        EvadeProximityMath.AudioRolloffPoint[] safeRolloff = EvadeProximityMath.BuildChaserAudioRolloffPoints(float.NaN, -5f);
        Assert(safeRolloff[safeRolloff.Length - 1].DistanceMeters >= 70f,
            "invalid rolloff min/max must fall back to safe world-meter defaults");

        // 8. Round winner selection: All-Out wipe must produce ZERO human winners (Nextbots win)
        EvadeRoundLogic soloLoss = new EvadeRoundLogic();
        soloLoss.BeginRound(1, 180f, new ushort[] { 1 });
        soloLoss.Tick(EvadeRoundLogic.StartGraceSeconds + 0.1f);
        soloLoss.SetPlayerStatus(1, EvadeSurvivalStatus.Downed, 1);
        Assert(soloLoss.Tick(EvadeRoundLogic.AllOutEndDelaySeconds + 0.1f), "solo downed should end round");
        Assert(soloLoss.EndedEarlyAllOut, "solo downed should set EndedEarlyAllOut");
        Assert(soloLoss.DetermineWinners(new ushort[] { 1 }).Count == 0,
            "solo All-Out wipe must return 0 winners so player does NOT get 'You Won'");

        EvadeRoundLogic teamLoss = new EvadeRoundLogic();
        teamLoss.BeginRound(2, 180f, new ushort[] { 1, 2, 3 });
        teamLoss.Tick(EvadeRoundLogic.StartGraceSeconds + 0.1f);
        teamLoss.SetPlayerStatus(1, EvadeSurvivalStatus.Eliminated, 3);
        teamLoss.SetPlayerStatus(2, EvadeSurvivalStatus.Downed, 2);
        teamLoss.SetPlayerStatus(3, EvadeSurvivalStatus.Downed, 1);
        Assert(teamLoss.Tick(EvadeRoundLogic.AllOutEndDelaySeconds + 0.1f), "full team down should end round");
        Assert(teamLoss.DetermineWinners(new ushort[] { 1, 2, 3 }).Count == 0,
            "multiplayer All-Out wipe must return 0 winners");

        EvadeRoundLogic survivalWin = new EvadeRoundLogic();
        survivalWin.BeginRound(3, 10f, new ushort[] { 1, 2, 3 }, 0f);
        survivalWin.SetPlayerStatus(1, EvadeSurvivalStatus.Eliminated, 3);
        survivalWin.SetPlayerStatus(2, EvadeSurvivalStatus.Standing, 1);
        survivalWin.SetPlayerStatus(3, EvadeSurvivalStatus.Standing, 0);
        Assert(survivalWin.Tick(10.5f), "timer expiry should end round");
        Assert(!survivalWin.EndedEarlyAllOut, "timer survival must not set EndedEarlyAllOut");
        List<ushort> winners = survivalWin.DetermineWinners(new ushort[] { 1, 2, 3 });
        Assert(winners.Count == 2 && winners[0] == 3 && winners[1] == 2,
            "timer survival must award win only to surviving players ordered by fewest downs");

        // 9. Small player-sized pill contact bounds (1.05m horizontal radius, [-1.2, +2.6] vertical window)
        // Standing player on same floor: chaser floor pivot y=0, player capsule center y=1.50
        Assert(EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.95f, 1.50f, 0f),
            "standing player directly against bot core (r=0.95m, dy=+1.50m) must be caught");
        Assert(EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.85f, 1.05f, 0f),
            "crouching player directly against bot core (r=0.85m, dy=+1.05m) must be caught");
        Assert(EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.8f, -1.1f, 0f),
            "player slightly lower on stairs/ramp (dy=-1.1m) must be caught");
        Assert(!EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 1.5f, 1.50f, 0f),
            "player near outer edge of 4.5m billboard (r=1.5m > 1.05m) must NOT be caught");
        Assert(!EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.4f, 3.0f, 0f),
            "player jumping over bot's head (dy=+3.0m > +2.6m) must reliably NOT be caught");
        Assert(!EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.4f, -1.4f, 0f),
            "player below vertical window (dy=-1.4m < -1.2m) must NOT be caught");
        Assert(!EvadeChaserBrain.IsWithinContactBounds(float.NaN, 0f, 0f, 0f, 0f, 0f),
            "NaN contact coordinates must safely return false");

        // 10. Unlimited-height wall climbing at 0.75x chase speed + ceiling/mall roof protection
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: false, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 3.5f, horizontalDistance: 4f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: true, obstacleAhead: true),
            "wandering chaser must not trigger chase climb");
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0.2f,
            heightDeltaY: 3.5f, horizontalDistance: 4f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: true, obstacleAhead: true),
            "chaser on climb cooldown must wait before climbing again");
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 8.0f, horizontalDistance: 5f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: true, obstacleAhead: true, targetIsAirborne: false, ceilingBlocked: true),
            "ceiling/roof overhead must prevent starting a climb");
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 0.4f, horizontalDistance: 8f, navPathBlockedOrPartial: false,
            isStuckWhileChasing: false, obstacleAhead: false),
            "flat open-ground chase must stay on normal NavMesh");
        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 2.8f, horizontalDistance: 12f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: false, obstacleAhead: false),
            "higher target with partial/blocked NavMesh path must trigger climb");
        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 2.2f, horizontalDistance: 5f, navPathBlockedOrPartial: false,
            isStuckWhileChasing: false, obstacleAhead: false),
            "close target on crate/ledge above chaser must trigger climb immediately");
        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 0.3f, horizontalDistance: 4f, navPathBlockedOrPartial: false,
            isStuckWhileChasing: true, obstacleAhead: true),
            "stuck chasing against a crate/barrier ahead must trigger vault/climb");

        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 7.0f, horizontalDistance: 5f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: false, obstacleAhead: true),
            "second-floor height (7.0m) must now be climbable");
        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 24.0f, horizontalDistance: 42f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: false, obstacleAhead: true),
            "tall 24m tower/wall at 42m horizontal distance must be climbable (no 3.5m or 28m cap)");

        // Climb vertical speed is exactly 0.75x current chase speed (11.85 m/s at base 15.8, scaling with FasterBots)
        EvadeChaserBrain.ComputeClimbDisplacement(
            0f, 0f, 0f, 5f, 12.0f, 0f,
            EvadeChaserBrain.BaseChaseSpeed, 1f, obstacleAhead: true, elapsedClimbSeconds: 0.1f, deltaTime: 0.1f,
            out float wallMoveX, out float wallMoveY, out float wallMoveZ);
        Assert(Math.Abs(wallMoveY - (15.8f * 0.75f * 0.1f)) < 0.001f && wallMoveX > 0f && Math.Abs(wallMoveZ) < 0.001f,
            $"base climb rate must be exact 0.75x chase speed (1.185m in 0.1s), got ({wallMoveX}, {wallMoveY}, {wallMoveZ})");

        float fasterChaseSpeed = EvadeChaserBrain.BaseChaseSpeed * EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.FasterBots).ChaserSpeedMultiplier;
        EvadeChaserBrain.ComputeClimbDisplacement(
            0f, 0f, 0f, 5f, 12.0f, 0f,
            fasterChaseSpeed, EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.FasterBots).ChaserSpeedMultiplier,
            obstacleAhead: true, elapsedClimbSeconds: 0.5f, deltaTime: 0.1f,
            out _, out float fasterWallMoveY, out _);
        Assert(Math.Abs(fasterWallMoveY - (fasterChaseSpeed * 0.75f * 0.1f)) < 0.001f && fasterWallMoveY > wallMoveY,
            $"FasterBots climb speed must scale automatically to 0.75x boosted chase speed, got {fasterWallMoveY}");

        EvadeChaserBrain.ComputeClimbDisplacement(
            0f, 7.2f, 0f, 5f, 8.5f, 0f,
            EvadeChaserBrain.BaseChaseSpeed, 1f, obstacleAhead: false, elapsedClimbSeconds: 0.8f, deltaTime: 0.1f,
            out float topMoveX, out _, out _);
        Assert(topMoveX > wallMoveX * 1.8f,
            $"after clearing ledge lip, horizontal surge ({topMoveX}) must exceed wall-hug horizontal step ({wallMoveX})");

        EvadeChaserBrain.ComputeClimbDisplacement(
            0f, 0f, 0f, 5f, 3.2f, 0f,
            EvadeChaserBrain.BaseChaseSpeed, 1f, false, 0.1f, float.NaN,
            out float nanX, out float nanY, out float nanZ);
        Assert(nanX == 0f && nanY == 0f && nanZ == 0f, "NaN deltaTime must produce zero climb displacement");

        Assert(!EvadeChaserBrain.ShouldFinishClimb(0.1f, 2.5f, 3.0f, obstacleAhead: false, ceilingBlocked: false, hasWalkableSurfaceBelow: true),
            "climb must not exit before ClimbMinDurationSeconds unless ceiling-blocked");
        Assert(EvadeChaserBrain.ShouldFinishClimb(0.1f, 1.0f, 12.0f, obstacleAhead: true, ceilingBlocked: true, hasWalkableSurfaceBelow: false),
            "solid ceiling overhead must end climb immediately");
        Assert(!EvadeChaserBrain.ShouldFinishClimb(4.0f, 8.0f, 20.0f, obstacleAhead: true, ceilingBlocked: false, hasWalkableSurfaceBelow: false),
            "tall climb past 3.2s and 3.5m height must keep climbing smoothly");
        Assert(EvadeChaserBrain.ShouldFinishClimb(0.8f, 7.05f, 8.50f, obstacleAhead: false, ceilingBlocked: false, hasWalkableSurfaceBelow: true),
            "clearing onto upper floor (y=7.05) for standing player (center y=8.50) must finish climb cleanly");
        Assert(EvadeChaserBrain.ShouldFinishClimb(EvadeChaserBrain.ClimbMaxDurationSeconds + 0.1f, 1.0f, 300f, obstacleAhead: true, ceilingBlocked: false, hasWalkableSurfaceBelow: false),
            "exceeding safety max climb duration must end climb");

        // Sealed mall ceiling clamp keeps chasers inside EvadeMall across every themed zone's ceiling height
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(0f, 0f) - EvadeMallLayout.AtriumCeilingY) < 0.001f,
            "atrium center must report AtriumCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(0f, -50f) - EvadeMallLayout.FoodCourtVaultCeilingY) < 0.001f,
            "food court hall must report FoodCourtVaultCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(-65f, -46f) - EvadeMallLayout.ArcadeCeilingY) < 0.001f,
            "arcade play hall must report ArcadeCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(65f, -46f) - EvadeMallLayout.ParkingGarageCeilingY) < 0.001f,
            "parking garage must report ParkingGarageCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(-65f, 46f) - EvadeMallLayout.StandardCeilingY) < 0.001f,
            "department store must report StandardCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(65f, 46f) - EvadeMallLayout.StandardCeilingY) < 0.001f,
            "cinema must report StandardCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(-102f, 0f) - EvadeMallLayout.StandardCeilingY) < 0.001f,
            "back-of-house must report StandardCeilingY");
        float clampedMallY = EvadeChaserBrain.ClampToInteriorCeiling(15.0f, EvadeMallLayout.GetMaxChaserPivotY(-65f, 46f), out bool hitMallCeil);
        Assert(hitMallCeil && clampedMallY < EvadeMallLayout.StandardCeilingY,
            "sealed mall ceiling clamp must stop chasers before reaching the roof");
        float unclampedGarageTopY = EvadeChaserBrain.ClampToInteriorCeiling(EvadeMallLayout.GarageTopDeckY, EvadeMallLayout.GetMaxChaserPivotY(83f, -46f), out bool hitGarageCeil);
        Assert(!hitGarageCeil && Math.Abs(unclampedGarageTopY - EvadeMallLayout.GarageTopDeckY) < 0.001f,
            "chasers must be able to climb onto parking garage top deck (y=10.5) without hitting ceiling clamp");
        float unclampedMallY = EvadeChaserBrain.ClampToInteriorCeiling(7.0f, EvadeMallLayout.GetMaxChaserPivotY(0f, 0f), out bool hitAtriumMid);
        Assert(!hitAtriumMid && Math.Abs(unclampedMallY - 7.0f) < 0.001f,
            "climbing to upper mezzanine (y=7.0) inside mall must not be blocked by ceiling clamp");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(164f, 0f) - EvadeMallLayout.ExpansionCeilingY) < 0.001f,
            "expansion standard zone (EastAnchorStore) must report ExpansionCeilingY");
        Assert(Math.Abs(EvadeMallLayout.GetInteriorCeilingY(-164f, 15f) - EvadeMallLayout.ExpansionVaultCeilingY) < 0.001f,
            "expansion vaulted court (WestCourt) must report ExpansionVaultCeilingY");
        float unclampedThirdFloorY = EvadeChaserBrain.ClampToInteriorCeiling(EvadeMallLayout.ThirdFloorY, EvadeMallLayout.GetMaxChaserPivotY(164f, 0f), out bool hitExpThirdCeil);
        Assert(!hitExpThirdCeil && Math.Abs(unclampedThirdFloorY - EvadeMallLayout.ThirdFloorY) < 0.001f,
            "chasers must be able to roam Floor 2 (y=14.0) inside expansion wings without hitting ceiling clamp");
        float clampedExpY = EvadeChaserBrain.ClampToInteriorCeiling(22.0f, EvadeMallLayout.GetMaxChaserPivotY(164f, 0f), out bool hitExpRoof);
        Assert(hitExpRoof && clampedExpY < EvadeMallLayout.ExpansionCeilingY,
            "expansion ceiling clamp must stop chasers before reaching the 21m roof");

        // 13. Downed / Carry / Revive procedural pose math, smooth 0.25s blends, and local camera offsets
        Assert(EvadePlayerPoseMath.ResolveTargetPose(EvadeSurvivalStatus.Standing, 0, 0) == EvadePlayerVisualPose.Standing,
            "normal standing player must resolve to Standing pose");
        Assert(EvadePlayerPoseMath.ResolveTargetPose(EvadeSurvivalStatus.Downed, 0, 0) == EvadePlayerVisualPose.DownedProne,
            "uncarried downed player must resolve to DownedProne");
        Assert(EvadePlayerPoseMath.ResolveTargetPose(EvadeSurvivalStatus.Downed, 2, 0) == EvadePlayerVisualPose.CarriedShoulder,
            "carried downed player must resolve to CarriedShoulder");
        Assert(EvadePlayerPoseMath.ResolveTargetPose(EvadeSurvivalStatus.Standing, 0, 1) == EvadePlayerVisualPose.RevivingKneel,
            "standing reviver holding E must resolve to RevivingKneel");
        Assert(EvadePlayerPoseMath.ResolveTargetPose(EvadeSurvivalStatus.Eliminated, 2, 1) == EvadePlayerVisualPose.Standing,
            "eliminated player must resolve cleanly back to Standing");

        var blend = new EvadePoseBlendState();
        Assert(!blend.HasAnyActiveWeight, "fresh pose blend must start with zero weights");
        blend.Step(EvadePlayerVisualPose.DownedProne, false, 3.0f, 0.125f);
        Assert(blend.ProneWeight > 0.45f && blend.ProneWeight < 0.55f,
            $"prone weight halfway through 0.25s blend should be ~0.5, got {blend.ProneWeight}");
        blend.Step(EvadePlayerVisualPose.DownedProne, false, 3.0f, 0.15f);
        Assert(Math.Abs(blend.ProneWeight - 1f) < 0.001f && blend.CrawlAmplitude > 0.5f && blend.CrawlPhase > 0f,
            "moving downed player must reach full prone weight and active crawl cycle");

        EvadePlayerPoseMath.ComputeLocalCameraPose(blend, headWorldY: 2.67f, floorWorldY: 0f,
            out float downedCamOffsetY, out float downedCamRoll, out float downedCarryBlend);
        float effectiveDownedEyeY = 2.67f + downedCamOffsetY;
        Assert(effectiveDownedEyeY >= 0.48f && effectiveDownedEyeY <= 0.58f && downedCamRoll > 4.5f && downedCarryBlend == 0f,
            $"downed camera must drop near 0.5m above floor with roll tilt (got eyeY={effectiveDownedEyeY}, roll={downedCamRoll})");

        // Crouched player getting downed still lands at ~0.50m above floor without clipping underneath
        float crouchedDownOffset = EvadePlayerPoseMath.ComputeDownedCameraOffsetY(headWorldY: 1.87f, floorWorldY: 0f);
        Assert(Math.Abs((1.87f + crouchedDownOffset) - EvadePlayerPoseMath.DownedCameraEyeHeightAboveFloor) < 0.01f,
            $"crouched downed camera must also land at 0.50m above floor, got {1.87f + crouchedDownOffset}");

        EvadeProceduralBonePose pronePoseA = EvadePlayerPoseMath.ComputeBonePose(blend);
        Assert(Math.Abs(pronePoseA.ModelLocalEuler.X - EvadePlayerPoseMath.PronePitchDegrees) < 0.1f,
            "prone model root must pitch forward face-down (~82 deg)");
        blend.Step(EvadePlayerVisualPose.DownedProne, false, 3.0f, 0.2f);
        EvadeProceduralBonePose pronePoseB = EvadePlayerPoseMath.ComputeBonePose(blend);
        Assert(Math.Abs(pronePoseB.UpperArmLEuler.X - pronePoseA.UpperArmLEuler.X) > 2f,
            "crawling downed player must animate arms continuously as CrawlPhase advances");

        // Transition to CarriedShoulder -> blends CarryWeight to 1 and ProneWeight to 0 over 0.25s
        blend.Step(EvadePlayerVisualPose.CarriedShoulder, false, 0f, 0.30f);
        Assert(Math.Abs(blend.CarryWeight - 1f) < 0.001f && blend.ProneWeight == 0f,
            "picking up downed player must smoothly blend into CarriedShoulder");
        EvadePlayerPoseMath.ComputeLocalCameraPose(blend, 2.67f, 0f, out _, out float carriedRoll, out float carriedBlend);
        Assert(Math.Abs(carriedBlend - 1f) < 0.001f && carriedRoll < -5f,
            $"carried camera must blend fully to carrier shoulder view with subtle roll, got blend={carriedBlend}, roll={carriedRoll}");

        // Reviver kneel + clean blend back out to Standing
        blend.ResetImmediate();
        Assert(!blend.HasAnyActiveWeight, "ResetImmediate must zero all pose weights");
        blend.Step(EvadePlayerVisualPose.RevivingKneel, false, 0f, 0.30f);
        Assert(Math.Abs(blend.ReviveWeight - 1f) < 0.001f, "holding E must blend reviver into kneeling pose");
        EvadeProceduralBonePose revivePose = EvadePlayerPoseMath.ComputeBonePose(blend);
        Assert(revivePose.ModelLocalOffset.Y < -0.4f && revivePose.SpineEuler.X > 20f && revivePose.LowerLegREuler.X > 50f,
            "reviver kneel must lower body, lean torso forward, and bend knees");
        EvadePlayerPoseMath.ComputeLocalCameraPose(blend, 2.67f, 0f, out float reviveCamDrop, out _, out _);
        Assert(reviveCamDrop < -0.5f, "local reviver camera must dip when kneeling to revive");
        blend.Step(EvadePlayerVisualPose.Standing, false, 0f, 0.30f);
        Assert(!blend.HasAnyActiveWeight, "releasing E / completing revive must smoothly blend all weights back to zero");
        blend.Step(EvadePlayerVisualPose.DownedProne, false, float.NaN, float.NaN);
        Assert(!blend.HasAnyActiveWeight, "NaN deltaTime/speed must not corrupt pose blend state");

        // 11. Airborne target tracking (no stall when player jumps/bhops/grapples midair; no climbing empty air from afar)
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 3.0f, horizontalDistance: 14f, navPathBlockedOrPartial: true,
            isStuckWhileChasing: false, obstacleAhead: false, targetIsAirborne: true),
            "must NOT climb empty air 14m away when target simply jumped/grappled midair");
        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
            isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
            heightDeltaY: 3.0f, horizontalDistance: 5f, navPathBlockedOrPartial: false,
            isStuckWhileChasing: false, obstacleAhead: false, targetIsAirborne: true),
            "should leap up to tag a close airborne player directly overhead within MaxClimbHeight");

        EvadeChaserBrain.ResolveChaseDestination(
            chaserY: 0f, targetX: 20f, targetY: 12f, targetZ: -5f,
            hasGroundHitBelowTarget: true, groundHitY: 0.5f,
            hasNavSample: true, navSampleX: 19.5f, navSampleY: 0.5f, navSampleZ: -5f,
            out float navDestX, out float navDestY, out float navDestZ, out bool useDirect1);
        Assert(!useDirect1 && Math.Abs(navDestX - 19.5f) < 0.001f && Math.Abs(navDestY - 0.5f) < 0.001f,
            "airborne player over NavMesh must ground-project destination to NavMesh underneath them");

        EvadeChaserBrain.ResolveChaseDestination(
            chaserY: 2f, targetX: 30f, targetY: 15f, targetZ: 10f,
            hasGroundHitBelowTarget: false, groundHitY: 0f,
            hasNavSample: false, navSampleX: 0f, navSampleY: 0f, navSampleZ: 0f,
            out float fbX, out float fbY, out float fbZ, out bool useDirect2);
        Assert(useDirect2 && Math.Abs(fbX - 30f) < 0.001f && Math.Abs(fbY - 2f) < 0.001f && Math.Abs(fbZ - 10f) < 0.001f,
            "airborne player far off-NavMesh must fall back to direct XZ steering instead of stalling");

        // 12. Direct ledge drop-off / leap-off instead of detouring around stairs
        Assert(!EvadeChaserBrain.ShouldStartLedgeDrop(
            isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
            heightDeltaY: -0.4f, horizontalDistance: 8f, navPathBlockedOrPartial: false,
            navPathLength: 25f, wallBlockingLedgeEdge: false),
            "target at similar elevation must not trigger ledge drop");
        Assert(!EvadeChaserBrain.ShouldStartLedgeDrop(
            isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
            heightDeltaY: -4.0f, horizontalDistance: 10f, navPathBlockedOrPartial: false,
            navPathLength: 11f, wallBlockingLedgeEdge: false),
            "direct short NavMesh ramp (11m vs 10m) should stay on NavMesh");
        Assert(!EvadeChaserBrain.ShouldStartLedgeDrop(
            isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
            heightDeltaY: -4.0f, horizontalDistance: 10f, navPathBlockedOrPartial: true,
            navPathLength: 30f, wallBlockingLedgeEdge: true),
            "solid wall blocking ledge edge must prevent trying to drop through wall");
        Assert(EvadeChaserBrain.ShouldStartLedgeDrop(
            isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
            heightDeltaY: -3.5f, horizontalDistance: 10f, navPathBlockedOrPartial: false,
            navPathLength: 22f, wallBlockingLedgeEdge: false),
            "detouring NavMesh path (>1.4x direct distance) to lower target must trigger direct ledge drop");
        Assert(EvadeChaserBrain.ShouldStartLedgeDrop(
            isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
            heightDeltaY: -2.0f, horizontalDistance: 6f, navPathBlockedOrPartial: true,
            navPathLength: 0f, wallBlockingLedgeEdge: false),
            "partial/missing NavMesh path to lower target must trigger direct ledge drop");

        float dropVelY = EvadeChaserBrain.DropInitialJumpVelocityY;
        EvadeChaserBrain.ComputeLedgeDropStep(
            0f, 8f, 0f, 10f, 0f, 0f, EvadeChaserBrain.BaseChaseSpeed, ref dropVelY, 0.25f,
            out float dMoveX, out float dMoveY, out float dMoveZ);
        Assert(dMoveX > 3f && dMoveY < 0f && dropVelY < 0f && Math.Abs(dMoveZ) < 0.001f,
            $"ledge drop must accelerate forward & downward under gravity: ({dMoveX}, {dMoveY}, velY={dropVelY})");
        Assert(!EvadeChaserBrain.ShouldFinishLedgeDrop(0.1f, -5f, hitGroundBelow: true),
            "ledge drop must not finish before DropMinDurationSeconds");
        Assert(EvadeChaserBrain.ShouldFinishLedgeDrop(0.4f, -8f, hitGroundBelow: true),
            "ledge drop hitting ground while descending must finish and re-snap to NavMesh");
    }

    public static void RunUnityRuntimeAndProtocolAudit(DirectoryInfo repoRoot)
    {
        string evadeDir = Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade");
        string chaserServerSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadeChaserServer.cs"));
        string chaserVisualSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadeChaserVisual.cs"));
        string specialFxSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadeSpecialEffects.cs"));
        string networkingSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadeNetworking.cs"));
        string evadeModeSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadeMode.cs"));
        string serverPlayerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "Entity", "Server", "ServerPlayer.cs"));
        string clientPlayerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "Entity", "Client", "ClientPlayer.cs"));
        string nsmSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "NetworkServerManager.cs"));
        string localWeaponSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Weapon", "LocalWeaponManager.cs"));
        string throwableSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Weapon", "ThrowableManager.cs"));
        string powerMenuSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "PowerInGameMenu.cs"));
        string gameStartSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Menu", "GameStart.cs"));
        string gameModeTipSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Menu", "GameModeTip.cs"));
        string graphicsSettings = File.ReadAllText(Path.Combine(repoRoot.FullName, "ProjectSettings", "GraphicsSettings.asset"));

        // 1. NavMesh-less map fallback + vertical ledge-climbing + direct ledge drop-off + airborne target projection
        Assert(chaserServerSrc.Contains("_useNavMesh") && chaserServerSrc.Contains("SteerDirectlyToward") && chaserServerSrc.Contains("ProjectToGround"),
            "EvadeChaserServer must support direct-steering fallback on NavMesh-less maps");
        Assert(chaserServerSrc.Contains("BeginClimb")
            && chaserServerSrc.Contains("TickClimbStep")
            && chaserServerSrc.Contains("FinishClimb")
            && chaserServerSrc.Contains("IsClimbBlockedByCeilingOrRoof")
            && chaserServerSrc.Contains("EvadeMallLayout.GetMaxChaserPivotY")
            && chaserServerSrc.Contains("abortedAtCeiling")
            && chaserServerSrc.Contains("BeginLedgeDrop")
            && chaserServerSrc.Contains("TickDropStep")
            && chaserServerSrc.Contains("FinishLedgeDrop")
            && chaserServerSrc.Contains("ResolveGroundProjectedTarget")
            && chaserServerSrc.Contains("IsTargetAirborne")
            && chaserServerSrc.Contains("TryReattachNavMeshAtCurrentElevation")
            && chaserServerSrc.Contains("EvadeChaserBrain.IsWithinContactBounds"),
            "EvadeChaserServer must support uncapped vertical climb with sealed-mall ceiling guards, ledge drop-off, airborne tracking, and tight pill contact bounds");
        Assert(!chaserVisualSrc.Contains("Collider"),
            "EvadeChaserVisual billboard must have zero colliders/triggers so catch zone stays the small center pill");

        string poseCtrlSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadePlayerPoseController.cs"));
        string overlayUiSrc = File.ReadAllText(Path.Combine(evadeDir, "EvadeOverlayUI.cs"));
        string moveCameraSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "PlayerCameraController", "MoveCamera.cs"));
        Assert(poseCtrlSrc.Contains("[DefaultExecutionOrder(250)]")
            && poseCtrlSrc.Contains("UpdateLocalFirstPersonCamera")
            && poseCtrlSrc.Contains("UpdateRemotePlayerModels")
            && poseCtrlSrc.Contains("ResetAllImmediate"),
            "EvadePlayerPoseController must drive local camera + remote model/bone poses cleanly");
        Assert(moveCameraSrc.Contains("evadeCameraOffset")
            && moveCameraSrc.Contains("evadeCameraRoll")
            && moveCameraSrc.Contains("evadeCameraPositionBlend")
            && moveCameraSrc.Contains("ResetEvadeCameraOverrides"),
            "MoveCamera must support and reset Evade camera offset/roll/shoulder overrides");
        Assert(overlayUiSrc.Contains("SetReviveProgress")
            && overlayUiSrc.Contains("FillMethod.Radial360")
            && overlayUiSrc.Contains("ReviveBarFill"),
            "EvadeOverlayUI must render a visible revive progress ring/bar");
        Assert(networkingSrc.Contains("state.RevivingTargetId")
            && evadeModeSrc.Contains("status.RevivingTargetId")
            && evadeModeSrc.Contains("UpdateReviveProgressHud")
            && evadeModeSrc.Contains("_poseController"),
            "EvadeNetworking and EvadeMode must sync RevivingTargetId and drive pose controller + revive progress HUD");
        Assert(chaserVisualSrc.Contains("BillboardSize = 4.5f")
            && chaserVisualSrc.Contains("BillboardHeightOffset = 2.45f")
            && chaserVisualSrc.Contains("source.priority = 0;")
            && chaserVisualSrc.Contains("source.dopplerLevel = 0f;")
            && chaserVisualSrc.Contains("_boostAudioSource")
            && chaserVisualSrc.Contains("GetChaserAudioClips(")
            && chaserVisualSrc.Contains("PickNextAudioVariantIndex(")
            && chaserVisualSrc.Contains("PlaySyncedAudioClip("),
            "EvadeChaserVisual must use enlarged 4.5f billboard, loud stacked priority-0 3D audio, and synced multi-variant audio rotation");
        string grapplingSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Grappling.cs"));
        Assert(grapplingSrc.Contains("TryFindGrappleTarget")
            && grapplingSrc.Contains("GetEvadeSurfaceMask")
            && grapplingSrc.Contains("GameMode.Evade"),
            "Grappling.cs must allow grappling solid world surfaces in Evade mode");
        Assert(evadeModeSrc.Contains("rawSpawns"),
            "EvadeMode.SelectChaserSpawnPositions must fall back to raw map spawns on NavMesh-less maps");

        // 2. URP 12.1.15 SpriteRenderer billboard, world-meter 3D audio rolloff, flicker light, and Managed Stripping protection
        Assert(graphicsSettings.Contains("fileID: 10753"),
            "ProjectSettings/GraphicsSettings.asset must keep Sprites/Default (10753) in m_AlwaysIncludedShaders");
        Assert(chaserVisualSrc.Contains("AddComponent<SpriteRenderer>()")
            && chaserVisualSrc.Contains("Sprite.Create(")
            && chaserVisualSrc.Contains("SpriteMeshType.FullRect")
            && !chaserVisualSrc.Contains("Shader.Find("),
            "EvadeChaserVisual must use SpriteRenderer + SpriteMeshType.FullRect instead of fragile Shader.Find MeshRenderer quads");
        Assert(chaserVisualSrc.Contains("AudioRolloffMode.Custom")
            && chaserVisualSrc.Contains("BuildChaserAudioRolloffPoints(")
            && !chaserVisualSrc.Contains("new Keyframe(1f, 0f)")
            && chaserVisualSrc.Contains("_audioSource.Stop();"),
            "EvadeChaserVisual must use world-meter CustomRolloff (NOT normalized 1f) and stop audio on destroy");
        Assert(chaserVisualSrc.Contains("BuildFlickerLight") && chaserVisualSrc.Contains("LightType.Point"),
            "EvadeChaserVisual must include flickering horror point light");

        // 2b. UnityLinker Managed Stripping Level High protection for Riptide [MessageHandler] methods
        string linkXmlPath = Path.Combine(evadeDir, "link.xml");
        Assert(File.Exists(linkXmlPath) && File.Exists(linkXmlPath + ".meta"),
            "Assets/Scripts/Evade/link.xml and its .meta must exist to prevent UnityLinker stripping");
        string linkXml = File.ReadAllText(linkXmlPath);
        Assert(linkXml.Contains("Evade.EvadeMode") && linkXml.Contains("Evade.EvadeNetworking"),
            "Evade link.xml must preserve Evade.EvadeMode and Evade.EvadeNetworking");
        Assert(evadeModeSrc.Contains("[Preserve]")
            && evadeModeSrc.Contains("[MessageHandler((ushort)ServerToClientId.EvadeSync, NetworkManager.PlayerHostedDemoMessageHandlerGroupId)]")
            && evadeModeSrc.Contains("[MessageHandler((ushort)ClientToServerId.EvadeAction, NetworkServerManager.PlayerHostedDemoMessageHandlerGroupId)]"),
            "Riptide EvadeSync & EvadeAction [MessageHandler] methods must live on EvadeMode (MonoBehaviour) with [Preserve]");
        Assert(!networkingSrc.Contains("[MessageHandler("),
            "EvadeNetworking static class must not duplicate [MessageHandler] methods");
        Assert(!evadeModeSrc.Contains("chaserGo.transform.SetParent(transform")
            && !evadeModeSrc.Contains("go.transform.SetParent(transform"),
            "EvadeMode must spawn chasers at scene root rather than under MapBound transform");

        // 2c. All-Out loss must never show 'You Won' or crash on empty winner list
        string gameModesSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "GameModes.cs"));
        string networkManagerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Multiplayer", "NetworkManager.cs"));
        Assert(gameModesSrc.Contains("Evade.EvadeMode.SelectRoundWinners("),
            "GameModes.GetAvailablePlayers must use EvadeMode.SelectRoundWinners so All-Out returns 0 winners");
        Assert(networkManagerSrc.Contains("if (list.Count > 0)")
            && networkManagerSrc.Contains("gameMode == GameMode.Evade && list.Count == 0")
            && networkManagerSrc.Contains("NEXTBOTS WIN"),
            "NetworkManager.StopRound must handle empty winner list for Evade All-Out loss without awarding a win");

        // 3. Special effects restore baseline cleanly and never dim chaser lights
        Assert(specialFxSrc.Contains("_capturedBaseline = false;")
            && specialFxSrc.Contains("GetComponentInParent<EvadeChaserVisual>()"),
            "EvadeSpecialEffects must reset baseline on RestoreAll and skip chaser flicker lights");

        // 4. Late-join snapshot sent after InitNetwork (InitRound/PlayerSpawn) and carried movement guarded
        int initCaseIdx = serverPlayerSrc.IndexOf("case RequestDataType.Init:", StringComparison.Ordinal);
        int initRoundCaseIdx = serverPlayerSrc.IndexOf("case RequestDataType.InitRound:", StringComparison.Ordinal);
        Assert(initCaseIdx > 0 && initRoundCaseIdx > initCaseIdx, "RequestData cases missing in ServerPlayer.cs");
        string initCaseBody = serverPlayerSrc.Substring(initCaseIdx, initRoundCaseIdx - initCaseIdx);
        Assert(!initCaseBody.Contains("SendLateJoinSnapshot"),
            "SendLateJoinSnapshot must NOT be called in RequestDataType.Init (before EvadeMode is instantiated)");
        Assert(serverPlayerSrc.Substring(initRoundCaseIdx).Contains("SendLateJoinSnapshot"),
            "SendLateJoinSnapshot must be called in RequestDataType.InitRound");
        Assert(serverPlayerSrc.Contains("IsPlayerBeingCarriedServer"),
            "ServerPlayer.PlayerMovement must avoid overwriting position of carried players");
        Assert(nsmSrc.Contains("EvadeMode.ResetSessionState()"),
            "NetworkServerManager.ResetProperties must reset Evade session round counter");

        // 5. Mode switching UI cleanup & clean 3rd-down elimination camera
        Assert(gameStartSrc.Contains("GameMode.Evade") && gameStartSrc.Contains("RestoreLocalization"),
            "GameStart must handle Evade icon/title and restore localization for other modes");
        Assert(gameModeTipSrc.Contains("GameMode.Evade") && gameModeTipSrc.Contains("RestoreLocalization"),
            "GameModeTip must handle Evade description and restore localization for other modes");
        Assert(clientPlayerSrc.Contains("NetworkManager.ClientGameMode == GameMode.Evade")
            && clientPlayerSrc.Contains("\"Nextbot\""),
            "ClientPlayer must show Nextbot killfeed and invoke DeadCamera cleanly on Evade elimination");
        Assert(localWeaponSrc.Contains("GameMode.Evade")
            && throwableSrc.Contains("NetworkManager.ClientGameMode != GameMode.Evade")
            && powerMenuSrc.Contains("GameMode.Evade"),
            "LocalWeaponManager, ThrowableManager, and PowerInGameMenu must cleanly disable guns/throwables/powers in Evade");

        // 6. Packet opcode read/write symmetry across EvadeNetworking.cs and EvadeMode.cs
        foreach (string syncOpcode in new[]
        {
            "ChaserSpawn", "ChaserPositions", "ChaserDespawn",
            "RoundMeta", "PlayerState", "KnockbackEffect", "PlayerRemoved",
            "ChaserSpawnSpot",
        })
        {
            Assert(networkingSrc.Contains($"EvadeSyncOpcode.{syncOpcode}"),
                $"EvadeNetworking missing writer for EvadeSyncOpcode.{syncOpcode}");
            Assert(evadeModeSrc.Contains($"case EvadeSyncOpcode.{syncOpcode}:"),
                $"EvadeMode missing reader for EvadeSyncOpcode.{syncOpcode}");
        }

        foreach (string actionOpcode in new[] { "ToggleCarry", "SetReviveHold", "ShoveChaser" })
        {
            Assert(networkingSrc.Contains($"EvadeActionOpcode.{actionOpcode}"),
                $"EvadeNetworking missing writer for EvadeActionOpcode.{actionOpcode}");
            Assert(evadeModeSrc.Contains($"case EvadeActionOpcode.{actionOpcode}:"),
                $"EvadeMode missing reader for EvadeActionOpcode.{actionOpcode}");
        }

        // 7. Dedicated server (UNITY_SERVER) C# 9 parse check & zero .NET 5+ APIs in Evade scripts
        var serverSymbols = new[]
        {
            "UNITY_SERVER", "UNITY_STANDALONE_LINUX", "UNITY_2021_3_OR_NEWER", "UNITY_2021_2_OR_NEWER",
            "UNITY_2021_1_OR_NEWER", "UNITY_2020_3_OR_NEWER", "STEAMWORKS_LIN_OSX",
        };
        var parseOpts = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: serverSymbols);
        foreach (string file in Directory.EnumerateFiles(evadeDir, "*.cs", SearchOption.AllDirectories))
        {
            string code = File.ReadAllText(file);
            SyntaxTree tree = CSharpSyntaxTree.ParseText(code, parseOpts, file);
            Diagnostic[] errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            Assert(errors.Length == 0, $"UNITY_SERVER C# 9 parse errors in {file}: {string.Join("; ", errors.Select(e => e.ToString()))}");
            Assert(!code.Contains("float.IsFinite") && !code.Contains("double.IsFinite") && !code.Contains("Random.Shared"),
                $"Unsupported .NET 5+ API found in Unity 2021 script: {file}");
        }

        // 8. Dedicated pure-indoor Abandoned Mega-Mall (EvadeMall) layout, builder, and wiring audit
        VerifyEvadeMallSpecificationAndBuilder(repoRoot);
    }

    private static void VerifyEvadeMallSpecificationAndBuilder(DirectoryInfo repoRoot)
    {
        // 400m x 300m (120,000 m^2) 3-floor massive mall wrapping the 216m x 176m central core
        Assert(Math.Abs(EvadeMallLayout.TotalWidthX - 400f) < 0.01f
            && Math.Abs(EvadeMallLayout.TotalDepthZ - 300f) < 0.01f
            && Math.Abs(EvadeMallLayout.Footprint.Area - 120000f) < 1f
            && Math.Abs(EvadeMallLayout.CoreTotalWidthX - 216f) < 0.01f
            && Math.Abs(EvadeMallLayout.CoreTotalDepthZ - 176f) < 0.01f
            && EvadeMallLayout.LayoutVersion >= 3,
            $"Abandoned Mega-Mall must be 400m x 300m wrapping 216m x 176m core (LayoutVersion >= 3), got {EvadeMallLayout.TotalWidthX}x{EvadeMallLayout.TotalDepthZ}");
        Assert(EvadeMallLayout.UpperFloorY - EvadeMallLayout.GroundFloorY >= 6.5f
            && EvadeMallLayout.ThirdFloorY - EvadeMallLayout.UpperFloorY >= 6.5f
            && EvadeMallLayout.AtriumCeilingY >= 16f
            && EvadeMallLayout.ParkingGarageCeilingY >= 16f
            && EvadeMallLayout.ExpansionCeilingY >= 20f
            && EvadeMallLayout.ExpansionVaultCeilingY >= 23f
            && EvadeMallLayout.ServiceCorridorWidth >= 8f
            && EvadeMallLayout.NavAgentRadius >= 0.7f,
            "EvadeMall 3-floor clearances and NavMesh agent radius must cleanly fit nextbots");

        // Large-map chaser count scales to 12-16 while preserving 4-6 on standard maps
        Assert(EvadeChaserBrain.MinLargeMapChaserCount == 12 && EvadeChaserBrain.MaxLargeMapChaserCount == 16,
            "large mega-mall normal chaser range must be 12-16");
        for (int roll = 0; roll < 12; roll++)
        {
            int largeCount = EvadeChaserBrain.ChooseNormalChaserCount(8, roll, isLargeMap: true);
            Assert(largeCount >= 12 && largeCount <= 16, $"large map chaser count {largeCount} out of 12..16 range");
        }

        // All distinct themed zones exist, do not overlap each other, and exactly partition the 216x176 interior
        Assert(EvadeMallLayout.Zones.Length == 10, "EvadeMall must define all 10 zones (Atrium, 6 themed zones, 3 concourses)");
        float nonBohAreaSum = 0f;
        for (int i = 0; i < EvadeMallLayout.Zones.Length; i++)
        {
            EvadeMallZoneDef zone = EvadeMallLayout.Zones[i];
            Assert(zone.Bounds.Area >= 1000f && zone.CeilingY >= EvadeMallLayout.StandardCeilingY,
                $"zone {zone.Name} must have valid area and ceiling >= {EvadeMallLayout.StandardCeilingY}m");
            if (zone.Id == EvadeMallZoneId.BackOfHouse)
            {
                continue;
            }

            nonBohAreaSum += zone.Bounds.Area;
            for (int j = i + 1; j < EvadeMallLayout.Zones.Length; j++)
            {
                EvadeMallZoneDef other = EvadeMallLayout.Zones[j];
                if (other.Id == EvadeMallZoneId.BackOfHouse)
                {
                    continue;
                }

                Assert(!zone.Bounds.Overlaps(other.Bounds, padding: -0.01f),
                    $"zones {zone.Name} and {other.Name} must not overlap");
            }
        }

        float innerRectArea = (EvadeMallLayout.BohEastInnerX - EvadeMallLayout.BohWestInnerX)
            * (EvadeMallLayout.BohNorthInnerZ - EvadeMallLayout.BohSouthInnerZ);
        Assert(Math.Abs(nonBohAreaSum - innerRectArea) < 1.0f,
            $"non-BOH zones area sum ({nonBohAreaSum}) must exactly equal interior bounding box ({innerRectArea})");

        // Parking garage 4 staggered decks must maintain >= 6.0m vertical headroom everywhere
        Assert(EvadeMallLayout.UpperFloorY - EvadeMallLayout.GroundFloorY - 0.6f >= 6.0f
            && EvadeMallLayout.GarageTopDeckY - EvadeMallLayout.MidSubLevelY - 0.6f >= 6.0f
            && EvadeMallLayout.ParkingGarageCeilingY - EvadeMallLayout.GarageTopDeckY >= 6.0f,
            "every parking garage deck must maintain >= 6.0m clear headroom");

        // Every navigable ramp across all zones is >= 4.0m wide, <= 25 deg slope, and has >= 3.5m top headroom
        Assert(EvadeMallLayout.AllRamps.Length >= 20, $"EvadeMall must define all zone ramps, got {EvadeMallLayout.AllRamps.Length}");
        foreach (EvadeMallRampDef ramp in EvadeMallLayout.AllRamps)
        {
            Assert(ramp.Width >= EvadeMallLayout.MinDoorwayWidth,
                $"ramp {ramp.Name} width {ramp.Width}m must be >= {EvadeMallLayout.MinDoorwayWidth}m");
            Assert(ramp.SlopeDegrees > 5f && ramp.SlopeDegrees <= EvadeMallLayout.MaxRampSlopeDegrees,
                $"ramp {ramp.Name} slope {ramp.SlopeDegrees:F2} deg must be <= {EvadeMallLayout.MaxRampSlopeDegrees} deg");
            Assert(EvadeMallLayout.Footprint.ContainsPoint(ramp.StartX, ramp.StartZ, margin: 1.0f)
                && EvadeMallLayout.Footprint.ContainsPoint(ramp.EndX, ramp.EndZ, margin: 1.0f),
                $"ramp {ramp.Name} endpoints must lie strictly inside the sealed footprint");
            float topCeil = EvadeMallLayout.GetInteriorCeilingY(ramp.EndX, ramp.EndZ);
            Assert(topCeil - Math.Max(ramp.BottomY, ramp.TopY) >= 3.5f,
                $"ramp {ramp.Name} top must have >= 3.5m headroom below zone ceiling {topCeil}m");
        }

        // Graph connectivity & loop verification: every zone has >= 2 exits and all zones are reachable on BOTH floors
        Assert(EvadeMallLayout.AreAllZonesReachableOnFloor(0, out List<EvadeMallZoneId> unreachGF),
            $"ground floor zones unreachable from Atrium: {string.Join(", ", unreachGF)}");
        Assert(EvadeMallLayout.AreAllZonesReachableOnFloor(1, out List<EvadeMallZoneId> unreachUF),
            $"upper floor zones unreachable from Atrium: {string.Join(", ", unreachUF)}");
        foreach (EvadeMallZoneDef zone in EvadeMallLayout.Zones)
        {
            int gfExits = EvadeMallLayout.CountZoneExits(zone.Id, 0);
            int ufExits = EvadeMallLayout.CountZoneExits(zone.Id, 1);
            Assert(gfExits >= 2 && ufExits >= 2,
                $"zone {zone.Name} must have >= 2 exits on both floors (loop, no dead ends); got GF={gfExits}, UF={ufExits}");
        }

        foreach (EvadeMallPortalDef portal in EvadeMallLayout.Portals)
        {
            Assert(portal.Width >= EvadeMallLayout.MinDoorwayWidth && portal.Height >= EvadeMallLayout.MinDoorwayHeight,
                $"portal {portal.Name} ({portal.Width}x{portal.Height}m) must meet >= 4m wide and >= 5.8m tall clearances");
        }

        // Open Food Court & Atrium islands spaced >= 8m; Dept Store racks & Arcade cabinets spaced >= 4.0m
        Assert(EvadeMallLayout.AtriumPlanterIslands.Length == 4, "Atrium must have 4 planter islands");
        Assert(EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.AtriumPlanterIslands) >= 8.0f,
            "Atrium planter islands must be spaced >= 8.0m apart");
        foreach (EvadeMallRect planter in EvadeMallLayout.AtriumPlanterIslands)
        {
            Assert(!EvadeMallLayout.AtriumFountainBounds.Overlaps(planter, padding: 6.0f),
                "Atrium centerpiece fountain must keep >= 6.0m chase clearance from every planter island");
        }
        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.PlayerSpawns.Concat(EvadeMallLayout.ChaserSpawns))
        {
            if (sp.FloorIndex == 0 && sp.ZoneId == EvadeMallZoneId.CentralAtrium)
            {
                Assert(!EvadeMallLayout.AtriumFountainBounds.ContainsPoint(sp.X, sp.Z, margin: -1.5f),
                    $"Atrium ground spawn {sp.Name} must stay outside the central dry fountain landmark");
            }
        }
        Assert(EvadeMallLayout.ConcourseKiosks.Length == 4, "Concourses must have 4 freestanding center kiosks");
        foreach (EvadeMallRect kiosk in EvadeMallLayout.ConcourseKiosks)
        {
            Assert(EvadeMallLayout.Footprint.ContainsPoint(kiosk.CenterX, kiosk.CenterZ, margin: 4.0f),
                "concourse kiosk must lie inside mall footprint");
            if (kiosk.CenterZ > 28f)
            {
                Assert(kiosk.MinX - (-14f) >= 4.5f && 14f - kiosk.MaxX >= 4.5f,
                    "North Concourse kiosk must preserve >= 4.5m chase lanes on both sides");
            }
            else
            {
                Assert(kiosk.MinZ - (-7.5f) >= 4.5f && 7.5f - kiosk.MaxZ >= 4.5f,
                    "West/East Concourse kiosk must preserve >= 4.5m chase lanes on both sides");
            }
        }
        Assert(EvadeMallLayout.DeptStoreFittingRoomStrips.Length == 2,
            "Department Store must have 2 open-ended fitting-room strips");
        foreach (EvadeMallRect strip in EvadeMallLayout.DeptStoreFittingRoomStrips)
        {
            Assert(strip.MinX >= -96f && strip.MaxX <= -90f && strip.MinZ >= 14f && strip.MaxZ <= 78f,
                "Department Store fitting-room strip must sit cleanly along the West interior wall");
        }
        EvadeMallRect[][] allGarageCars =
        {
            EvadeMallLayout.GarageParkedCarsDeck1A,
            EvadeMallLayout.GarageParkedCarsDeck1B,
            EvadeMallLayout.GarageParkedCarsDeck2A,
            EvadeMallLayout.GarageParkedCarsDeck2B,
        };
        int totalCars = 0;
        foreach (EvadeMallRect[] deckCars in allGarageCars)
        {
            foreach (EvadeMallRect car in deckCars)
            {
                totalCars++;
                Assert(car.MinX >= 34f && car.MaxX <= 96f && car.MinZ >= -78f && car.MaxZ <= -14f,
                    "parked garage car must lie inside Parking Garage bounds");
                Assert(!car.Overlaps(EvadeMallLayout.GarageRampCore, padding: 1.5f),
                    "parked garage car must stay clear of the spiral ramp core");
            }
        }
        Assert(totalCars == 8, $"Parking Garage must define 8 parked abandoned cars across its 4 split decks, got {totalCars}");
        Assert(EvadeMallLayout.FoodCourtIslands.Length == 6, "Food Court must have 6 table islands");
        float minFoodCourtGap = EvadeMallLayout.GetMinEdgeGapBetweenFoodCourtIslands();
        Assert(minFoodCourtGap >= 8.0f, $"food-court islands must be spaced >= 8.0m apart, got {minFoodCourtGap:F2}m");
        float minRackGap = EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.DeptStoreRackIslands);
        Assert(minRackGap >= 4.5f, $"dept store rack aisles must be >= 4.5m wide, got {minRackGap:F2}m");
        float minArcadeGap = EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.ArcadeCabinetBanks);
        Assert(minArcadeGap >= 4.0f, $"arcade cabinet lanes must be >= 4.0m wide, got {minArcadeGap:F2}m");

        // All 12 storefronts reuse the 3-exit pattern with doorways >= 4m
        Assert(EvadeMallLayout.Storefronts.Length == 12, "EvadeMall must have 12 storefronts across concourses");
        foreach (EvadeMallStorefrontDef store in EvadeMallLayout.Storefronts)
        {
            Assert(store.ExitCount == 3, $"storefront {store.Name} must keep 3-exit pattern (zero dead ends)");
            Assert(store.FrontDoorWidth >= EvadeMallLayout.MinDoorwayWidth
                && store.RearDoorWidth >= EvadeMallLayout.MinDoorwayWidth
                && store.SideDoorWidth >= EvadeMallLayout.MinDoorwayWidth,
                $"storefront {store.Name} doorways must all be >= {EvadeMallLayout.MinDoorwayWidth}m wide");
        }

        // 32 Player spawns and 28 Chaser spawns spread across all major zones on valid walkable floors
        Assert(EvadeMallLayout.PlayerSpawns.Length == 32, $"EvadeMall must define 32 player spawns, got {EvadeMallLayout.PlayerSpawns.Length}");
        HashSet<EvadeMallZoneId> playerZones = new HashSet<EvadeMallZoneId>();
        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.PlayerSpawns)
        {
            Assert(EvadeMallLayout.IsPointOnWalkableFloor(sp.X, sp.Z, sp.FloorIndex),
                $"player spawn {sp.Name} ({sp.X}, {sp.Y}, {sp.Z}) is not on walkable floor {sp.FloorIndex}");
            Assert(sp.Y < EvadeMallLayout.GetInteriorCeilingY(sp.X, sp.Z) - 2.0f,
                $"player spawn {sp.Name} must sit safely below its zone ceiling");
            playerZones.Add(sp.ZoneId);
        }

        Assert(playerZones.Count >= 8, $"player spawns must cover all major zones, got {playerZones.Count} zones");
        for (int i = 0; i < EvadeMallLayout.PlayerSpawns.Length; i++)
        {
            for (int j = i + 1; j < EvadeMallLayout.PlayerSpawns.Length; j++)
            {
                EvadeMallSpawnDef a = EvadeMallLayout.PlayerSpawns[i];
                EvadeMallSpawnDef b = EvadeMallLayout.PlayerSpawns[j];
                float dx = a.X - b.X;
                float dy = a.Y - b.Y;
                float dz = a.Z - b.Z;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                Assert(dist >= 3.0f, $"player spawns {a.Name} and {b.Name} are too close ({dist:F2}m)");
            }
        }

        Assert(EvadeMallLayout.ChaserSpawns.Length == 28, $"EvadeMall must define 28 dedicated chaser spawns, got {EvadeMallLayout.ChaserSpawns.Length}");
        HashSet<EvadeMallZoneId> chaserZones = new HashSet<EvadeMallZoneId>();
        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ChaserSpawns)
        {
            Assert(EvadeMallLayout.IsPointOnWalkableFloor(sp.X, sp.Z, sp.FloorIndex),
                $"chaser spawn {sp.Name} ({sp.X}, {sp.Y}, {sp.Z}) is not on walkable floor {sp.FloorIndex}");
            Assert(sp.Y < EvadeMallLayout.GetMaxChaserPivotY(sp.X, sp.Z),
                $"chaser spawn {sp.Name} must sit below GetMaxChaserPivotY");
            chaserZones.Add(sp.ZoneId);
        }

        Assert(chaserZones.Count >= 8, $"chaser spawns must cover all major zones, got {chaserZones.Count} zones");

        // 36 Overhead grapple pods hang strictly below their zone ceiling across tall spaces
        Assert(EvadeMallLayout.GrapplePods.Length >= 32, $"EvadeMall must expand grapple pods across tall zones, got {EvadeMallLayout.GrapplePods.Length}");
        foreach (EvadeMallGrapplePodDef pod in EvadeMallLayout.GrapplePods)
        {
            float ceilY = EvadeMallLayout.GetInteriorCeilingY(pod.X, pod.Z);
            Assert(pod.Y > EvadeMallLayout.UpperFloorY + 3f && pod.Y < ceilY - 2.0f && pod.TrussY < ceilY - 1.0f,
                $"grapple pod {pod.Name} ({pod.X}, {pod.Y}, {pod.Z}) must hang cleanly below zone ceiling {ceilY}m");
        }

        // Wall signage covers every themed zone
        Assert(EvadeMallLayout.ZoneSigns.Length >= 12, "EvadeMall must place wall/archway signage naming each zone");
        HashSet<EvadeMallZoneId> signedZones = new HashSet<EvadeMallZoneId>(EvadeMallLayout.ZoneSigns.Select(s => s.ZoneId));
        Assert(signedZones.Contains(EvadeMallZoneId.FoodCourt)
            && signedZones.Contains(EvadeMallZoneId.DepartmentStore)
            && signedZones.Contains(EvadeMallZoneId.Cinema)
            && signedZones.Contains(EvadeMallZoneId.ArcadePlayZone)
            && signedZones.Contains(EvadeMallZoneId.ParkingGarage)
            && signedZones.Contains(EvadeMallZoneId.BackOfHouse),
            "wall signage must name Food Court, Department Store, Cinema, Arcade, Parking Garage, and Back-of-House");

        // Verify Editor scene builder (core + expansion partial) + BuildLocalWindows + runtime map registration & display wiring
        VerifyEvadeMallExpansionStructure();

        string builderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.cs");
        string expansionBuilderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.Expansion.cs");
        string wingsBatch1BuilderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.WingsBatch1.cs");
        string wingsBatch2BuilderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.WingsBatch2.cs");
        string buildWinPath = Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Editor", "BuildLocalWindows.cs");
        Assert(File.Exists(expansionBuilderPath), "EvadeMallSceneBuilder.Expansion.cs must exist as partial builder file");
        Assert(File.Exists(wingsBatch1BuilderPath), "EvadeMallSceneBuilder.WingsBatch1.cs must exist as partial builder file");
        Assert(File.Exists(wingsBatch2BuilderPath), "EvadeMallSceneBuilder.WingsBatch2.cs must exist as partial builder file");
        string builderSrc = File.ReadAllText(builderPath);
        string expansionBuilderSrc = File.ReadAllText(expansionBuilderPath);
        string wingsBatch1Src = File.ReadAllText(wingsBatch1BuilderPath);
        string wingsBatch2Src = File.ReadAllText(wingsBatch2BuilderPath);
        string buildWinSrc = File.ReadAllText(buildWinPath);
        string mapManagerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Map", "MapManager.cs"));
        string mapItemSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Menu", "MapPrefabItemUI.cs"));
        string loadingSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Manager", "LoadingManager.cs"));
        string evadeModeSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeMode.cs"));
        string linkXml = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "link.xml"));

        Assert(builderSrc.Contains("MenuItem(\"Tools/Evade/Build Mega Mall Scene\")")
            && builderSrc.Contains("public static void BuildAndBakeScene()")
            && builderSrc.Contains("LayerGround = 3")
            && builderSrc.Contains("LayerGrapple = 10")
            && builderSrc.Contains("NavMeshBuilder.BuildNavMesh()")
            && builderSrc.Contains("manualTileSize")
            && builderSrc.Contains("tileSize")
            && builderSrc.Contains("EvadeMallLayout.LayoutVersion")
            && builderSrc.Contains("BuildCoreOuterWallsWithPassages")
            && builderSrc.Contains("BuildExpansionStructure")
            && builderSrc.Contains("BuildWingsBatch1Zones")
            && builderSrc.Contains("BuildWingsBatch1Signage")
            && builderSrc.Contains("BuildWingsBatch2Zones")
            && builderSrc.Contains("BuildExpansionGrapplePods")
            && builderSrc.Contains("BuildWingsBatch2Signage")
            && builderSrc.Contains("BuildExpansionLighting")
            && builderSrc.Contains("BuildExpansionSpawnPoints")
            && builderSrc.Contains("CombineVisualMeshesByMaterial")
            && builderSrc.Contains("BuildZoneSignage")
            && builderSrc.Contains("EvadeChaserSpawnPoints")
            && builderSrc.Contains("Assets/Prefab/Canvas.prefab")
            && builderSrc.Contains("Assets/Prefab/UI/Box.prefab")
            && builderSrc.Contains("Assets/Settings/SampleSceneProfile.asset")
            && builderSrc.Contains("EnsureSceneRegisteredInBuildSettings"),
            "EvadeMallSceneBuilder must build complete 400x300 3-floor scene systems, tiled NavMesh bake, LayoutVersion invalidation, and expansion hooks");
        Assert(expansionBuilderSrc.Contains("public static partial class EvadeMallSceneBuilder")
            && expansionBuilderSrc.Contains("SubtractCutouts")
            && expansionBuilderSrc.Contains("BuildExpansionUpperFloors")
            && expansionBuilderSrc.Contains("BuildExpansionCeilingsAndRoof")
            && expansionBuilderSrc.Contains("BuildExpansionZoneBoundaryWalls")
            && expansionBuilderSrc.Contains("BuildExpansionRamps"),
            "EvadeMallSceneBuilder.Expansion.cs must implement modular expansion floor, ceiling, wall, and ramp helpers");
        Assert(wingsBatch1Src.Contains("BuildEastAnchorStoreZone")
            && wingsBatch1Src.Contains("BuildSupermarketZone")
            && wingsBatch1Src.Contains("BuildNordicWarehouseZone")
            && wingsBatch1Src.Contains("BuildAutoCenterZone")
            && wingsBatch1Src.Contains("BuildBowlingAlleyZone")
            && wingsBatch1Src.Contains("CreateInvisibleBlocker"),
            "EvadeMallSceneBuilder.WingsBatch1.cs must dress all 5 Batch-1 zones with anti-stand clips on tall props");
        Assert(wingsBatch2Src.Contains("BuildRingConcourseWing")
            && wingsBatch2Src.Contains("BuildWestCourtZone")
            && wingsBatch2Src.Contains("BuildEastCourtZone")
            && wingsBatch2Src.Contains("BuildKidsPlayZone")
            && wingsBatch2Src.Contains("BuildBotanicalPlazaZone")
            && wingsBatch2Src.Contains("BuildSouthLoadingHubZone")
            && wingsBatch2Src.Contains("CreateInvisibleBlocker"),
            "EvadeMallSceneBuilder.WingsBatch2.cs must dress all 9 Batch-2 zones with shared ring helper, play ramps, grapple pods, and anti-stand clips");
        Assert(buildWinSrc.Contains("EvadeClassicMallSceneBuilder.EnsureSceneBuiltAndRegistered")
            && buildWinSrc.Contains("EvadeMallSceneBuilder.EnsureSceneBuiltAndRegistered"),
            "BuildLocalWindows.Build must automatically build & register both EvadeMall and EvadeMegaMall");
        Assert(mapManagerSrc.Contains("EvadeMapCatalog.EnsureEvadeMallRegistered"),
            "MapManager.Awake must register both EvadeMall and EvadeMegaMall at runtime when scenes are in build");
        Assert(mapItemSrc.Contains("EvadeMapCatalog.HasCustomDisplayName")
            && loadingSrc.Contains("EvadeMapCatalog.HasCustomDisplayName")
            && evadeModeSrc.Contains("EvadeChaserSpawnPoints.Instance")
            && evadeModeSrc.Contains("EvadeMapCatalog.GetDisplayName")
            && linkXml.Contains("Evade.EvadeChaserSpawnPoints"),
            "UI/Loading/EvadeMode/link.xml must display custom mall names and honor dedicated EvadeChaserSpawnPoints");

        // C# 9 Editor parse check on both mall builders and BuildLocalWindows.cs
        string classicBuilderPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeClassicMallSceneBuilder.cs");
        var editorParseOpts = new CSharpParseOptions(
            LanguageVersion.CSharp9,
            preprocessorSymbols: new[] { "UNITY_EDITOR", "UNITY_2021_3_OR_NEWER" });
        foreach (string editorFile in new[] { classicBuilderPath, builderPath, expansionBuilderPath, wingsBatch1BuilderPath, wingsBatch2BuilderPath, buildWinPath })
        {
            SyntaxTree tree = CSharpSyntaxTree.ParseText(File.ReadAllText(editorFile), editorParseOpts, editorFile);
            Diagnostic[] errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            Assert(errors.Length == 0, $"UNITY_EDITOR C# 9 parse errors in {editorFile}: {string.Join("; ", errors.Select(e => e.ToString()))}");
        }

        VerifyClassicEvadeMallSpecificationAndBuilder(repoRoot);
    }

    private static void VerifyClassicEvadeMallSpecificationAndBuilder(DirectoryInfo repoRoot)
    {
        // Distinct identity and non-overlapping asset paths vs Mega Mall
        Assert(EvadeClassicMallLayout.SceneName == "EvadeMall"
            && EvadeClassicMallLayout.DisplayName == "Abandoned Mall"
            && EvadeClassicMallLayout.SceneAssetPath == "Assets/Scenes/EvadeMall.unity"
            && EvadeClassicMallLayout.NavMeshAssetPath == "Assets/Scenes/EvadeMall/NavMesh.asset"
            && EvadeClassicMallLayout.MaterialsFolderPath == "Assets/Materials/EvadeMall",
            "Classic Abandoned Mall must preserve exact 402c10b scene name, display name, and asset paths");
        Assert(EvadeMallLayout.SceneName == "EvadeMegaMall"
            && EvadeMallLayout.DisplayName == "Mega Mall"
            && EvadeMallLayout.SceneAssetPath == "Assets/Scenes/EvadeMegaMall.unity"
            && EvadeMallLayout.NavMeshAssetPath == "Assets/Scenes/EvadeMegaMall/NavMesh.asset"
            && EvadeMallLayout.MaterialsFolderPath == "Assets/Materials/EvadeMegaMall",
            "Mega Mall must use distinct scene name, display name, and asset folders that cannot clobber Abandoned Mall");

        // Exact 402c10b footprint, ceiling clearance, and NavMesh bake dimensions (108m x 88m, 2 floors)
        Assert(Math.Abs(EvadeClassicMallLayout.TotalWidthX - 108f) < 0.01f
            && Math.Abs(EvadeClassicMallLayout.TotalDepthZ - 88f) < 0.01f,
            $"Classic Abandoned Mall must be 108m x 88m, got {EvadeClassicMallLayout.TotalWidthX}x{EvadeClassicMallLayout.TotalDepthZ}");
        Assert(EvadeClassicMallLayout.UpperFloorY - EvadeClassicMallLayout.GroundFloorY >= 6.5f
            && EvadeClassicMallLayout.AtriumCeilingY >= 15f
            && EvadeClassicMallLayout.ServiceCorridorWidth >= EvadeClassicMallLayout.MinWalkableClearance
            && EvadeClassicMallLayout.MezzanineWalkwayWidth >= EvadeClassicMallLayout.MinWalkableClearance,
            "Classic EvadeMall floor/corridor clearances must comfortably fit 4.5m nextbots");

        // Ceiling guards on Classic Abandoned Mall (16m atrium / 14m perimeter)
        Assert(Math.Abs(EvadeClassicMallLayout.GetInteriorCeilingY(0f, 0f) - EvadeClassicMallLayout.AtriumCeilingY) < 0.001f,
            "classic atrium center must have 16m vaulted ceiling");
        Assert(Math.Abs(EvadeClassicMallLayout.GetInteriorCeilingY(40f, 15f) - EvadeClassicMallLayout.PerimeterCeilingY) < 0.001f,
            "classic perimeter wing must have 14m ceiling");
        float clampedClassicY = EvadeChaserBrain.ClampToInteriorCeiling(15.0f, EvadeClassicMallLayout.GetMaxChaserPivotY(40f, 15f), out bool hitClassicCeil);
        Assert(hitClassicCeil && clampedClassicY < EvadeClassicMallLayout.PerimeterCeilingY,
            "classic mall ceiling clamp must keep chasers strictly below the 14m perimeter roof");

        // All 4 escalator ramps connect ground <-> upper mezzanine with width >= 6m and gentle slope <= 28 deg
        Assert(EvadeClassicMallLayout.EscalatorRamps.Length == 4, "Classic EvadeMall must have 4 escalator ramps");
        foreach (EvadeClassicMallRampDef ramp in EvadeClassicMallLayout.EscalatorRamps)
        {
            Assert(ramp.WidthZ >= EvadeClassicMallLayout.MinWalkableClearance,
                $"classic escalator ramp {ramp.Name} width {ramp.WidthZ}m must be >= {EvadeClassicMallLayout.MinWalkableClearance}m");
            Assert(ramp.SlopeDegrees > 10f && ramp.SlopeDegrees <= EvadeClassicMallLayout.MaxRampSlopeDegrees,
                $"classic escalator ramp {ramp.Name} slope {ramp.SlopeDegrees:F1} deg must be <= {EvadeClassicMallLayout.MaxRampSlopeDegrees} deg");
            Assert(Math.Abs(ramp.BottomY - EvadeClassicMallLayout.GroundFloorY) < 0.01f
                && Math.Abs(ramp.TopY - EvadeClassicMallLayout.UpperFloorY) < 0.01f,
                $"classic escalator ramp {ramp.Name} must join GroundFloorY and UpperFloorY");
        }

        // Food-court planter islands are strictly inside the atrium and spaced >= 8m edge-to-edge
        Assert(EvadeClassicMallLayout.FoodCourtIslands.Length == 4, "Classic EvadeMall must have 4 food-court planter islands");
        float minIslandGap = EvadeClassicMallLayout.GetMinEdgeGapBetweenFoodCourtIslands();
        Assert(minIslandGap >= 8.0f, $"classic food-court islands must be spaced >= 8.0m apart, got {minIslandGap:F2}m");
        foreach (EvadeClassicMallRect island in EvadeClassicMallLayout.FoodCourtIslands)
        {
            Assert(EvadeClassicMallLayout.AtriumOpening.ContainsPoint(island.MinX, island.MinZ, margin: 2f)
                && EvadeClassicMallLayout.AtriumOpening.ContainsPoint(island.MaxX, island.MaxZ, margin: 2f),
                "every classic food-court island must sit well inside the central atrium");
        }

        // All 8 storefronts (4 Ground, 4 Upper) have >= 2 exits (all 3 exits >= 6.5m) => zero dead ends
        Assert(EvadeClassicMallLayout.Storefronts.Length == 8, "Classic EvadeMall must have 8 storefronts across 2 floors");
        Assert(EvadeClassicMallLayout.Storefronts.Count(s => s.FloorIndex == 0) == 4
            && EvadeClassicMallLayout.Storefronts.Count(s => s.FloorIndex == 1) == 4,
            "Classic EvadeMall must have 4 ground-floor and 4 upper-floor storefronts");
        foreach (EvadeClassicMallStorefrontDef store in EvadeClassicMallLayout.Storefronts)
        {
            Assert(store.ExitCount >= 2, $"classic storefront {store.Name} must have >= 2 exits (zero dead ends)");
            Assert(store.FrontDoorWidth >= EvadeClassicMallLayout.MinWalkableClearance
                && store.RearDoorWidth >= EvadeClassicMallLayout.MinWalkableClearance
                && store.SideDoorWidth >= EvadeClassicMallLayout.MinWalkableClearance,
                $"classic storefront {store.Name} doorways must all be >= {EvadeClassicMallLayout.MinWalkableClearance}m wide");
            Assert(EvadeClassicMallLayout.Footprint.ContainsPoint(store.Bounds.MinX, store.Bounds.MinZ, margin: EvadeClassicMallLayout.ServiceCorridorWidth - 0.1f)
                && EvadeClassicMallLayout.Footprint.ContainsPoint(store.Bounds.MaxX, store.Bounds.MaxZ, margin: EvadeClassicMallLayout.ServiceCorridorWidth - 0.1f),
                $"classic storefront {store.Name} must leave full {EvadeClassicMallLayout.ServiceCorridorWidth}m service corridor ring around perimeter");
        }

        // All 16 player spawns and 14 chaser spawns lie on valid walkable floors inside the sealed building
        Assert(EvadeClassicMallLayout.PlayerSpawns.Length == 16, "Classic EvadeMall must define 16 player spawns");
        Assert(EvadeClassicMallLayout.PlayerSpawns.Count(s => s.FloorIndex == 0) == 8
            && EvadeClassicMallLayout.PlayerSpawns.Count(s => s.FloorIndex == 1) == 8,
            "Classic EvadeMall player spawns must split 8 ground / 8 upper");
        foreach (EvadeClassicMallSpawnDef sp in EvadeClassicMallLayout.PlayerSpawns)
        {
            Assert(EvadeClassicMallLayout.IsPointOnWalkableFloor(sp.X, sp.Z, sp.FloorIndex),
                $"classic player spawn {sp.Name} ({sp.X}, {sp.Y}, {sp.Z}) is not on walkable floor {sp.FloorIndex}");
        }

        Assert(EvadeClassicMallLayout.ChaserSpawns.Length == 14, "Classic EvadeMall must define 14 dedicated chaser spawns");
        Assert(EvadeClassicMallLayout.ChaserSpawns.Count(s => s.FloorIndex == 0) == 7
            && EvadeClassicMallLayout.ChaserSpawns.Count(s => s.FloorIndex == 1) == 7,
            "Classic EvadeMall chaser spawns must split 7 ground / 7 upper");
        foreach (EvadeClassicMallSpawnDef sp in EvadeClassicMallLayout.ChaserSpawns)
        {
            Assert(EvadeClassicMallLayout.IsPointOnWalkableFloor(sp.X, sp.Z, sp.FloorIndex),
                $"classic chaser spawn {sp.Name} ({sp.X}, {sp.Y}, {sp.Z}) is not on walkable floor {sp.FloorIndex}");
        }

        // All 12 overhead grapple pods hang strictly inside the central atrium below the skylight ceiling
        Assert(EvadeClassicMallLayout.GrapplePods.Length == 12, "Classic EvadeMall must define 12 overhead grapple anchor pods");
        foreach (var pod in EvadeClassicMallLayout.GrapplePods)
        {
            Assert(EvadeClassicMallLayout.AtriumOpening.ContainsPoint(pod.X, pod.Z, margin: 4f)
                && pod.Y > EvadeClassicMallLayout.UpperFloorY + 3f && pod.Y < EvadeClassicMallLayout.AtriumCeilingY - 2f,
                $"classic grapple pod ({pod.X}, {pod.Y}, {pod.Z}) must hang cleanly inside the central atrium");
        }

        // Stale-scene detection: massive v13 scene saved at Assets/Scenes/EvadeMall.unity MUST trigger classic rebuild
        Assert(!EvadeClassicMallLayout.IsSceneVersionCurrent("m_Name: EvadeMall_LayoutVersion_13\n"),
            "Classic version check must reject stale massive v13 scene saved at Assets/Scenes/EvadeMall.unity");
        Assert(!EvadeClassicMallLayout.IsSceneVersionCurrent($"m_Name: {EvadeMallLayout.GetLayoutVersionMarker()}\n"),
            "Classic version check must reject Mega Mall marker");
        Assert(!EvadeClassicMallLayout.IsSceneVersionCurrent("m_Name: Map\n"),
            "Classic version check must reject unversioned scene YAML");
        Assert(!EvadeClassicMallLayout.IsSceneVersionCurrent($"m_Name: {EvadeClassicMallLayout.GetLayoutVersionMarker()}0\n"),
            "Classic version check must reject trailing-digit prefix collision");
        Assert(EvadeClassicMallLayout.IsSceneVersionCurrent($"m_Name: {EvadeClassicMallLayout.GetLayoutVersionMarker()}\n"),
            "Classic version check must accept matching EvadeClassicMall_LayoutVersion_1 marker");

        // Classic builder & consumer wiring audit
        string classicBuilderSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeClassicMallSceneBuilder.cs"));
        string chaserServerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeChaserServer.cs"));
        string mapCatalogSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeMapCatalog.cs"));
        Assert(classicBuilderSrc.Contains("public static class EvadeClassicMallSceneBuilder")
            && classicBuilderSrc.Contains("EvadeClassicMallLayout.GetLayoutVersionMarker()")
            && classicBuilderSrc.Contains("EvadeClassicMallLayout.IsSceneVersionCurrent(")
            && classicBuilderSrc.Contains("AssetDatabase.DeleteAsset(EvadeClassicMallLayout.MaterialsFolderPath)")
            && classicBuilderSrc.Contains("EnsureSceneRegisteredInBuildSettings(EvadeClassicMallLayout.SceneAssetPath)"),
            "EvadeClassicMallSceneBuilder must stamp version marker, clean stale materials, detect stale scenes, and register EvadeMall");
        Assert(chaserServerSrc.Contains("EvadeClassicMallLayout.GetMaxChaserPivotY")
            && chaserServerSrc.Contains("EvadeMallLayout.GetMaxChaserPivotY")
            && chaserServerSrc.Contains("EvadeClassicMallLayout.GetInteriorCeilingY")
            && chaserServerSrc.Contains("EvadeMallLayout.GetInteriorCeilingY"),
            "EvadeChaserServer must dispatch ceiling clamps to both EvadeClassicMallLayout and EvadeMallLayout");
        Assert(mapCatalogSrc.Contains("RegisterRuntimeMapIfLoadable(maps, nameToMap, AbandonedMallMapName")
            && mapCatalogSrc.Contains("RegisterRuntimeMapIfLoadable(maps, nameToMap, MegaMallMapName"),
            "EvadeMapCatalog.EnsureEvadeMallRegistered must register both EvadeMall and EvadeMegaMall");
    }

    private static void VerifyEvadeMallExpansionStructure()
    {
        // 14 expansion zones must exactly partition the 81,984 m^2 outer ring around the 216x176 core with zero gaps/overlaps
        Assert(EvadeMallLayout.ExpansionZones.Length == 14,
            $"expected 14 expansion zones, got {EvadeMallLayout.ExpansionZones.Length}");

        float expansionAreaSum = 0f;
        for (int i = 0; i < EvadeMallLayout.ExpansionZones.Length; i++)
        {
            EvadeMallZoneDef z = EvadeMallLayout.ExpansionZones[i];
            Assert(z.FloorCount == 3 && z.CeilingY >= EvadeMallLayout.ExpansionCeilingY,
                $"expansion zone {z.Name} must span 3 floors with ceiling >= {EvadeMallLayout.ExpansionCeilingY}m");
            Assert(EvadeMallLayout.Footprint.ContainsPoint(z.Bounds.CenterX, z.Bounds.CenterZ, margin: 0f)
                && !z.Bounds.Overlaps(EvadeMallLayout.CoreFootprint, padding: -0.01f),
                $"expansion zone {z.Name} must lie strictly inside 400x300 footprint and outside 216x176 core");
            Assert(EvadeMallLayout.GetZoneAt(z.Bounds.CenterX, z.Bounds.CenterZ) == z.Id,
                $"GetZoneAt({z.Bounds.CenterX}, {z.Bounds.CenterZ}) must return {z.Id}");
            expansionAreaSum += z.Bounds.Area;

            for (int j = i + 1; j < EvadeMallLayout.ExpansionZones.Length; j++)
            {
                Assert(!z.Bounds.Overlaps(EvadeMallLayout.ExpansionZones[j].Bounds, padding: -0.01f),
                    $"expansion zones {z.Name} and {EvadeMallLayout.ExpansionZones[j].Name} must not overlap");
            }
        }

        float expectedExpansionArea = EvadeMallLayout.Footprint.Area - EvadeMallLayout.CoreFootprint.Area;
        Assert(Math.Abs(expansionAreaSum - expectedExpansionArea) < 1.0f,
            $"expansion zones area sum ({expansionAreaSum}) must exactly equal outer ring area ({expectedExpansionArea})");

        // All 3 floors reachable and every expansion zone has >= 2 wide (>= 6m) openings on every floor
        Assert(EvadeMallLayout.AreAllZonesReachableOnFloor(2, out List<EvadeMallZoneId> unreachL3),
            $"third floor zones unreachable from NorthRingConcourse: {string.Join(", ", unreachL3)}");
        foreach (EvadeMallZoneDef z in EvadeMallLayout.ExpansionZones)
        {
            for (int f = 0; f <= 2; f++)
            {
                int exits = EvadeMallLayout.CountZoneExits(z.Id, f);
                Assert(exits >= 2, $"expansion zone {z.Name} must have >= 2 exits on floor {f}, got {exits}");
            }
        }

        foreach (EvadeMallPortalDef portal in EvadeMallLayout.ExpansionPortals)
        {
            Assert(portal.Width >= 6.0f && portal.Height >= EvadeMallLayout.MinDoorwayHeight,
                $"expansion portal {portal.Name} ({portal.Width}x{portal.Height}m) must be >= 6m wide");
        }

        // 20 wide ramps (<= 25 deg, >= 6m wide) connecting all 3 floors (0->1 and 1->2)
        int ramps0to1 = 0;
        int ramps1to2 = 0;
        foreach (EvadeMallRampDef ramp in EvadeMallLayout.ExpansionRamps)
        {
            Assert(ramp.Width >= 6.0f, $"expansion ramp {ramp.Name} width {ramp.Width}m must be >= 6.0m");
            Assert(ramp.SlopeDegrees > 5f && ramp.SlopeDegrees <= EvadeMallLayout.MaxRampSlopeDegrees,
                $"expansion ramp {ramp.Name} slope {ramp.SlopeDegrees:F2} deg must be <= {EvadeMallLayout.MaxRampSlopeDegrees} deg");
            Assert(!EvadeMallLayout.CoreFootprint.ContainsPoint(ramp.StartX, ramp.StartZ, margin: 0f)
                && !EvadeMallLayout.CoreFootprint.ContainsPoint(ramp.EndX, ramp.EndZ, margin: 0f),
                $"expansion ramp {ramp.Name} must lie in the expansion ring");
            float topCeil = EvadeMallLayout.GetInteriorCeilingY(ramp.EndX, ramp.EndZ);
            Assert(topCeil - Math.Max(ramp.BottomY, ramp.TopY) >= 6.0f,
                $"expansion ramp {ramp.Name} top must have >= 6.0m headroom below ceiling {topCeil}m");

            if (Math.Abs(ramp.TopY - EvadeMallLayout.UpperFloorY) < 0.1f)
            {
                ramps0to1++;
            }
            else if (Math.Abs(ramp.TopY - EvadeMallLayout.ThirdFloorY) < 0.1f)
            {
                ramps1to2++;
            }
        }

        Assert(ramps0to1 >= 8 && ramps1to2 >= 8,
            $"expansion must connect all 3 floors in multiple places (got 0->1: {ramps0to1}, 1->2: {ramps1to2})");

        // Exact cutout subtraction for L2 and L3 slabs produces non-overlapping pieces matching walkable area
        for (int f = 1; f <= 2; f++)
        {
            EvadeMallRect[] cutouts = EvadeMallLayout.GetExpansionFloorCutouts(f);
            float cutoutAreaSum = cutouts.Sum(c => c.Area);
            float slabAreaSum = 0f;
            foreach (EvadeMallZoneDef z in EvadeMallLayout.ExpansionZones)
            {
                List<EvadeMallRect> pieces = EvadeMallLayout.SubtractCutouts(z.Bounds, cutouts);
                for (int i = 0; i < pieces.Count; i++)
                {
                    slabAreaSum += pieces[i].Area;
                    for (int j = i + 1; j < pieces.Count; j++)
                    {
                        Assert(!pieces[i].Overlaps(pieces[j], padding: -0.01f),
                            $"floor {f} slab pieces in {z.Name} must not overlap");
                    }
                }
            }

            Assert(Math.Abs((slabAreaSum + cutoutAreaSum) - expectedExpansionArea) < 2.0f,
                $"floor {f} expansion slab area ({slabAreaSum}) + cutout area ({cutoutAreaSum}) must equal outer ring area ({expectedExpansionArea})");
        }

        // Temporary expansion player & chaser spawns span all 3 floors on valid walkable slabs
        Assert(EvadeMallLayout.ExpansionPlayerSpawns.Length >= 9 && EvadeMallLayout.ExpansionChaserSpawns.Length >= 6,
            "expansion must provide temporary player and chaser spawns across new wings");
        HashSet<int> playerFloors = new HashSet<int>();
        HashSet<int> chaserFloors = new HashSet<int>();
        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ExpansionPlayerSpawns)
        {
            Assert(EvadeMallLayout.IsPointOnWalkableFloor(sp.X, sp.Z, sp.FloorIndex),
                $"expansion player spawn {sp.Name} must sit on walkable floor {sp.FloorIndex}");
            Assert(EvadeMallLayout.GetZoneAt(sp.X, sp.Z) == sp.ZoneId,
                $"expansion player spawn {sp.Name} must lie inside declared zone {sp.ZoneId}");
            Assert(sp.Y < EvadeMallLayout.GetInteriorCeilingY(sp.X, sp.Z) - 2.0f,
                $"expansion player spawn {sp.Name} must sit below ceiling");
            playerFloors.Add(sp.FloorIndex);
        }

        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ExpansionChaserSpawns)
        {
            Assert(EvadeMallLayout.IsPointOnWalkableFloor(sp.X, sp.Z, sp.FloorIndex),
                $"expansion chaser spawn {sp.Name} must sit on walkable floor {sp.FloorIndex}");
            Assert(EvadeMallLayout.GetZoneAt(sp.X, sp.Z) == sp.ZoneId,
                $"expansion chaser spawn {sp.Name} must lie inside declared zone {sp.ZoneId}");
            Assert(sp.Y < EvadeMallLayout.GetMaxChaserPivotY(sp.X, sp.Z),
                $"expansion chaser spawn {sp.Name} must sit below GetMaxChaserPivotY");
            chaserFloors.Add(sp.FloorIndex);
        }

        Assert(playerFloors.Count == 3 && chaserFloors.Count == 3,
            "expansion player and chaser spawns must cover all 3 floors (0, 1, 2)");

        // Batch-1 zone dressing checks: aisles >= 4m, clear of ramps/portals/spawns, signage for all 5 zones
        Assert(EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.EastAnchorDisplayIslands) >= 4.0f,
            "EastAnchorStore display rows must keep >= 4.0m aisles");
        Assert(EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.SupermarketGondolas) >= 4.0f
            && EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.SupermarketCheckoutLanes) >= 4.0f,
            "Supermarket gondolas and checkout lanes must keep >= 4.0m aisles");
        Assert(EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.NordicWarehouseRacks) >= 4.0f,
            "NordicWarehouse rack rows must keep >= 4.0m drive aisles");
        Assert(EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.AutoCenterLiftBays) >= 4.0f,
            "AutoCenter lift bays must keep >= 4.0m service aisles");
        Assert(EvadeMallLayout.GetMinEdgeGapBetweenRects(EvadeMallLayout.BowlingSeatingAndCounters) >= 4.0f,
            "BowlingAlley seating and counters must keep >= 4.0m aisles");

        EvadeMallRect[] allBatch1Props = EvadeMallLayout.EastAnchorDisplayIslands
            .Concat(EvadeMallLayout.EastAnchorCounters)
            .Concat(EvadeMallLayout.SupermarketGondolas)
            .Concat(EvadeMallLayout.SupermarketCheckoutLanes)
            .Concat(EvadeMallLayout.SupermarketDiningIslands)
            .Concat(EvadeMallLayout.NordicWarehouseRacks)
            .Concat(EvadeMallLayout.AutoCenterLiftBays)
            .Concat(EvadeMallLayout.AutoCenterTireIslands)
            .Concat(EvadeMallLayout.BowlingSeatingAndCounters)
            .ToArray();

        foreach (EvadeMallRect prop in allBatch1Props)
        {
            foreach (EvadeMallRampDef ramp in EvadeMallLayout.ExpansionRamps)
            {
                EvadeMallRect rampRect = EvadeMallLayout.GetRampFootprintRect(ramp);
                Assert(!prop.Overlaps(rampRect, padding: 3.0f),
                    $"Batch-1 prop ({prop.CenterX:F1},{prop.CenterZ:F1}) must keep >= 3.0m clearance around ramp {ramp.Name}");
            }

            foreach (EvadeMallPortalDef portal in EvadeMallLayout.ExpansionPortals)
            {
                if (portal.FloorIndex != 0)
                {
                    continue;
                }

                Assert(!prop.ContainsPoint(portal.CenterX, portal.CenterZ, margin: -3.0f),
                    $"Batch-1 prop ({prop.CenterX:F1},{prop.CenterZ:F1}) must keep >= 3.0m clearance around portal {portal.Name}");
            }
        }

        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ExpansionPlayerSpawns.Concat(EvadeMallLayout.ExpansionChaserSpawns))
        {
            Assert(EvadeMallLayout.IsPointClearOfWingsBatch1Props(sp.X, sp.Z, sp.FloorIndex, margin: 1.5f),
                $"spawn {sp.Name} ({sp.X},{sp.Z}) on floor {sp.FloorIndex} must not overlap any Batch-1 prop");
        }

        HashSet<EvadeMallZoneId> batch1Signed = new HashSet<EvadeMallZoneId>(EvadeMallLayout.WingsBatch1Signs.Select(s => s.ZoneId));
        foreach (EvadeMallZoneId zid in EvadeMallLayout.WingsBatch1ZoneIds)
        {
            Assert(batch1Signed.Contains(zid), $"WingsBatch1Signs must include signage for {zid}");
        }

        // Batch-2 zone dressing checks: play-structure bot-navigable ramps, court grapple pods, clearances & signage
        Assert(EvadeMallLayout.KidsPlayStructureRamps.Length == 6, "KidsPlayZone must define 6 bot-navigable play-structure ramps");
        foreach (EvadeMallRampDef ramp in EvadeMallLayout.KidsPlayStructureRamps)
        {
            Assert(ramp.Width >= 4.5f && ramp.SlopeDegrees <= EvadeMallLayout.MaxRampSlopeDegrees,
                $"KidsPlayZone ramp {ramp.Name} ({ramp.Width}m, {ramp.SlopeDegrees:F2} deg) must be bot-navigable");
        }

        Assert(EvadeMallLayout.ExpansionGrapplePods.Length >= 15, "Expansion vaulted courts must define overhead grapple pods");
        foreach (EvadeMallGrapplePodDef pod in EvadeMallLayout.ExpansionGrapplePods)
        {
            float ceilY = EvadeMallLayout.GetInteriorCeilingY(pod.X, pod.Z);
            Assert(pod.Y > EvadeMallLayout.ThirdFloorY + 3f && pod.Y < ceilY - 2.0f && pod.TrussY < ceilY - 1.0f,
                $"expansion grapple pod {pod.Name} must hang cleanly below vaulted ceiling {ceilY}m");
        }

        EvadeMallRect[] allBatch2Props = EvadeMallLayout.RingConcourseNorthKiosks
            .Concat(EvadeMallLayout.RingConcourseSouthKiosks)
            .Concat(EvadeMallLayout.RingConcourseWestKiosks)
            .Concat(EvadeMallLayout.RingConcourseEastKiosks)
            .Concat(EvadeMallLayout.WestCourtCenterpieces)
            .Concat(EvadeMallLayout.WestCourtGalleryPlanters)
            .Concat(EvadeMallLayout.EastCourtCenterpieces)
            .Concat(EvadeMallLayout.EastCourtGalleryPlanters)
            .Concat(EvadeMallLayout.KidsPlayBalconyBlocks)
            .Concat(EvadeMallLayout.BotanicalGroundGardens)
            .Concat(EvadeMallLayout.BotanicalGalleryPlanters)
            .Concat(EvadeMallLayout.SouthLoadingContainers)
            .Concat(EvadeMallLayout.SouthLoadingPalletIslands)
            .ToArray();

        foreach (EvadeMallRect prop in allBatch2Props)
        {
            foreach (EvadeMallRampDef ramp in EvadeMallLayout.ExpansionRamps)
            {
                EvadeMallRect rampRect = EvadeMallLayout.GetRampFootprintRect(ramp);
                Assert(!prop.Overlaps(rampRect, padding: 3.0f),
                    $"Batch-2 prop ({prop.CenterX:F1},{prop.CenterZ:F1}) must keep >= 3.0m clearance around ramp {ramp.Name}");
            }

            foreach (EvadeMallPortalDef portal in EvadeMallLayout.ExpansionPortals)
            {
                if (portal.FloorIndex != 0)
                {
                    continue;
                }

                Assert(!prop.ContainsPoint(portal.CenterX, portal.CenterZ, margin: -3.0f),
                    $"Batch-2 prop ({prop.CenterX:F1},{prop.CenterZ:F1}) must keep >= 3.0m clearance around portal {portal.Name}");
            }
        }

        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ExpansionPlayerSpawns.Concat(EvadeMallLayout.ExpansionChaserSpawns))
        {
            Assert(EvadeMallLayout.IsPointClearOfWingsBatch2Props(sp.X, sp.Z, sp.FloorIndex, margin: 1.5f),
                $"spawn {sp.Name} ({sp.X},{sp.Z}) on floor {sp.FloorIndex} must not overlap any Batch-2 prop");
        }

        HashSet<EvadeMallZoneId> batch2Signed = new HashSet<EvadeMallZoneId>(EvadeMallLayout.WingsBatch2Signs.Select(s => s.ZoneId));
        foreach (EvadeMallZoneId zid in EvadeMallLayout.WingsBatch2ZoneIds)
        {
            Assert(batch2Signed.Contains(zid), $"WingsBatch2Signs must include signage for {zid}");
        }
    }

    private static void VerifyRgbaPng(string filePath)
    {
        byte[] data = File.ReadAllBytes(filePath);
        Assert(data.Length >= 33, $"PNG too small: {filePath}");
        byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        for (int i = 0; i < sig.Length; i++)
        {
            Assert(data[i] == sig[i], $"invalid PNG signature in {filePath}");
        }

        // IHDR chunk starts at byte 8: length (4), 'IHDR' (4), width (4), height (4), bitDepth (1), colorType (1)
        Assert(data[12] == 'I' && data[13] == 'H' && data[14] == 'D' && data[15] == 'R',
            $"missing IHDR chunk in {filePath}");
        byte bitDepth = data[24];
        byte colorType = data[25];
        Assert(bitDepth == 8 && colorType == 6,
            $"expected 8-bit RGBA PNG (bitDepth=8, colorType=6) in {filePath}, got bitDepth={bitDepth}, colorType={colorType}");
    }

    private static void VerifyMp3File(string filePath)
    {
        byte[] data = File.ReadAllBytes(filePath);
        Assert(data.Length >= 4096, $"MP3 unexpectedly small ({data.Length} bytes): {filePath}");
        bool hasId3 = data[0] == 'I' && data[1] == 'D' && data[2] == '3';
        bool hasMpegSync = data[0] == 0xFF && (data[1] & 0xE0) == 0xE0;
        Assert(hasId3 || hasMpegSync, $"invalid MP3 header in {filePath}");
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

    public static void RunFix1GenerousPickupReviveTests(DirectoryInfo repoRoot)
    {
        // Confirm break > interact always and generous horizontal reach (5.5 interact, 7.0 break, +/-2.5 vertical)
        Assert(Math.Abs(EvadeDownedSystem.InteractRange - 5.5f) < 0.001f,
            $"InteractRange expected 5.5m, got {EvadeDownedSystem.InteractRange}");
        Assert(Math.Abs(EvadeDownedSystem.ReviveHoldBreakRange - 7.0f) < 0.001f,
            $"ReviveHoldBreakRange expected 7.0m, got {EvadeDownedSystem.ReviveHoldBreakRange}");
        Assert(Math.Abs(EvadeDownedSystem.InteractVerticalTolerance - 2.5f) < 0.001f,
            $"InteractVerticalTolerance expected 2.5m, got {EvadeDownedSystem.InteractVerticalTolerance}");
        Assert(EvadeDownedSystem.ReviveHoldBreakRange > EvadeDownedSystem.InteractRange,
            "ReviveHoldBreakRange must always exceed InteractRange");

        var sys = new EvadeDownedSystem();
        sys.EnsurePlayer(1); // actor
        sys.EnsurePlayer(2); // downed target A
        sys.EnsurePlayer(3); // downed target B
        sys.TryDownPlayer(2, out EvadePlayerDownState p2);
        sys.TryDownPlayer(3, out _);

        // 1. 5 m horizontal OK
        var at5m = new[]
        {
            new EvadePlayerPosition(1, 0f, 1.5f, 0f, 1f, 0f),
            new EvadePlayerPosition(2, 5.0f, 1.5f, 0f),
        };
        Assert(sys.TryToggleCarry(1, at5m, out ushort c5, out bool carrying5) && c5 == 2 && carrying5,
            "5.0m horizontal carry must succeed");
        Assert(sys.TryToggleCarry(1, at5m, out _, out bool still5) && !still5, "set down must succeed");
        Assert(sys.SetReviveHold(1, true, at5m, out ushort r5) && r5 == 2,
            "5.0m horizontal revive must succeed");
        sys.SetReviveHold(1, false, at5m);

        // 2. 6 m horizontal rejected
        var at6m = new[]
        {
            new EvadePlayerPosition(1, 0f, 1.5f, 0f, 1f, 0f),
            new EvadePlayerPosition(2, 6.0f, 1.5f, 0f),
        };
        Assert(!sys.TryToggleCarry(1, at6m, out _, out _), "6.0m horizontal carry must be rejected");
        Assert(!sys.SetReviveHold(1, true, at6m, out _), "6.0m horizontal revive must be rejected");

        // 3. 2 m lower OK (even at 5.0m horizontal where 3D distance = 5.39m) and > 2.5m vertical rejected
        var lower2m = new[]
        {
            new EvadePlayerPosition(1, 0f, 2.0f, 0f, 1f, 0f),
            new EvadePlayerPosition(2, 5.0f, 0.0f, 0f),
        };
        Assert(sys.TryToggleCarry(1, lower2m, out ushort cLow, out bool carryingLow) && cLow == 2 && carryingLow,
            "2.0m lower target at 5.0m horizontal must succeed for carry");
        sys.TryToggleCarry(1, lower2m, out _, out _);
        Assert(sys.SetReviveHold(1, true, lower2m, out ushort rLow) && rLow == 2,
            "2.0m lower target at 5.0m horizontal must succeed for revive");

        // Hold revive stays active at 6.5m horizontal & 2.0m vertical (within 7.0m break range)
        var hold65m = new[]
        {
            new EvadePlayerPosition(1, 0f, 2.0f, 0f, 1f, 0f),
            new EvadePlayerPosition(2, 6.5f, 0.0f, 0f),
        };
        var revived = new List<ushort>();
        var changed = new List<ushort>();
        sys.Tick(0.5f, hold65m, revived, changed);
        Assert(p2.ReviveProgress > 0.1f, "revive hold must continue at 6.5m horizontal (within 7.0m break range)");

        // Stepping past 7.0m break range cancels revive
        var break75m = new[]
        {
            new EvadePlayerPosition(1, 0f, 2.0f, 0f, 1f, 0f),
            new EvadePlayerPosition(2, 7.5f, 0.0f, 0f),
        };
        sys.Tick(0.1f, break75m, revived, changed);
        Assert(p2.ReviveProgress == 0f, "revive hold must cancel past 7.0m horizontal break range");

        // Vertical delta > 2.5m rejected even when directly underneath horizontally
        var lower3m = new[]
        {
            new EvadePlayerPosition(1, 0f, 3.0f, 0f, 0f, 1f),
            new EvadePlayerPosition(2, 0.5f, 0.0f, 0f),
        };
        Assert(!sys.TryToggleCarry(1, lower3m, out _, out _), "3.0m vertical delta must be rejected");
        Assert(!sys.SetReviveHold(1, true, lower3m, out _), "3.0m vertical delta revive must be rejected");

        // 4. Look-direction preference with distance as tiebreak
        // Actor at origin looking along +Z: target 2 is closer (2.0m behind at -Z), target 3 is farther (4.5m in front at +Z)
        var lookPreferencePos = new[]
        {
            new EvadePlayerPosition(1, 0f, 1.5f, 0f, 0f, 1f),
            new EvadePlayerPosition(2, 0f, 1.5f, -2.0f),
            new EvadePlayerPosition(3, 0f, 1.5f, 4.5f),
        };
        Assert(EvadeDownedSystem.SelectBestInteractTarget(lookPreferencePos[0], lookPreferencePos) == 3,
            "SelectBestInteractTarget must prefer target in look direction over closer target behind");
        Assert(sys.TryToggleCarry(1, lookPreferencePos, out ushort lookCarried, out bool nowCarrying) && lookCarried == 3 && nowCarrying,
            "carry must pick target aligned with look direction over closer target behind");
        sys.TryToggleCarry(1, lookPreferencePos, out _, out _);
        Assert(sys.SetReviveHold(1, true, lookPreferencePos, out ushort lookRevive) && lookRevive == 3,
            "revive must pick target aligned with look direction over closer target behind");
        sys.SetReviveHold(1, false, lookPreferencePos);

        // Equal look alignment -> closer horizontal distance wins as tiebreak
        var tiebreakPos = new[]
        {
            new EvadePlayerPosition(1, 0f, 1.5f, 0f, 0f, 1f),
            new EvadePlayerPosition(2, 0f, 1.5f, 4.5f),
            new EvadePlayerPosition(3, 0f, 1.5f, 2.0f),
        };
        Assert(EvadeDownedSystem.SelectBestInteractTarget(tiebreakPos[0], tiebreakPos) == 3,
            "when targets tie on look direction, closer horizontal distance must win");

        // 5. Verify HUD prompt in EvadeMode uses EvadeDownedSystem.SelectBestInteractTarget
        string evadeModeSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeMode.cs"));
        Assert(evadeModeSrc.Contains("EvadeDownedSystem.SelectBestInteractTarget("),
            "EvadeMode HUD prompt must use EvadeDownedSystem.SelectBestInteractTarget for exact parity");
    }

    public static void RunFix2CarryViewTests(DirectoryInfo repoRoot)
    {
        // 1. Fireman carry offsets: lowered onto right shoulder well below carrier eye height (+1.17m above capsule center),
        // legs draped in front, torso & head down the back, zero camera clipping
        float totalFeetForward = EvadePlayerPoseMath.CarryShoulderForwardOffset + EvadePlayerPoseMath.CarryDrapedFeetForwardOffset;
        Assert(EvadePlayerPoseMath.CarryShoulderUpOffset <= 0.35f,
            $"CarryShoulderUpOffset must sit lowered on shoulder (<= 0.35m), got {EvadePlayerPoseMath.CarryShoulderUpOffset}");
        Assert(totalFeetForward <= 0.55f && totalFeetForward >= 0.25f,
            $"fireman carry feet forward offset must keep legs in front without blocking camera [0.25..0.55], got {totalFeetForward}");
        Assert(EvadePlayerPoseMath.CarryDrapedPitchDegrees <= -100f && EvadePlayerPoseMath.CarryDrapedPitchDegrees >= -120f,
            $"fireman carry pitch must drape torso down the back [-120..-100], got {EvadePlayerPoseMath.CarryDrapedPitchDegrees}");

        EvadePlayerPoseMath.ComputeFiremanCarryLocalPoints(out EvadeVec3 feet, out EvadeVec3 torso, out EvadeVec3 head);
        Assert(feet.Z > 0.2f && torso.Z < -0.3f && head.Z < torso.Z,
            $"fireman carry must put legs in front (feet.Z={feet.Z:F2}) and torso/head down the back (torso.Z={torso.Z:F2}, head.Z={head.Z:F2})");
        Assert(feet.Y < 0.4f && torso.Y < feet.Y && head.Y < torso.Y,
            $"fireman carry must stay lowered below carrier eye height (+1.17m): feet.Y={feet.Y:F2}, torso.Y={torso.Y:F2}, head.Y={head.Y:F2}");

        // Check distance from carrier first-person eye (0, 1.17, 0) to every anchor point > 0.85m (no camera clipping)
        float eyeY = 1.17f;
        foreach (EvadeVec3 pt in new[] { feet, torso, head })
        {
            float dist = (float)Math.Sqrt(pt.X * pt.X + (pt.Y - eyeY) * (pt.Y - eyeY) + pt.Z * pt.Z);
            Assert(dist >= 0.85f, $"fireman carry point ({pt.X:F2},{pt.Y:F2},{pt.Z:F2}) too close to carrier camera: {dist:F2}m");
        }

        // 2. Visibility flag (ShadowsOnly) for LOCAL carrier vs third-party observer and EVERY release path
        const ushort localCarrierId = 1;
        const ushort carriedId = 2;
        const ushort observerId = 3;

        // Actively carried by local player -> hidden (ShadowsOnly) for local carrier, visible for third-party observer
        Assert(EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, EvadeSurvivalStatus.Downed, localCarrierId,
            roundStopped: false, targetDeadOrSpectating: false, localDeadOrSpectating: false),
            "carried body must be ShadowsOnly for the local carrier");
        Assert(!EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            observerId, carriedId, EvadeSurvivalStatus.Downed, localCarrierId,
            roundStopped: false, targetDeadOrSpectating: false, localDeadOrSpectating: false),
            "third-party observer must still see the carried body in fireman carry");

        // Drive every release path through EvadeDownedSystem + visibility helper:
        var sys = new EvadeDownedSystem();
        sys.EnsurePlayer(localCarrierId);
        sys.EnsurePlayer(carriedId);
        sys.EnsurePlayer(observerId);
        var pos = new[]
        {
            new EvadePlayerPosition(localCarrierId, 0f, 1.5f, 0f),
            new EvadePlayerPosition(carriedId, 1.0f, 1.5f, 0f),
            new EvadePlayerPosition(observerId, 1.5f, 1.5f, 0f),
        };
        sys.TryDownPlayer(carriedId, out EvadePlayerDownState carriedState);
        Assert(sys.TryToggleCarry(localCarrierId, pos, out _, out bool nowCarrying) && nowCarrying, "carry start failed");
        Assert(EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, false, false),
            "visibility flag must be true while local player carries");

        // Release path A: Set-down (Q again)
        Assert(sys.TryToggleCarry(localCarrierId, pos, out _, out bool stillCarrying) && !stillCarrying, "set down failed");
        Assert(!EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, false, false),
            "set-down must restore renderers (flag false)");

        // Release path B: Revive
        Assert(sys.SetReviveHold(localCarrierId, true, pos), "revive start failed");
        sys.Tick(EvadeDownedSystem.ReviveHoldDurationSeconds + 0.1f, pos, new List<ushort>(), new List<ushort>());
        Assert(carriedState.IsStanding && !EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, false, false),
            "revive must restore renderers (flag false)");

        // Release path C: Carrier-downed auto-drop
        sys.Tick(EvadeDownedSystem.PostReviveGraceSeconds + 0.1f, pos, new List<ushort>(), new List<ushort>());
        sys.TryDownPlayer(carriedId, out _); // 2nd down
        Assert(sys.TryToggleCarry(localCarrierId, pos, out _, out bool carry2) && carry2, "re-carry failed");
        Assert(EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, false, false),
            "visibility flag must be true on re-carry");
        Assert(sys.TryDownPlayer(localCarrierId, out _) == EvadeDownOutcome.Downed, "carrier down failed");
        Assert(carriedState.CarriedByPlayerId == 0 && !EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, false, false),
            "carrier-downed drop must restore renderers (flag false)");

        // Release path D: Carried player death / elimination
        Assert(sys.TryToggleCarry(observerId, pos, out _, out bool carry3) && carry3, "observer carry failed");
        Assert(EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            observerId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, false, false),
            "observer carrying locally must hide carried body");
        sys.ForceEliminate(carriedId);
        Assert(!EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            observerId, carriedId, carriedState.Status, carriedState.CarriedByPlayerId, false, targetDeadOrSpectating: true, localDeadOrSpectating: false),
            "carried player death/elimination must restore renderers (flag false)");

        // Release path E: Round end (even if status snapshot still says carried)
        Assert(!EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, EvadeSurvivalStatus.Downed, localCarrierId,
            roundStopped: true, targetDeadOrSpectating: false, localDeadOrSpectating: false),
            "round end must restore renderers (flag false)");

        // Release path F: Local carrier dies/spectates before status packet arrives
        Assert(!EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
            localCarrierId, carriedId, EvadeSurvivalStatus.Downed, localCarrierId,
            roundStopped: false, targetDeadOrSpectating: false, localDeadOrSpectating: true),
            "local carrier death/spectate must restore renderers (flag false)");

        // 3. Source audit: EvadePlayerPoseController sets ShadowCastingMode.ShadowsOnly and restores on RestoreRigBaseline
        string poseCtrlSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadePlayerPoseController.cs"));
        Assert(poseCtrlSrc.Contains("ShadowCastingMode.ShadowsOnly")
            && poseCtrlSrc.Contains("RestoreRigRenderers(")
            && poseCtrlSrc.Contains("ShouldHideCarriedBodyFromLocalCarrier("),
            "EvadePlayerPoseController must apply ShadowCastingMode.ShadowsOnly for local carrier and restore renderers cleanly");
    }

    public static void RunFix3HeadStartAndSpawnSpotTests(DirectoryInfo repoRoot)
    {
        // 1. Constants & 30s head start + survival timer starting AT release
        Assert(Math.Abs(EvadeRoundLogic.ChaserReleaseDelaySeconds - 30f) < 0.001f,
            $"ChaserReleaseDelaySeconds must be 30s, got {EvadeRoundLogic.ChaserReleaseDelaySeconds}");
        Assert(Math.Abs(EvadeRoundLogic.PreferredChaserSpawnMinDistance - 35f) < 0.001f
            && Math.Abs(EvadeRoundLogic.HardChaserSpawnMinDistance - 20f) < 0.001f,
            "spawn distance thresholds must be 35m preferred / 20m hard minimum");
        Assert(Math.Abs(EvadeRoundLogic.ChaserSpawnStaggerSeconds - 0.3f) < 0.001f,
            "stagger interval must be 0.3s");

        var round = new EvadeRoundLogic();
        round.BeginRound(1, EvadeRoundLogic.DefaultSurvivalDurationSeconds, new ushort[] { 1, 2 });
        Assert(!round.ChasersReleased && Math.Abs(round.ReleaseRemainingSeconds - 30f) < 0.001f,
            "round must start with 30s head start before chasers release");

        // At t=15s (mid head start): still unreleased, full 180s survival time untouched
        Assert(!round.Tick(15f), "round must remain active during head start");
        Assert(!round.ChasersReleased && Math.Abs(round.ReleaseRemainingSeconds - 15f) < 0.01f
            && Math.Abs(round.RemainingSeconds - 180f) < 0.01f && Math.Abs(round.ElapsedSeconds) < 0.001f,
            $"survival timer must stay paused at 180s during head start (got remaining={round.RemainingSeconds})");

        // At t=29.9s: still unreleased
        Assert(!round.Tick(14.9f) && !round.ChasersReleased && !round.JustReleasedThisTick,
            "chasers must not release before 30s");

        // Crossing t=30.0s: releases cleanly and survival timer starts AT release
        Assert(!round.Tick(0.1f) && round.ChasersReleased && round.JustReleasedThisTick,
            "chasers must release right at 30s");
        Assert(Math.Abs(round.RemainingSeconds - 180f) < 0.01f,
            $"survival timer must be 180s right at release, got {round.RemainingSeconds}");

        // 90s after release -> 90s remaining; another 90s -> ends at 210s total (30s head start + 180s survival)
        Assert(!round.Tick(90f) && !round.JustReleasedThisTick && Math.Abs(round.RemainingSeconds - 90f) < 0.01f,
            "survival timer must count down normally after release");
        Assert(round.Tick(90f) && round.Ended && round.EndedBySurvivalTimer,
            "round must finish 180s after chaser release");

        // 2. Single spawn spot per round: >= 35m farthest preferred, relax to >= 20m, never < 20m
        var idealCandidates = new[]
        {
            new EvadeSpawnCandidate(0f, 0f, 0f, 8.5f),
            new EvadeSpawnCandidate(25f, 0f, 0f, 28f),
            new EvadeSpawnCandidate(40f, 0f, 0f, 42f),
            new EvadeSpawnCandidate(60f, 0f, 0f, 68f),
        };
        int idxIdeal = EvadeRoundLogic.SelectSingleChaserSpawnIndex(idealCandidates, out bool metPref1, out bool metHard1);
        Assert(idxIdeal == 3 && metPref1 && metHard1,
            $"must pick single farthest candidate >= 35m (index 3 at 68m), got idx={idxIdeal}");

        var relaxedCandidates = new[]
        {
            new EvadeSpawnCandidate(0f, 0f, 0f, 8.5f),
            new EvadeSpawnCandidate(15f, 0f, 0f, 18f),
            new EvadeSpawnCandidate(24f, 0f, 0f, 24f),
            new EvadeSpawnCandidate(31f, 0f, 0f, 31f),
        };
        int idxRelax = EvadeRoundLogic.SelectSingleChaserSpawnIndex(relaxedCandidates, out bool metPref2, out bool metHard2);
        Assert(idxRelax == 3 && !metPref2 && metHard2,
            $"when none >= 35m, must relax to farthest >= 20m (index 3 at 31m), got idx={idxRelax}");

        var tooCloseCandidates = new[]
        {
            new EvadeSpawnCandidate(0f, 0f, 0f, 6f),
            new EvadeSpawnCandidate(12f, 0f, 0f, 14f),
        };
        int idxTooClose = EvadeRoundLogic.SelectSingleChaserSpawnIndex(tooCloseCandidates, out bool metPref3, out bool metHard3);
        Assert(idxTooClose == 1 && !metPref3 && !metHard3,
            "when all anchors < 20m, must flag metHardMinDistance=false so hard floor enforcement runs");

        var clusteredPlayers = new[]
        {
            new EvadePlayerPosition(1, 0f, 0f, 0f),
            new EvadePlayerPosition(2, 6f, 0f, 4f),
            new EvadePlayerPosition(3, -5f, 0f, 3f),
        };
        EvadeRoundLogic.EnforceHardMinDistanceFromPlayers(
            12f, 0f, 0f, clusteredPlayers, EvadeRoundLogic.HardChaserSpawnMinDistance,
            out float safeX, out _, out float safeZ);
        foreach (EvadePlayerPosition p in clusteredPlayers)
        {
            float d = (float)Math.Sqrt((safeX - p.X) * (safeX - p.X) + (safeZ - p.Z) * (safeZ - p.Z));
            Assert(d >= EvadeRoundLogic.HardChaserSpawnMinDistance - 0.01f,
                $"enforced spawn spot must never be within 20m of any player (got {d:F2}m from player {p.PlayerId})");
        }

        // 3. Staggered release (~0.3s) for ALL round bots (including extra/special-round bots) with small offsets
        var sched = new EvadeChaserReleaseScheduler();
        sched.Configure(7, EvadeRoundLogic.ChaserSpawnStaggerSeconds); // e.g. 5 normal + 2 ExtraBots
        Assert(sched.Advance(1.0f, chasersReleased: false) == 0 && sched.SpawnedCount == 0,
            "zero chasers may spawn during the 30s head start");
        Assert(sched.Advance(0.02f, chasersReleased: true) == 1 && sched.SpawnedCount == 1,
            "chaser #0 must spawn immediately on release");
        Assert(sched.Advance(0.20f, chasersReleased: true) == 0 && sched.SpawnedCount == 1,
            "chaser #1 must wait until 0.3s stagger elapses");
        Assert(sched.Advance(0.10f, chasersReleased: true) == 1 && sched.SpawnedCount == 2,
            "chaser #1 must spawn at +0.3s");
        Assert(sched.Advance(0.60f, chasersReleased: true) == 2 && sched.SpawnedCount == 4,
            "chasers #2 and #3 must spawn across next 0.6s");
        Assert(sched.Advance(2.0f, chasersReleased: true) == 3 && !sched.HasPending && sched.SpawnedCount == 7,
            "all remaining chasers (including ExtraBots) must finish releasing cleanly");

        EvadeRoundLogic.ComputeStaggerSpawnOffset(0, out float ox0, out float oz0);
        Assert(ox0 == 0f && oz0 == 0f, "first chaser offset must sit at exact spawn spot");
        for (int i = 1; i <= 8; i++)
        {
            EvadeRoundLogic.ComputeStaggerSpawnOffset(i, out float oxi, out float ozi);
            float r = (float)Math.Sqrt(oxi * oxi + ozi * ozi);
            Assert(r >= 1.0f && r <= 2.5f, $"stagger offset {i} must stay tightly grouped around the single spot (got r={r:F2}m)");
        }

        // 4. Marker visibility during entire head start & 2s fade-out after release + waypoint screen-edge clamp
        Assert(Math.Abs(EvadeRoundLogic.ComputeSpawnMarkerAlpha(true, chasersReleased: false, 0f) - 1f) < 0.001f,
            "spawn marker must stay at full visibility during the head start");
        Assert(Math.Abs(EvadeRoundLogic.ComputeSpawnMarkerAlpha(true, chasersReleased: true, 1.0f) - 0.5f) < 0.01f,
            "spawn marker must be halfway faded 1.0s after release");
        Assert(EvadeRoundLogic.ComputeSpawnMarkerAlpha(true, chasersReleased: true, 2.0f) == 0f,
            "spawn marker must finish fading out 2.0s after release");
        Assert(EvadeRoundLogic.ComputeSpawnMarkerAlpha(false, false, 0f) == 0f,
            "missing spawn spot must return alpha 0");

        EvadeRoundLogic.ClampWaypointViewport(0.5f, 0.5f, 20f, 0.06f, 0.08f, out float cx1, out float cy1, out bool edge1);
        Assert(!edge1 && Math.Abs(cx1 - 0.5f) < 0.001f && Math.Abs(cy1 - 0.5f) < 0.001f,
            "on-screen waypoint must not clamp");
        EvadeRoundLogic.ClampWaypointViewport(1.8f, 0.5f, 20f, 0.06f, 0.08f, out float cx2, out float cy2, out bool edge2);
        Assert(edge2 && Math.Abs(cx2 - 0.94f) < 0.01f && Math.Abs(cy2 - 0.5f) < 0.01f,
            $"off-screen right waypoint must clamp to right edge (got {cx2:F2},{cy2:F2})");
        EvadeRoundLogic.ClampWaypointViewport(0.8f, 0.6f, -10f, 0.06f, 0.08f, out float cx3, out float cy3, out bool edge3);
        Assert(edge3 && (cx3 <= 0.07f || cy3 <= 0.09f),
            $"behind-camera waypoint must reflect and clamp to screen edge (got {cx3:F2},{cy3:F2})");

        // 5. Source audit for EvadeMode & EvadeOverlayUI
        string evadeModeSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeMode.cs"));
        string overlaySrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeOverlayUI.cs"));
        Assert(evadeModeSrc.Contains("EvadeRoundLogic.ChaserReleaseDelaySeconds")
            && evadeModeSrc.Contains("NEXTBOTS RELEASE IN ")
            && evadeModeSrc.Contains("SendChaserSpawnSpotToAll")
            && evadeModeSrc.Contains("SendChaserSpawnSpotToClient")
            && evadeModeSrc.Contains("NavMesh.CalculatePath"),
            "EvadeMode must wire 30s head start, NavMesh path distance spawn selection, banner, and late-join sync");
        Assert(overlaySrc.Contains("SetChaserSpawnWaypoint") && overlaySrc.Contains("NEXTBOTS \\u2022"),
            "EvadeOverlayUI must render screen-clamped NEXTBOTS waypoint");

        // Regression check: never construct NavMeshPath in a field initializer (Unity forbids InitializeNavMeshPath in MonoBehaviour constructors).
        string evadeScriptsDir = Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade");
        foreach (string csFile in Directory.GetFiles(evadeScriptsDir, "*.cs", SearchOption.AllDirectories))
        {
            var rootNode = CSharpSyntaxTree.ParseText(File.ReadAllText(csFile)).GetRoot();
            foreach (var field in rootNode.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.FieldDeclarationSyntax>())
            {
                Assert(!Regex.IsMatch(field.ToString(), @"\bnew\s+(?:UnityEngine\.AI\.)?NavMeshPath\b"),
                    $"NavMeshPath must not be constructed in a field initializer ({Path.GetFileName(csFile)}: {field.ToString().Trim()})");
            }
        }
    }

    public static void RunFix4HitboxVisualLagTests(DirectoryInfo repoRoot)
    {
        const float chaseSpeed = EvadeChaserBrain.BaseChaseSpeed; // 15.8 m/s
        const float broadcastInterval = 0.06f;
        const float clientDt = 1f / 60f;
        const float oldLerpSpeed = 16f;

        // 1. Measure BEFORE steady-state rendered-vs-server gap (old exponential Lerp(dt * 16) on host & 100ms RTT client)
        double avgGapBeforeHost = MeasureLegacyLerpLag(chaseSpeed, broadcastInterval, clientDt, oldLerpSpeed, oneWayLatency: 0f, out float peakBeforeHost);
        double avgGapBefore100Ms = MeasureLegacyLerpLag(chaseSpeed, broadcastInterval, clientDt, oldLerpSpeed, oneWayLatency: 0.05f, out float peakBefore100Ms);
        Assert(avgGapBeforeHost > 0.9f, $"expected legacy host lag > 0.9m, got {avgGapBeforeHost:F3}m");

        // 2. Measure AFTER steady-state rendered-vs-server gap using quantized velocity + EvadeChaserClientPredictor
        double avgGapAfterHost = MeasurePredictedLag(chaseSpeed, broadcastInterval, clientDt, oneWayLatency: 0f, out float peakAfterHost);
        double avgGapAfter100Ms = MeasurePredictedLag(chaseSpeed, broadcastInterval, clientDt, oneWayLatency: 0.05f, out float peakAfter100Ms);
        System.Console.WriteLine(
            $"  [Fix 4] Host lag BEFORE: avg={avgGapBeforeHost:F3}m (peak={peakBeforeHost:F3}m) -> AFTER: avg={avgGapAfterHost:F3}m (peak={peakAfterHost:F3}m); " +
            $"100ms-RTT BEFORE: avg={avgGapBefore100Ms:F3}m -> AFTER: avg={avgGapAfter100Ms:F3}m (peak={peakAfter100Ms:F3}m)");

        Assert(avgGapAfterHost < 0.25 && peakAfterHost < 0.25f,
            $"host steady-state lag must stay well under 0.25m, got avg={avgGapAfterHost:F3}m, peak={peakAfterHost:F3}m");
        Assert(avgGapAfter100Ms < 0.25 && peakAfter100Ms < 0.25f,
            $"100ms-RTT steady-state lag must stay under 0.25m, got avg={avgGapAfter100Ms:F3}m, peak={peakAfter100Ms:F3}m");

        // 3. Quantized velocity & motion flag packing round-trip
        short qvx = EvadeChaserSyncMath.QuantizeVelocityComponent(15.83f);
        short qvy = EvadeChaserSyncMath.QuantizeVelocityComponent(-11.85f);
        Assert(Math.Abs(EvadeChaserSyncMath.DequantizeVelocityComponent(qvx) - 15.83f) <= 0.01f
            && Math.Abs(EvadeChaserSyncMath.DequantizeVelocityComponent(qvy) - (-11.85f)) <= 0.01f,
            "quantized velocity round-trip precision must be <= 0.01 m/s");
        byte packedClimb = EvadeChaserSyncMath.PackStateAndFlags(EvadeChaserState.Chase, isClimbing: true, isDropping: false);
        EvadeChaserSyncMath.UnpackStateAndFlags(packedClimb, out EvadeChaserState uState, out bool uClimb, out bool uDrop);
        Assert(uState == EvadeChaserState.Chase && uClimb && !uDrop, "packed climb flag round-trip failed");
        byte packedDrop = EvadeChaserSyncMath.PackStateAndFlags(EvadeChaserState.Chase, isClimbing: false, isDropping: true);
        EvadeChaserSyncMath.UnpackStateAndFlags(packedDrop, out EvadeChaserState dState, out bool dClimb, out bool dDrop);
        Assert(dState == EvadeChaserState.Chase && !dClimb && dDrop, "packed drop flag round-trip failed");

        // 4. Climb & Drop extrapolation + MaxExtrapolationSeconds (0.15s) clamp during packet loss
        var climbPred = new EvadeChaserClientPredictor();
        climbPred.Reset(0f, 0f, 0f);
        climbPred.ApplySnapshot(0f, 2.0f, 0f, 3.0f, 11.85f, 0f, EvadeChaserState.Chase, isClimbing: true, isDropping: false, oneWayLatencySeconds: 0f);
        climbPred.Step(0.10f, out _, out float climbY, out _);
        Assert(climbY > 2.8f, $"climb extrapolation must rise vertically during snapshot gap, got Y={climbY:F2}");

        var dropPred = new EvadeChaserClientPredictor();
        dropPred.Reset(0f, 10f, 0f);
        dropPred.ApplySnapshot(0f, 10f, 0f, 12f, -2f, 0f, EvadeChaserState.Chase, isClimbing: false, isDropping: true, oneWayLatencySeconds: 0f);
        dropPred.Step(0.10f, out float dropX, out float dropY, out _);
        // Expected ballistic Y at t=0.10s: 10 + (-2)*0.1 - 0.5*28*0.01 = 9.66m
        Assert(dropX > 1.0f && dropY < 9.75f && dropY > 9.5f,
            $"drop extrapolation must follow gravity arc (~9.66m), got ({dropX:F2}, {dropY:F2})");

        // Packet loss clamp: after 1.0s with no snapshots, lead clamps at MaxExtrapolationSeconds (0.15s)
        var clampPred = new EvadeChaserClientPredictor();
        clampPred.Reset(0f, 0f, 0f);
        clampPred.ApplySnapshot(0f, 0f, 0f, chaseSpeed, 0f, 0f, EvadeChaserState.Chase, false, false, 0f);
        clampPred.Step(1.0f, out float clampedX, out _, out _);
        float expectedMaxX = chaseSpeed * EvadeChaserClientPredictor.MaxExtrapolationSeconds;
        Assert(Math.Abs(clampedX - expectedMaxX) < 0.05f,
            $"extrapolation must clamp at {EvadeChaserClientPredictor.MaxExtrapolationSeconds}s ({expectedMaxX:F2}m), got {clampedX:F2}m");

        // 5. Runner-favoring remote contact radius (0.85m remote vs 1.05m host)
        Assert(Math.Abs(EvadeChaserBrain.GetEffectiveContactRadius(isRemoteClient: false) - 1.05f) < 0.001f
            && Math.Abs(EvadeChaserBrain.GetEffectiveContactRadius(isRemoteClient: true) - 0.85f) < 0.001f,
            "effective contact radius must be 1.05m for host and 0.85m for remote clients");
        Assert(EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.95f, 1.50f, 0f, EvadeChaserBrain.GetEffectiveContactRadius(false)),
            "0.95m horizontal contact must hit host (1.05m radius)");
        Assert(!EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.95f, 1.50f, 0f, EvadeChaserBrain.GetEffectiveContactRadius(true)),
            "0.95m horizontal contact must favor remote runner (0.85m radius)");
        Assert(EvadeChaserBrain.IsWithinContactBounds(0f, 0f, 0f, 0.80f, 1.50f, 0f, EvadeChaserBrain.GetEffectiveContactRadius(true)),
            "0.80m horizontal contact must still hit remote client");

        // 6. Console toggle & debug pill source audit
        string consoleSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Console", "DeveloperConsole.cs"));
        string visualSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeChaserVisual.cs"));
        Assert(consoleSrc.Contains("evade_hitbox") && visualSrc.Contains("DrawServerHitboxPill") && visualSrc.Contains("BuildDebugServerPill"),
            "console toggle evade_hitbox and client debug server pill must be wired");
    }

    private static double MeasureLegacyLerpLag(float speed, float broadcastInterval, float clientDt, float lerpSpeed, float oneWayLatency, out float peakGap)
    {
        float snapX = 0f;
        float renderedX = 0f;
        float nextBroadcast = 0f;
        double sumGap = 0.0;
        int samples = 0;
        peakGap = 0f;

        for (float t = 0f; t <= 4.0f; t += clientDt)
        {
            float serverX = speed * t;
            if (t >= nextBroadcast + oneWayLatency)
            {
                float snapTime = Math.Max(0f, nextBroadcast);
                snapX = speed * snapTime;
                nextBroadcast += broadcastInterval;
            }

            renderedX = renderedX + (snapX - renderedX) * Math.Min(1f, clientDt * lerpSpeed);
            if (t >= 1.5f)
            {
                float gap = Math.Abs(serverX - renderedX);
                sumGap += gap;
                samples++;
                if (gap > peakGap) peakGap = gap;
            }
        }

        return sumGap / samples;
    }

    private static double MeasurePredictedLag(float speed, float broadcastInterval, float clientDt, float oneWayLatency, out float peakGap)
    {
        var predictor = new EvadeChaserClientPredictor();
        predictor.Reset(0f, 0f, 0f);
        float nextBroadcast = 0f;
        double sumGap = 0.0;
        int samples = 0;
        peakGap = 0f;

        for (float t = 0f; t <= 4.0f; t += clientDt)
        {
            float serverX = speed * t;
            if (t >= nextBroadcast + oneWayLatency)
            {
                float snapTime = Math.Max(0f, nextBroadcast);
                float snapX = speed * snapTime;
                short qvx = EvadeChaserSyncMath.QuantizeVelocityComponent(speed);
                float dvx = EvadeChaserSyncMath.DequantizeVelocityComponent(qvx);
                predictor.ApplySnapshot(snapX, 0f, 0f, dvx, 0f, 0f, EvadeChaserState.Chase, false, false, oneWayLatency);
                nextBroadcast += broadcastInterval;
            }

            predictor.Step(clientDt, out float renderX, out _, out _);
            if (t >= 1.5f)
            {
                float gap = Math.Abs(serverX - renderX);
                sumGap += gap;
                samples++;
                if (gap > peakGap) peakGap = gap;
            }
        }

        return sumGap / samples;
    }

    public static void RunFix5TrackingNerfTests()
    {
        Assert(Math.Abs(EvadeChaserBrain.SightRange - 40f) < 0.001f,
            $"SightRange must be 40f, got {EvadeChaserBrain.SightRange}");
        Assert(Math.Abs(EvadeChaserBrain.LoseTargetRange - 55f) < 0.001f,
            $"LoseTargetRange must be 55f, got {EvadeChaserBrain.LoseTargetRange}");
        Assert(Math.Abs(EvadeChaserBrain.TargetMemorySeconds - 5f) < 0.001f,
            $"TargetMemorySeconds must be 5f, got {EvadeChaserBrain.TargetMemorySeconds}");
        Assert(Math.Abs(EvadeChaserBrain.CloseSenseRange - 12f) < 0.001f,
            $"CloseSenseRange must remain 12f, got {EvadeChaserBrain.CloseSenseRange}");
        Assert(EvadeChaserBrain.ClimbMaxHorizontalTriggerRange <= EvadeChaserBrain.LoseTargetRange
            && Math.Abs(EvadeChaserBrain.ClimbMaxHorizontalTriggerRange - 55f) < 0.001f,
            $"ClimbMaxHorizontalTriggerRange must be clamped to LoseTargetRange (55f), got {EvadeChaserBrain.ClimbMaxHorizontalTriggerRange}");

        // Behavioral: player at 45m with LOS is beyond new SightRange (40m) -> stays Wander
        var brain = new EvadeChaserBrain();
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(1, 45f, hasLineOfSight: true, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget,
            "visible player at 45m must NOT trigger Chase after SightRange nerf to 40m");

        // Player at 38m with LOS acquires target
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(1, 38f, hasLineOfSight: true, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.TargetPlayerId == 1,
            "visible player at 38m must trigger Chase");

        // Breaking LOS retains chase for 4s (< 5s memory), then drops after 5.1s
        brain.Update(4.0f, new[] { new EvadeChaserCandidate(1, 45f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase, "should still chase at 4.0s (< 5s memory)");
        brain.Update(1.2f, new[] { new EvadeChaserCandidate(1, 45f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget,
            "must drop target after 5s memory expires");

        // Moving beyond LoseTargetRange (55m) drops target immediately even inside memory window
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(2, 30f, hasLineOfSight: true, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.TargetPlayerId == 2, "must acquire target 2");
        brain.Update(0.5f, new[] { new EvadeChaserCandidate(2, 60f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander && !brain.HasTarget,
            "target at 60m (> LoseTargetRange 55m) must be dropped immediately");

        // CloseSenseRange stays 12m (11.5m acquires without LOS; 13m does not)
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(3, 13f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Wander, "blocked player at 13m must not trigger CloseSense");
        brain.Update(0.1f, new[] { new EvadeChaserCandidate(3, 11.5f, hasLineOfSight: false, canBeTargeted: true) }, false, out _);
        Assert(brain.State == EvadeChaserState.Chase && brain.TargetPlayerId == 3,
            "blocked player at 11.5m must still trigger CloseSense");

        // Climb trigger clamped to LoseTargetRange (55m): 58m rejected, 50m allowed
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
                isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
                heightDeltaY: 4.0f, horizontalDistance: 58f,
                navPathBlockedOrPartial: true, isStuckWhileChasing: true, obstacleAhead: true),
            "bots must not climb toward a target beyond LoseTargetRange (58m)");
        Assert(EvadeChaserBrain.ShouldStartClimbOrJump(
                isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
                heightDeltaY: 4.0f, horizontalDistance: 50f,
                navPathBlockedOrPartial: true, isStuckWhileChasing: false, obstacleAhead: true),
            "bots must still climb toward an active target inside LoseTargetRange (50m)");
    }

    public static void RunFix6StuckOnTopDropTests(DirectoryInfo repoRoot)
    {
        // 1. Exact repro (now fixed): bot on raised crate/island (Y = 1.6m), player standing on floor below
        // (floorY = 0.0m, capsule center = 1.50m, crouched = 1.05m), partial NavMesh path -> MUST drop!
        float botY = 1.6f;
        float standingFloorY = EvadeChaserBrain.ResolveTargetFloorY(1.50f, hasGroundHitBelowTarget: true, groundHitY: 0.0f);
        float crouchedFloorY = EvadeChaserBrain.ResolveTargetFloorY(1.05f, hasGroundHitBelowTarget: true, groundHitY: 0.0f);
        float fallbackFloorY = EvadeChaserBrain.ResolveTargetFloorY(1.50f, hasGroundHitBelowTarget: false, groundHitY: 0.0f);
        Assert(Math.Abs(standingFloorY) < 0.001f && Math.Abs(crouchedFloorY) < 0.001f && Math.Abs(fallbackFloorY) < 0.001f,
            $"target floor Y must resolve to ground under player's feet (0.0m), got standing={standingFloorY}, crouched={crouchedFloorY}, fallback={fallbackFloorY}");

        float floorDelta = standingFloorY - botY; // -1.6m
        Assert(EvadeChaserBrain.ShouldStartLedgeDrop(
                isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                heightDeltaY: floorDelta, horizontalDistance: 8f,
                navPathBlockedOrPartial: true, navPathLength: 0f, wallBlockingLedgeEdge: false),
            "bot 1.6m above player's floor with partial path must drop off");

        // 2. Partial/invalid path triggers drop regardless of height delta (e.g. 0.6m low ledge), range (50m > 36m), or directly overhead (0.2m)
        Assert(EvadeChaserBrain.ShouldStartLedgeDrop(
                isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                heightDeltaY: -0.6f, horizontalDistance: 50f,
                navPathBlockedOrPartial: true, navPathLength: 0f, wallBlockingLedgeEdge: false),
            "partial path while above target floor must drop regardless of height delta (-0.6m) or range (50m)");
        Assert(EvadeChaserBrain.ShouldStartLedgeDrop(
                isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                heightDeltaY: -3.0f, horizontalDistance: 0.2f,
                navPathBlockedOrPartial: true, navPathLength: 0f, wallBlockingLedgeEdge: false),
            "bot directly overhead on a balcony/bridge must still drop off when path is partial");

        // Same floor (heightDelta = 0.0m) does NOT drop even on partial path
        Assert(!EvadeChaserBrain.ShouldStartLedgeDrop(
                isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                heightDeltaY: 0.0f, horizontalDistance: 8f,
                navPathBlockedOrPartial: true, navPathLength: 0f, wallBlockingLedgeEdge: false),
            "bot on the same floor must not trigger a ledge drop");

        // 3. Stall toward target (< 1m progress for ~1s while above target's floor) triggers drop even with complete path & >36m range
        var progressTracker = new EvadeChaseProgressTracker();
        progressTracker.Update(targetId: 7, currentHorizontalDist: 44.0f, deltaTime: 0.1f);
        Assert(!progressTracker.IsStalledTowardTarget, "must not be stalled immediately on target acquisition");
        for (int i = 0; i < 10; i++)
        {
            // Bot paces along a balcony edge without closing distance (44.0 -> 43.4m in 1.0s < 1.0m)
            progressTracker.Update(targetId: 7, currentHorizontalDist: 43.4f, deltaTime: 0.1f);
        }

        Assert(progressTracker.IsStalledTowardTarget, "closing < 1m in 1s must mark bot as stalled toward target");
        Assert(EvadeChaserBrain.ShouldStartLedgeDrop(
                isChasing: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                heightDeltaY: -0.8f, horizontalDistance: 43.4f,
                navPathBlockedOrPartial: false, navPathLength: 45f, wallBlockingLedgeEdge: false,
                stalledTowardTarget: progressTracker.IsStalledTowardTarget),
            "stalled bot above target floor must drop regardless of height delta (-0.8m) or range (43.4m)");

        // Closing > 1m clears stall immediately
        progressTracker.Update(targetId: 7, currentHorizontalDist: 41.5f, deltaTime: 0.1f);
        Assert(!progressTracker.IsStalledTowardTarget, "making >= 1m progress toward target must clear stall flag");

        // 4. Wandering bots on isolated raised islands drop to a reachable lower point
        Assert(EvadeChaserBrain.ShouldStartWanderIslandDrop(
                isWandering: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                wanderPathPartialOrInvalid: true, wanderStuckOnIsland: false,
                hasLowerDropPoint: true, currentY: 2.0f, lowerPointY: 0.0f),
            "wandering bot with partial path on raised island must drop to reachable lower point");
        Assert(EvadeChaserBrain.ShouldStartWanderIslandDrop(
                isWandering: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                wanderPathPartialOrInvalid: false, wanderStuckOnIsland: true,
                hasLowerDropPoint: true, currentY: 1.6f, lowerPointY: 0.0f),
            "stuck wandering bot on raised island must drop to reachable lower point");
        Assert(!EvadeChaserBrain.ShouldStartWanderIslandDrop(
                isWandering: true, isAlreadyInVerticalAction: false, verticalCooldownRemaining: 0f,
                wanderPathPartialOrInvalid: true, wanderStuckOnIsland: true,
                hasLowerDropPoint: true, currentY: 0.0f, lowerPointY: 0.0f),
            "wandering bot already on lower floor must not drop");

        // 5. Per-surface hysteresis prevents low-crate climb -> drop -> climb infinite loop
        var hysteresis = new EvadeSurfaceClimbHysteresis();
        hysteresis.RecordDropFromSurface(10f, 1.6f, 5f);
        bool blockedNearCrate = hysteresis.IsReclimbSuppressed(11.2f, 0.0f, 5.5f, targetFloorY: 0.0f);
        Assert(blockedNearCrate, "re-climbing the same crate immediately after dropping while target is on lower floor must be suppressed");
        Assert(!EvadeChaserBrain.ShouldStartClimbOrJump(
                isChasing: true, isAlreadyClimbing: false, climbCooldownRemaining: 0f,
                heightDeltaY: 0.0f, horizontalDistance: 6f,
                navPathBlockedOrPartial: true, isStuckWhileChasing: true, obstacleAhead: true,
                targetIsAirborne: false, ceilingBlocked: false,
                postDropSameSurfaceBlocked: blockedNearCrate),
            "low-crate climb rule must be blocked by per-surface hysteresis after dropping off that crate");

        // If the player genuinely gets ON TOP of the crate (targetFloorY = 1.6m), allow climbing immediately
        Assert(!hysteresis.IsReclimbSuppressed(11.2f, 0.0f, 5.5f, targetFloorY: 1.6f),
            "climbing must be allowed immediately if target actually climbs onto the raised surface");

        // Different obstacle 12m away is not suppressed
        Assert(!hysteresis.IsReclimbSuppressed(22f, 0.0f, 5f, targetFloorY: 0.0f),
            "per-surface cooldown must not suppress climbing a distant unrelated surface");

        // After cooldown expires (4.6s > 4.5s), surface is unlocked again
        hysteresis.Tick(4.6f);
        Assert(!hysteresis.IsReclimbSuppressed(11.2f, 0.0f, 5.5f, targetFloorY: 0.0f),
            "per-surface cooldown must expire cleanly after PostDropSurfaceCooldownSeconds");

        // 6. Server wiring & ceiling guard audit
        string serverSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeChaserServer.cs"));
        Assert(serverSrc.Contains("ResolveTargetFloorY")
            && serverSrc.Contains("TryFindNearestDropEdge")
            && serverSrc.Contains("TryFindWanderLowerDropPoint")
            && serverSrc.Contains("EvadeSurfaceClimbHysteresis")
            && serverSrc.Contains("EvadeChaseProgressTracker")
            && serverSrc.Contains("IsClimbBlockedByCeilingOrRoof")
            && serverSrc.Contains("ClampToInteriorCeiling"),
            "EvadeChaserServer must wire floor-measured drops, edge search, wander island drops, hysteresis, and ceiling guards");
    }

    public static void RunFix7NextbotKillcamTests(DirectoryInfo repoRoot)
    {
        // 1. Ring buffer: ~4s rolling window at 30Hz, wrap-around, ZERO per-frame allocations!
        var ring = new EvadeKillcamRingBuffer();
        var clip = new EvadeKillcamClip();

        // Warm up JIT before measuring per-frame allocations
        for (int w = 0; w < 10; w++)
        {
            int s = ring.BeginFrame(w * 0.04, 0f, 1.5f, 0f, 0f, 1f);
            if (s >= 0) ring.AddChaserToFrame(s, 1, 2, 10f, 0f, 0f, -1f, 0f, 0f);
        }

        ring.Clear();

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        // Record 6 seconds of chase at 60Hz (tests 30Hz throttle AND wrap-around past 4s BufferDurationSeconds)
        const double dt = 1.0 / 60.0;
        for (int i = 0; i <= 360; i++)
        {
            double t = i * dt;
            float victimX = (float)(12.0 + 4.0 * t);
            float killerX = (float)(2.0 + 5.65 * t); // catches victim near t=6.0s (victim=36.0, killer=35.9)
            float otherBotX = -40f;

            int slot = ring.BeginFrame(t, victimX, 1.5f, 0f, 1f, 0f);
            if (slot >= 0)
            {
                ring.AddChaserToFrame(slot, chaserId: 10, variantIndex: 3, killerX, 0f, 0f, 1f, 0f, 0f);
                ring.AddChaserToFrame(slot, chaserId: 11, variantIndex: 5, otherBotX, 0f, 20f, 0f, 0f, 1f);
            }
        }

        // Force final contact frame and extract clip — still zero allocations!
        int finalSlot = ring.BeginFrame(6.01, 36.04f, 1.5f, 0f, 1f, 0f, forceRecord: true);
        ring.AddChaserToFrame(finalSlot, chaserId: 10, variantIndex: 3, 35.95f, 0f, 0f, 1f, 0f, 0f);
        ring.AddChaserToFrame(finalSlot, chaserId: 11, variantIndex: 5, -40f, 0f, 20f, 0f, 0f, 1f);

        bool foundKiller = ring.TrySelectKillerChaser(out ushort killerId, out byte killerVariant);
        bool extracted = ring.ExtractClip(
            killerId,
            killerVariant,
            EvadeKillcamController.DefaultApproachDurationSeconds,
            EvadeKillcamController.DefaultImpactHoldSeconds,
            clip);
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert(allocAfter - allocBefore == 0,
            $"ring buffer record + killer detect + clip extraction must allocate 0 bytes, allocated {allocAfter - allocBefore}");
        Assert(ring.BufferedDuration >= 3.8 && ring.BufferedDuration <= 4.15,
            $"ring buffer must maintain ~4s rolling window after wrap-around, got {ring.BufferedDuration:F2}s");
        Assert(foundKiller && killerId == 10 && killerVariant == 3,
            $"killer selection must pick closest chaser (10, v3) without extra network, got ({killerId}, v{killerVariant})");
        Assert(extracted && clip.IsValid && clip.SampleCount >= 40,
            $"clip extraction must populate valid samples, got count={clip.SampleCount}");
        Assert(clip.TotalDuration >= 2.5f && clip.TotalDuration <= 3.0f,
            $"replay duration must be in 2.5-3.0s window, got {clip.TotalDuration:F2}s");

        // Void fall (all bots far away > 6.5m) -> no killer chaser selected
        var voidRing = new EvadeKillcamRingBuffer();
        int vSlot = voidRing.BeginFrame(1.0, 0f, -20f, 0f, 0f, 1f, forceRecord: true);
        voidRing.AddChaserToFrame(vSlot, 10, 1, 50f, 0f, 50f, 0f, 0f, 1f);
        Assert(!voidRing.TrySelectKillerChaser(out _, out _),
            "void fall far from any chaser must not trigger a false nextbot killcam");

        // 2. Chase camera math: behind & above bot during approach, close on bot's face at contact
        clip.Evaluate(0.5f, out EvadeKillcamClipSample midSample, out float midNorm, out bool midImpact, out _);
        Assert(!midImpact && midNorm > 0.1f && midNorm < 0.9f, "0.5s must be in approach phase");
        EvadeKillcamMath.ComputeChaseCameraPose(midSample, midNorm, midImpact, 0f,
            out float camX, out float camY, out float camZ, out float lookX, out _, out _);
        Assert(camX < midSample.BotX && camY > midSample.BotY + 2.0f && lookX > midSample.BotX,
            $"chase cam must sit behind (camX={camX:F2} < botX={midSample.BotX:F2}) and above (camY={camY:F2}) looking forward (lookX={lookX:F2})");

        clip.Evaluate(clip.ApproachDuration + 0.35f, out EvadeKillcamClipSample hitSample, out _, out bool isImpact, out float impactProg);
        Assert(isImpact && impactProg > 0.3f, "past ApproachDuration must enter impact hold phase");
        EvadeKillcamMath.ComputeChaseCameraPose(hitSample, 1f, isImpact, impactProg,
            out float hitCamX, out float hitCamY, out _, out float hitLookX, out float hitLookY, out _);
        Assert(Math.Abs(hitCamX - hitSample.BotX) < 2.5f && Math.Abs(hitCamY - hitLookY) < 0.2f && Math.Abs(hitLookX - hitSample.BotX) < 0.01f,
            "impact phase camera must tightly frame the bot's giant picture at contact");

        // 3. Nextbot display name formatting
        Assert(EvadeKillcamMath.FormatNextbotDisplayName("01_whistle", 0) == "WHISTLE", "01_whistle -> WHISTLE");
        Assert(EvadeKillcamMath.FormatNextbotDisplayName("06_amogus__02", 5) == "AMOGUS", "06_amogus__02 -> AMOGUS");
        Assert(EvadeKillcamMath.FormatNextbotDisplayName("", 2) == "NEXTBOT #3", "empty name fallback -> NEXTBOT #3");

        // 4. Timer-pause & crawl-input lock during replay, then starts cleanly AFTER replay
        var ctrl = new EvadeKillcamController();
        Assert(ctrl.Enabled, "nextbot killcam must default to ON");
        Assert(ctrl.TryBeginReplay(isEliminationDown: false, totalClipDuration: clip.TotalDuration),
            "1st/2nd down must start killcam replay");
        Assert(ctrl.IsPlaying && ctrl.CrawlInputLocked && ctrl.DownedTimerPaused && ctrl.DownedElapsedSeconds == 0f,
            "replay must pause downed timer and lock crawl input");

        // Advance halfway through replay: timer stays 0, crawl stays locked
        ctrl.Tick(1.4f, isStillDowned: true, isCarriedByTeammate: false, isStandingOrRevived: false, roundStopped: false,
            out bool endedMid, out bool specMid);
        Assert(!endedMid && !specMid && ctrl.IsPlaying && ctrl.CrawlInputLocked && ctrl.DownedElapsedSeconds == 0f,
            "downed timer must remain paused at 0s and crawl locked mid-replay");

        // Finish replay: ends cleanly without spectating (non-final down), unlocks crawl
        ctrl.Tick(1.6f, isStillDowned: true, isCarriedByTeammate: false, isStandingOrRevived: false, roundStopped: false,
            out bool endedDone, out bool specDone);
        Assert(endedDone && !specDone && !ctrl.IsPlaying && !ctrl.CrawlInputLocked && !ctrl.DownedTimerPaused,
            "replay finish on 1st/2nd down must unlock crawl and not spectate");

        // Next downed tick advances downed timer normally AFTER replay
        ctrl.Tick(2.5f, isStillDowned: true, isCarriedByTeammate: false, isStandingOrRevived: false, roundStopped: false,
            out _, out _);
        Assert(Math.Abs(ctrl.DownedElapsedSeconds - 2.5f) < 0.001f,
            $"downed timer must advance cleanly after replay ends, got {ctrl.DownedElapsedSeconds:F2}s");

        // 5. Early cancel: teammate pickup ends replay INSTANTLY
        Assert(ctrl.TryBeginReplay(isEliminationDown: false, totalClipDuration: 2.8f), "2nd down must start replay");
        ctrl.Tick(0.4f, isStillDowned: true, isCarriedByTeammate: true, isStandingOrRevived: false, roundStopped: false,
            out bool cancelledOnPickup, out bool specOnPickup);
        Assert(cancelledOnPickup && !specOnPickup && !ctrl.IsPlaying && !ctrl.CrawlInputLocked,
            "teammate pickup must end killcam replay instantly");

        // 6. 3rd down (elimination): plays full replay, THEN enters spectate
        Assert(ctrl.TryBeginReplay(isEliminationDown: true, totalClipDuration: 2.8f), "3rd down must start final replay");
        ctrl.Tick(1.5f, isStillDowned: false, isCarriedByTeammate: false, isStandingOrRevived: false, roundStopped: false,
            out bool ended3Mid, out bool spec3Mid);
        Assert(!ended3Mid && !spec3Mid && ctrl.IsPlaying,
            "3rd down must keep playing replay even though status is Eliminated (not Downed)");
        ctrl.Tick(1.5f, isStillDowned: false, isCarriedByTeammate: false, isStandingOrRevived: false, roundStopped: false,
            out bool ended3Done, out bool spec3Done);
        Assert(ended3Done && spec3Done && !ctrl.IsPlaying,
            "3rd down replay must signal spectate transition right when replay finishes");

        // 7. Toggle OFF skips replay cleanly and marks PendingSpectateAfterReplay on 3rd down
        ctrl.Enabled = false;
        Assert(!ctrl.TryBeginReplay(isEliminationDown: false, totalClipDuration: 2.8f) && !ctrl.IsPlaying,
            "disabled killcam must skip replay on non-final down");
        Assert(!ctrl.TryBeginReplay(isEliminationDown: true, totalClipDuration: 2.8f) && ctrl.PendingSpectateAfterReplay,
            "disabled killcam on 3rd down must skip replay and allow immediate spectate fallback");

        // 8. Source & asset safety audit (URP-safe SpriteRenderer, no Shader.Find, no Collider, console toggle, EvadeMode wiring)
        string playerSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeKillcamPlayer.cs"));
        string modeSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeMode.cs"));
        string consoleSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Console", "DeveloperConsole.cs"));
        Assert(!playerSrc.Contains("Shader.Find(") && !playerSrc.Contains("Collider"),
            "EvadeKillcamPlayer must use URP-safe SpriteRenderer with zero colliders");
        Assert(playerSrc.Contains("KILLCAM   /   REPLAY") && playerSrc.Contains("KILLCAM   /   IMPACT") && playerSrc.Contains("SetDeath("),
            "EvadeKillcamPlayer must reuse base killcam look & feel and killer label");
        Assert(consoleSrc.Contains("evade_killcam") && modeSrc.Contains("EvadeKillcamPlayer") && modeSrc.Contains("EnterSpectateNowAfterKillcam"),
            "console toggle evade_killcam and EvadeMode killcam lifecycle hooks must be wired");

        // 9. Audio preservation regression check: killcam must suppress live chasers via mute/renderer toggle,
        // never deactivate their GameObjects (which permanently stops native-looping AudioSources on revive).
        string visualSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Scripts", "Evade", "EvadeChaserVisual.cs"));
        Assert(!playerSrc.Contains("visual.gameObject.SetActive(")
            && playerSrc.Contains("SetReplaySuppressed(true)")
            && playerSrc.Contains("SetReplaySuppressed(false)"),
            "EvadeKillcamPlayer must use SetReplaySuppressed instead of deactivating live chaser GameObjects");
        Assert(visualSrc.Contains("public void SetReplaySuppressed(")
            && visualSrc.Contains("_audioSource.mute = _isReplaySuppressed")
            && visualSrc.Contains("_boostAudioSource.mute = _isReplaySuppressed")
            && visualSrc.Contains("!_isReplaySuppressed && effectiveAlpha > 0.01f")
            && visualSrc.Contains("!DrawServerHitboxPill || _isReplaySuppressed")
            && visualSrc.Contains("if (_useNativeAudioLoop)")
            && visualSrc.Contains("PlaySyncedAudioClip(_audioSource.clip)"),
            "EvadeChaserVisual must mute/hide via SetReplaySuppressed and include native-loop synced restart safety net");
    }

    public static void RunMassiveMallMilestone5Tests(DirectoryInfo repoRoot)
    {
        // 1. Total spawns: ~60 player spawns (32 core + 28 expansion) and ~45 chaser spawns (28 core + 17 expansion)
        int totalPlayerSpawns = EvadeMallLayout.PlayerSpawns.Length + EvadeMallLayout.ExpansionPlayerSpawns.Length;
        int totalChaserSpawns = EvadeMallLayout.ChaserSpawns.Length + EvadeMallLayout.ExpansionChaserSpawns.Length;
        Assert(totalPlayerSpawns == 60, $"expected 60 total player spawns, got {totalPlayerSpawns}");
        Assert(totalChaserSpawns == 45, $"expected 45 total chaser spawns, got {totalChaserSpawns}");

        // Every expansion zone (all 14) has at least 1 spawn and all 3 floors are well populated
        var coveredExpZones = new HashSet<EvadeMallZoneId>();
        var playerFloorCounts = new int[3];
        var chaserFloorCounts = new int[3];
        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ExpansionPlayerSpawns)
        {
            coveredExpZones.Add(sp.ZoneId);
            playerFloorCounts[sp.FloorIndex]++;
        }

        foreach (EvadeMallSpawnDef sp in EvadeMallLayout.ExpansionChaserSpawns)
        {
            coveredExpZones.Add(sp.ZoneId);
            chaserFloorCounts[sp.FloorIndex]++;
        }

        Assert(coveredExpZones.Count == 14,
            $"all 14 expansion zones must be covered by spawns, got {coveredExpZones.Count}");
        for (int f = 0; f < 3; f++)
        {
            Assert(playerFloorCounts[f] >= 8 && chaserFloorCounts[f] >= 5,
                $"floor {f} spawn distribution too thin: players={playerFloorCounts[f]}, chasers={chaserFloorCounts[f]}");
        }

        // All 105 spawns (60 player + 45 chaser) are unique and separated by >= 3.0m on the same floor
        var allSpawns = EvadeMallLayout.PlayerSpawns
            .Concat(EvadeMallLayout.ExpansionPlayerSpawns)
            .Concat(EvadeMallLayout.ChaserSpawns)
            .Concat(EvadeMallLayout.ExpansionChaserSpawns)
            .ToArray();
        for (int i = 0; i < allSpawns.Length; i++)
        {
            for (int j = i + 1; j < allSpawns.Length; j++)
            {
                if (Math.Abs(allSpawns[i].Y - allSpawns[j].Y) > 2.5f)
                {
                    continue;
                }

                float dx = allSpawns[i].X - allSpawns[j].X;
                float dz = allSpawns[i].Z - allSpawns[j].Z;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                Assert(dist >= 3.0f,
                    $"spawns {allSpawns[i].Name} and {allSpawns[j].Name} too close ({dist:F2}m < 3.0m)");
            }
        }

        // 2. Map-aware normal chaser count: 12..16 scaling with player count on massive mall, 4..6 elsewhere
        int lowPMin = 99, lowPMax = 0, highPMin = 99, highPMax = 0;
        for (int roll = 0; roll < 16; roll++)
        {
            int smallMapCount = EvadeChaserBrain.ChooseNormalChaserCount(8, roll, isLargeMap: false);
            Assert(smallMapCount >= 4 && smallMapCount <= 6,
                $"standard map chaser count must stay 4..6, got {smallMapCount}");

            int lowCount = EvadeChaserBrain.ChooseNormalChaserCount(1, roll, isLargeMap: true);
            int midCount = EvadeChaserBrain.ChooseNormalChaserCount(4, roll, isLargeMap: true);
            int highCount = EvadeChaserBrain.ChooseNormalChaserCount(8, roll, isLargeMap: true);
            Assert(lowCount >= 12 && lowCount <= 16 && midCount >= 12 && midCount <= 16 && highCount >= 12 && highCount <= 16,
                $"large map chaser counts must remain in 12..16, got low={lowCount}, mid={midCount}, high={highCount}");
            if (lowCount < lowPMin) lowPMin = lowCount;
            if (lowCount > lowPMax) lowPMax = lowCount;
            if (highCount < highPMin) highPMin = highCount;
            if (highCount > highPMax) highPMax = highCount;
        }

        Assert(lowPMin == 12 && highPMax == 16 && highPMin > lowPMax,
            $"large map chaser count must scale with player count: 1p=[{lowPMin}..{lowPMax}], 8p=[{highPMin}..{highPMax}]");

        // 3. MaxTrackedChasers = 32 & ChaserPositions network payload stays well under Riptide limit
        Assert(EvadeKillcamRingBuffer.MaxTrackedChasers == 32,
            $"MaxTrackedChasers must be 32, got {EvadeKillcamRingBuffer.MaxTrackedChasers}");
        var bigRing = new EvadeKillcamRingBuffer();
        int slot = bigRing.BeginFrame(1.0, 0f, 0f, 0f, 0f, 1f, forceRecord: true);
        for (int i = 0; i < 32; i++)
        {
            bigRing.AddChaserToFrame(slot, (ushort)(i + 1), (byte)(i % 4), 10f + i, 0f, 0f, 0f, 0f, 1f);
        }

        bigRing.AddChaserToFrame(slot, 100, 0, 1.0f, 0f, 0f, 0f, 0f, 1f); // 33rd ignored cleanly without overflow
        Assert(bigRing.FrameCount == 1, "ring buffer must accept 32 chasers without throwing");

        EvadeSpecialRoundConfig extraBots = EvadeSpecialRounds.GetConfig(EvadeSpecialRoundType.ExtraBots);
        int maxExtraBotsTotal = EvadeChaserBrain.MaxLargeMapChaserCount + extraBots.ExtraChaserCount;
        Assert(maxExtraBotsTotal == 19 && maxExtraBotsTotal <= EvadeKillcamRingBuffer.MaxTrackedChasers,
            $"max ExtraBots count on massive mall should be 19 <= 32, got {maxExtraBotsTotal}");
        int payloadAtMaxExtraBots = EvadeChaserSyncMath.ComputeChaserPositionsPayloadBytes(maxExtraBotsTotal);
        int payloadAt32 = EvadeChaserSyncMath.ComputeChaserPositionsPayloadBytes(32);
        int payloadAtChunkCap = EvadeChaserSyncMath.ComputeChaserPositionsPayloadBytes(EvadeChaserSyncMath.MaxChasersPerPositionPacket);
        Assert(payloadAtMaxExtraBots <= EvadeChaserSyncMath.RiptideDefaultMaxPayloadBytes
            && payloadAt32 <= EvadeChaserSyncMath.RiptideDefaultMaxPayloadBytes
            && payloadAtChunkCap <= EvadeChaserSyncMath.RiptideDefaultMaxPayloadBytes,
            $"ChaserPositions payload must fit Riptide 1225B limit (19->{payloadAtMaxExtraBots}B, 32->{payloadAt32}B, cap->{payloadAtChunkCap}B)");

        // 4. Large-map single-spawn-spot selection & untouched tuned chase/hitbox/sight/drop constants
        var candidates = new List<EvadeSpawnCandidate>
        {
            new EvadeSpawnCandidate(0f, 0f, 0f, 15f),     // too close
            new EvadeSpawnCandidate(60f, 0f, 0f, 60f),    // ideal band
            new EvadeSpawnCandidate(110f, 0f, 0f, 110f),  // ideal band
            new EvadeSpawnCandidate(320f, 0f, 0f, 320f),  // very far corner
        };
        var picked = new HashSet<int>();
        for (int roll = 0; roll < 8; roll++)
        {
            int idx = EvadeRoundLogic.SelectLargeMapChaserSpawnIndex(candidates, roll, out bool metPref, out bool metHard);
            Assert(metPref && metHard && (idx == 1 || idx == 2),
                $"large-map spawn picker must choose fair [35..140m] band, got idx={idx}");
            picked.Add(idx);
        }

        Assert(picked.Count == 2, "large-map spawn picker should vary across valid [35..140m] spawns");

        Assert(Math.Abs(EvadeChaserBrain.BaseChaseSpeed - 15.8f) < 0.001f
            && Math.Abs(EvadeChaserBrain.BaseWanderSpeed - 9.5f) < 0.001f
            && Math.Abs(EvadeChaserBrain.SightRange - 40f) < 0.001f
            && Math.Abs(EvadeChaserBrain.LoseTargetRange - 55f) < 0.001f
            && Math.Abs(EvadeChaserBrain.ContactDownRadius - 1.05f) < 0.001f
            && Math.Abs(EvadeChaserBrain.DropGravity - 28.0f) < 0.001f,
            "tuned speed, hitbox, sight, and drop values must remain untouched");

        // 5. LayoutVersion stale-scene auto-regeneration logic
        Assert(EvadeMallLayout.LayoutVersion >= 6, $"LayoutVersion must be >= 6, got {EvadeMallLayout.LayoutVersion}");
        string staleYaml = $"m_Name: {EvadeMallLayout.GetLayoutVersionMarker(EvadeMallLayout.LayoutVersion - 1)}\n";
        string prefixCollisionYaml = $"m_Name: {EvadeMallLayout.GetLayoutVersionMarker()}0\n";
        string oldPrefixYaml = $"m_Name: EvadeMall_LayoutVersion_{EvadeMallLayout.LayoutVersion}\n";
        string classicYaml = $"m_Name: {EvadeClassicMallLayout.GetLayoutVersionMarker()}\n";
        string currentYaml = $"m_Name: {EvadeMallLayout.GetLayoutVersionMarker()}\n";
        Assert(!EvadeMallLayout.IsSceneVersionCurrent(staleYaml), "stale LayoutVersion must trigger rebuild");
        Assert(!EvadeMallLayout.IsSceneVersionCurrent(prefixCollisionYaml), "prefix digit collision must not falsely pass version check");
        Assert(!EvadeMallLayout.IsSceneVersionCurrent(oldPrefixYaml), "legacy EvadeMall marker prefix must not pass Mega Mall version check");
        Assert(!EvadeMallLayout.IsSceneVersionCurrent(classicYaml), "classic marker must not pass Mega Mall version check");
        Assert(EvadeMallLayout.IsSceneVersionCurrent(currentYaml), "matching LayoutVersion must pass version check");

        // 6. Ground-floor-only trailer bay doors in AutoCenter and SouthLoadingHub
        string b1Src = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.WingsBatch1.cs"));
        string b2Src = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.WingsBatch2.cs"));
        int autoBayIdx = b1Src.IndexOf("Auto_BayDoor_", StringComparison.Ordinal);
        int southDockIdx = b2Src.IndexOf("SouthHub_DockDoor_", StringComparison.Ordinal);
        Assert(autoBayIdx > 0 && b1Src.Substring(Math.Max(0, autoBayIdx - 280), 280).Contains("if (f == 0)"),
            "AutoCenter bay doors must be limited to ground floor (f == 0)");
        Assert(southDockIdx > 0 && b2Src.Substring(Math.Max(0, southDockIdx - 280), 280).Contains("if (f == 0)"),
            "SouthLoadingHub trailer dock doors must be limited to ground floor (f == 0)");

        // 7. Editor-only screenshot & diagnostics tool (Assets/Editor/EvadeMallCapture.cs + .meta)
        string capturePath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallCapture.cs");
        Assert(File.Exists(capturePath) && File.Exists(capturePath + ".meta"),
            "Assets/Editor/EvadeMallCapture.cs and its .meta must exist");
        string captureSrc = File.ReadAllText(capturePath);
        Assert(captureSrc.Contains("#if UNITY_EDITOR")
            && captureSrc.Contains("public static class EvadeMallCapture")
            && captureSrc.Contains("public static void Capture()")
            && captureSrc.Contains("ShaderUtil.allowAsyncCompilation = false;")
            && captureSrc.Contains("EvadeMallSceneBuilder.BuildAndBakeScene();")
            && captureSrc.Contains("EditorSceneManager.OpenScene(")
            && captureSrc.Contains("Builds/MallShots")
            && captureSrc.Contains("1280")
            && captureSrc.Contains("720")
            && captureSrc.Contains("EncodeToJPG(")
            && captureSrc.Contains("report.txt")
            && captureSrc.Contains("LastNavMeshBakeSeconds")
            && captureSrc.Contains("NavMesh.SamplePosition(")
            && captureSrc.Contains("TryComputeDirectPath("),
            "EvadeMallCapture must implement batchmode URP capture, warmup, async-shader guard, scene rebuild, and NavMesh spawn report");
        Assert(!captureSrc.Contains("FindFirstObjectByType") && !captureSrc.Contains("FindObjectsByType"),
            "EvadeMallCapture must use Unity 2021.3 APIs (FindObjectsOfType, not Unity 2022/6 FindObjectsByType)");
        int shotSpecCount = Regex.Matches(captureSrc, @"new ShotSpec\(").Count;
        Assert(shotSpecCount >= 33 && shotSpecCount <= 45,
            $"EvadeMallCapture must define Mega Mall + Classic Mall shots (33-45), got {shotSpecCount}");
        Assert(captureSrc.Contains("EvadeClassicMallSceneBuilder.EnsureSceneBuiltAndRegistered")
            && captureSrc.Contains("BuildClassicMallShotList()")
            && captureSrc.Contains("IsSceneEnabledInBuildSettings(EvadeClassicMallLayout.SceneAssetPath)")
            && captureSrc.Contains("IsSceneEnabledInBuildSettings(EvadeMallLayout.SceneAssetPath)")
            && captureSrc.Contains("DualMapCheckPassed"),
            "EvadeMallCapture must capture classic mall shots and verify both scenes are in build settings with valid NavMesh");

        // 8. Round 2/3/4 NavMesh connectivity, lighting, post-process, and camera quality-bar invariants
        Assert(EvadeMallLayout.LayoutVersion >= 10, $"LayoutVersion must be >= 10 after Round 4 pass, got {EvadeMallLayout.LayoutVersion}");
        string mainBuilderSrc = File.ReadAllText(Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.cs"));
        string navConnPath = Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.NavConnectivity.cs");
        Assert(File.Exists(navConnPath) && File.Exists(navConnPath + ".meta"),
            "Assets/Editor/EvadeMallSceneBuilder.NavConnectivity.cs and its .meta must exist");
        Assert(mainBuilderSrc.Contains("SetFloatProp(buildSettings, \"ledgeDropHeight\", 0f);")
            && mainBuilderSrc.Contains("UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(")
            && mainBuilderSrc.Contains("NavMeshBuilder.ClearAllNavMeshes();")
            && mainBuilderSrc.Contains("ReleaseFallbackNavMeshInstance()")
            && mainBuilderSrc.Contains("AnalyzeNavMeshConnectivity(")
            && mainBuilderSrc.Contains("EvadeMegaMallPostProcessProfile.asset")
            && mainBuilderSrc.Contains("AmbientMode.Trilight")
            && mainBuilderSrc.Contains("CreateSubdividedSlab(")
            && mainBuilderSrc.Contains("GroundFloor_Main_{ix:00}_{iz:00}")
            && mainBuilderSrc.Contains("SnapInvalidSpawnsToNavMesh(")
            && mainBuilderSrc.Contains("lightManager.maxDistance = 140f;"),
            "EvadeMallSceneBuilder must use zero ledgeDropHeight, non-doubling NavMesh fallback, triangulation flood-fill connectivity, dedicated mall post-process profile, Trilight ambient, subdivided slabs, and 140m LightManager");
        Assert(captureSrc.Contains("UniversalAdditionalCameraData")
            && captureSrc.Contains("renderPostProcessing = true;")
            && captureSrc.Contains("ReleaseFallbackNavMeshInstance();")
            && captureSrc.Contains("LuminanceFloorPercent")
            && captureSrc.Contains("ComputeMeanLuminancePercent(")
            && captureSrc.Contains("CheckCameraSightline(")
            && !captureSrc.Contains("PickClearestLookAt(")
            && captureSrc.Contains("NavMesh Triangulation Flood-Fill Components")
            && captureSrc.Contains("_Unreachable")
            && captureSrc.Contains("partialEnd=")
            && captureSrc.Contains("34_NavMesh_Floor0_Ground")
            && captureSrc.Contains("35_NavMesh_Floor1_Upper")
            && captureSrc.Contains("36_NavMesh_Floor2_Third")
            && captureSrc.Contains("IndexFormat.UInt32"),
            "EvadeMallCapture must release fallback NavMesh before reopen, enable URP post-processing, report per-shot luminance, warn without auto-turning cameras, report flood-fill components + partialEnd, and render green/red UInt32 per-floor NavMesh overlays");

        // 9. Content passes (procedural surfaces, composite prop kit, Atrium/Concourses + Retail + Leisure/Auto + Courts/Nature/Service)
        Assert(EvadeMallLayout.LayoutVersion >= 14, $"LayoutVersion must be >= 14 after final polish pass, got {EvadeMallLayout.LayoutVersion}");
        string[] contentFiles =
        {
            Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.SurfaceKit.cs"),
            Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.PropKit.cs"),
            Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.ConcourseDressing.cs"),
            Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.RetailContentPass.cs"),
            Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.LeisureAndAutoContentPass.cs"),
            Path.Combine(repoRoot.FullName, "Assets", "Editor", "EvadeMallSceneBuilder.CourtsNatureServiceAndPass2Fix.cs"),
        };
        for (int i = 0; i < contentFiles.Length; i++)
        {
            Assert(File.Exists(contentFiles[i]) && File.Exists(contentFiles[i] + ".meta"),
                $"Content pass file and .meta must exist: {contentFiles[i]}");
        }

        Assert(mainBuilderSrc.Contains("ApplyProceduralSurfaceTextures(palette);")
            && mainBuilderSrc.Contains("BuildConcourseAndAtriumContentPass(")
            && mainBuilderSrc.Contains("BuildRetailZonesContentPass(")
            && mainBuilderSrc.Contains("BuildLeisureAndAutoContentPass(")
            && mainBuilderSrc.Contains("BuildCourtsNatureServiceAndRetailFixesPass(")
            && mainBuilderSrc.Contains("ApplyWorldSpaceBoxUVs(geometryRoot.transform);")
            && mainBuilderSrc.Contains("ApplyWorldSpaceBoxUVs(propsRoot.transform);"),
            "EvadeMallSceneBuilder must invoke procedural surface textures, all 4 content passes, and world-space box UVs");
    }

    internal static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
