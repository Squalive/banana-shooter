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
