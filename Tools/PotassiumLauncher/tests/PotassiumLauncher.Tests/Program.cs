using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using PotassiumLauncher.Core;

namespace PotassiumLauncher.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Run("Asset selection prefers Windows-x64.zip (case-insensitive)", TestAssetSelectionPrimary);
        Run("Asset selection falls back to any Windows .zip", TestAssetSelectionFallback);
        Run("Asset selection ignores non-Windows and non-zip assets", TestAssetSelectionNone);
        Run("Release selection ignores drafts, prereleases, and launcher-v* tags", TestReleaseSelectionFiltering);
        Run("Launcher self-update release selection and version comparison", TestLauncherSelfUpdateSelection);
        Run("Update-needed logic handles tag/assetId/digest/missing exe cleanly", TestUpdateNeededLogic);
        Run("SHA-256 digest parser validates GitHub digest strings", TestSha256DigestParsing);
        Run("GamePathFinder finds BananaShooter2.exe at root, 1-subfolder, nested, and skips __MACOSX", TestFindGameExecutable);
        Run("ReleaseNotesFormatter strips Markdown cleanly", TestReleaseNotesFormatter);
        Run("Download status formats MB and MB/s with one decimal place", TestFormatDownloadStatus);
        await RunAsync("End-to-end download, verify SHA-256, extract, unwrap, and swap", TestEndToEndInstallAndUpdateAsync);
        await RunAsync("Interrupted download resumes cleanly via HTTP 206 Partial Content", TestDownloadResumeAsync);
        await RunAsync("Interrupted download restarts cleanly when server returns HTTP 200", TestDownloadCleanRestartOn200Async);
        await RunAsync("Bad zip or missing exe preserves existing game installation untouched", TestFailedUpdatePreservesExistingGameAsync);
        await RunAsync("Zip-Slip traversal archive is rejected safely", TestZipSlipRejectedAsync);
        Run("Swap rollback restores previous game folder if install fails", TestSwapRollback);
        Run("Channel definitions include Main and Evade and resolve case-insensitively", TestChannelDefinitions);
        Run("Main channel ignores evade-* (prerelease and stable), other prereleases, drafts, and launcher-v*", TestMainChannelSelection);
        Run("Evade channel picks newest evade-* release including prereleases (case-insensitive)", TestEvadeChannelSelection);
        await RunAsync("Empty channel returns NoBuildsPublished without failing check or falling back to /releases/latest", TestEmptyChannelAsync);
        Run("Per-channel paths isolate Main and Evade folders and state files", TestPerChannelPaths);
        await RunAsync("Side-by-side installs keep Main and Evade isolated across updates", TestSideBySideChannelInstallsAsync);
        Run("Legacy migration moves root game/ and installed.json into channels/main/", TestLegacyMigrationMove);
        Run("Legacy migration is idempotent and never overwrites an existing Main channel install", TestLegacyMigrationIdempotentAndResume);
        Run("Legacy migration fails safely and rolls back without losing the existing install", TestLegacyMigrationFailureSafeFallback);
        Run("Settings persistence remembers selected channel and handles corrupt/unknown values", TestSettingsPersistence);

        Console.WriteLine($"{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
        }
    }

    private static async Task RunAsync(string name, Func<Task> test)
    {
        try
        {
            await test();
            _passed++;
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }

    private static void TestAssetSelectionPrimary()
    {
        var assets = new List<GitHubAsset>
        {
            new() { Id = 1, Name = "Potassium-Warriors-V2.1-Linux-x64.tar.gz" },
            new() { Id = 2, Name = "Potassium-Warriors-V2.1-Windows-Portable.zip" },
            new() { Id = 3, Name = "Potassium-Warriors-V2.1-windows-x64.ZIP" },
        };

        GitHubAsset? chosen = ReleaseSelector.SelectWindowsAsset(assets);
        Assert(chosen != null && chosen.Id == 3, $"expected asset 3 (Windows-x64.zip), got {chosen?.Id}");
    }

    private static void TestAssetSelectionFallback()
    {
        var assets = new List<GitHubAsset>
        {
            new() { Id = 10, Name = "source.zip" },
            new() { Id = 11, Name = "Potassium-Warriors-Windows-Build.zip" },
            new() { Id = 12, Name = "Potassium-Warriors-Windows.exe" },
        };

        GitHubAsset? chosen = ReleaseSelector.SelectWindowsAsset(assets);
        Assert(chosen != null && chosen.Id == 11, $"expected fallback Windows .zip asset 11, got {chosen?.Id}");
    }

    private static void TestAssetSelectionNone()
    {
        var assets = new List<GitHubAsset>
        {
            new() { Id = 20, Name = "Potassium-Warriors-macOS.zip" },
            new() { Id = 21, Name = "Potassium-Warriors-Windows.7z" },
            new() { Id = 22, Name = "PotassiumLauncher.exe" },
        };

        Assert(ReleaseSelector.SelectWindowsAsset(assets) == null, "expected null when no Windows .zip exists");
        Assert(ReleaseSelector.SelectWindowsAsset(null) == null, "expected null for null asset list");
    }

    private static void TestReleaseSelectionFiltering()
    {
        var now = DateTimeOffset.UtcNow;
        var releases = new List<GitHubRelease>
        {
            new()
            {
                TagName = "launcher-v1.1.0",
                PublishedAt = now.AddMinutes(5),
                Assets = new() { new() { Id = 99, Name = "PotassiumLauncher.exe" } },
            },
            new()
            {
                TagName = "V2.3-draft",
                Draft = true,
                PublishedAt = now.AddMinutes(4),
                Assets = new() { new() { Id = 98, Name = "Potassium-Warriors-V2.3-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "V2.2-beta",
                Prerelease = true,
                PublishedAt = now.AddMinutes(3),
                Assets = new() { new() { Id = 97, Name = "Potassium-Warriors-V2.2-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "V2.1",
                PublishedAt = now.AddMinutes(2),
                Assets = new() { new() { Id = 96, Name = "Potassium-Warriors-V2.1-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "V2.0",
                PublishedAt = now.AddMinutes(1),
                Assets = new() { new() { Id = 95, Name = "Potassium-Warriors-V2.0-Windows-x64.zip" } },
            },
        };

        GitHubRelease? latestGame = ReleaseSelector.SelectLatestGameRelease(releases);
        Assert(latestGame != null && latestGame.TagName == "V2.1",
            $"expected V2.1 game release (ignoring launcher-v*, draft, prerelease), got {latestGame?.TagName}");
    }

    private static void TestLauncherSelfUpdateSelection()
    {
        var now = DateTimeOffset.UtcNow;
        var releases = new List<GitHubRelease>
        {
            new()
            {
                TagName = "V2.1",
                PublishedAt = now,
                Assets = new() { new() { Id = 1, Name = "Potassium-Warriors-V2.1-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "launcher-v1.0.0",
                PublishedAt = now.AddHours(-2),
                Assets = new() { new() { Id = 2, Name = "PotassiumLauncher.exe" } },
            },
            new()
            {
                TagName = "launcher-v1.2.0",
                PublishedAt = now.AddHours(-1),
                Assets = new() { new() { Id = 3, Name = "PotassiumLauncher.exe" } },
            },
        };

        GitHubRelease? launcherRel = ReleaseSelector.SelectLatestLauncherRelease(releases);
        GitHubAsset? launcherAsset = ReleaseSelector.SelectLauncherAsset(launcherRel?.Assets);
        Assert(launcherRel != null && launcherRel.TagName == "launcher-v1.2.0" && launcherAsset?.Id == 3,
            "expected newest launcher-v* release with PotassiumLauncher.exe");
        Assert(ReleaseSelector.IsLauncherSelfUpdateAvailable("1.0.0", launcherRel, launcherAsset),
            "1.0.0 should see launcher-v1.2.0 as an update");
        Assert(!ReleaseSelector.IsLauncherSelfUpdateAvailable("1.2.0", launcherRel, launcherAsset),
            "1.2.0 should NOT see launcher-v1.2.0 as an update");
    }

    private static void TestUpdateNeededLogic()
    {
        var v21 = new GitHubRelease { TagName = "V2.1" };
        var assetA = new GitHubAsset { Id = 960326589, Name = "Potassium-Warriors-V2.1-Windows-x64.zip", Digest = "sha256:" + new string('a', 64) };
        var assetB = new GitHubAsset { Id = 960326590, Name = "Potassium-Warriors-V2.1-Windows-x64.zip", Digest = "sha256:" + new string('b', 64) };

        Assert(ReleaseSelector.EvaluateGameUpdateStatus(null, false, v21, assetA) == UpdateStatus.NotInstalled,
            "no installed state must be NotInstalled");

        var installedV21 = new InstalledGameState
        {
            TagName = "V2.1",
            AssetId = 960326589,
            AssetDigest = "sha256:" + new string('a', 64),
        };

        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, false, v21, assetA) == UpdateStatus.NotInstalled,
            "missing BananaShooter2.exe must require reinstall");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, true, v21, assetA) == UpdateStatus.UpToDate,
            "matching tag + assetId + digest + exe must be UpToDate");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, true, new GitHubRelease { TagName = "V2.2" }, assetA) == UpdateStatus.UpdateAvailable,
            "different tag must trigger UpdateAvailable");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, true, v21, assetB) == UpdateStatus.UpdateAvailable,
            "re-uploaded asset with new asset ID on same tag must trigger UpdateAvailable");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, true, v21, new GitHubAsset { Id = 960326589, Digest = "sha256:" + new string('c', 64) }) == UpdateStatus.UpdateAvailable,
            "changed sha256 digest must trigger UpdateAvailable");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, true, v21, null) == UpdateStatus.NoReleaseAsset,
            "missing Windows asset must return NoReleaseAsset");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(installedV21, true, null, null) == UpdateStatus.CheckFailed,
            "null release must return CheckFailed");
    }

    private static void TestSha256DigestParsing()
    {
        string validHex = "6ae8f3638ddf371d5d149c78483fffab4137cfa89e14fd33bb8c44bc5e1b6f52";
        Assert(ReleaseSelector.TryParseSha256Digest("sha256:" + validHex) == validHex, "valid sha256 must parse");
        Assert(ReleaseSelector.TryParseSha256Digest("SHA256:" + validHex.ToUpperInvariant()) == validHex, "uppercase sha256 must normalize");
        Assert(ReleaseSelector.TryParseSha256Digest("md5:" + validHex) == null, "non-sha256 algorithm must return null");
        Assert(ReleaseSelector.TryParseSha256Digest("sha256:short") == null, "short hex must return null");
        Assert(ReleaseSelector.TryParseSha256Digest(null) == null, "null digest must return null");
    }

    private static void TestFindGameExecutable()
    {
        string temp = CreateTempDir();
        try
        {
            // 1. Direct root
            string rootCase = Path.Combine(temp, "root");
            Directory.CreateDirectory(rootCase);
            string rootExe = Path.Combine(rootCase, "BananaShooter2.exe");
            File.WriteAllText(rootExe, "MZ");
            Assert(GamePathFinder.FindGameExecutable(rootCase) == rootExe, "must find exe at root");
            Assert(GamePathFinder.ResolvePayloadRoot(rootCase, rootExe) == rootCase, "root layout must keep root as payload");

            // 2. Single subfolder + __MACOSX decoy
            string subCase = Path.Combine(temp, "wrapped");
            string macJunk = Path.Combine(subCase, "__MACOSX");
            string innerDir = Path.Combine(subCase, "Potassium-Warriors-V2.1");
            Directory.CreateDirectory(macJunk);
            Directory.CreateDirectory(innerDir);
            File.WriteAllText(Path.Combine(macJunk, "BananaShooter2.exe"), "decoy");
            string innerExe = Path.Combine(innerDir, "BananaShooter2.exe");
            File.WriteAllText(innerExe, "MZ");
            Assert(GamePathFinder.FindGameExecutable(subCase) == innerExe, "must skip __MACOSX and find subfolder exe");
            Assert(GamePathFinder.ResolvePayloadRoot(subCase, innerExe) == innerDir, "single wrapper folder must be unwrapped");

            // 3. Deeper nested folder (case-insensitive)
            string deepCase = Path.Combine(temp, "deep");
            string deepSub = Path.Combine(deepCase, "build", "win64");
            Directory.CreateDirectory(deepSub);
            string deepExe = Path.Combine(deepSub, "bananashooter2.exe");
            File.WriteAllText(deepExe, "MZ");
            Assert(GamePathFinder.FindGameExecutable(deepCase) == deepExe, "must find deeply nested exe case-insensitively");

            // 4. Missing exe
            string emptyCase = Path.Combine(temp, "empty");
            Directory.CreateDirectory(emptyCase);
            Assert(GamePathFinder.FindGameExecutable(emptyCase) == null, "missing exe must return null");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestReleaseNotesFormatter()
    {
        string md = "## **Potassium Warriors V2.1**\n- Fixed [Evade](https://example.com) `AudioSource`";
        string plain = ReleaseNotesFormatter.ToPlainText(md);
        Assert(plain.Contains("Potassium Warriors V2.1") && !plain.Contains("**") && !plain.Contains("https://example.com") && !plain.Contains("`"),
            $"unexpected formatted release notes: {plain}");
    }

    private static void TestFormatDownloadStatus()
    {
        string status = DownloadAndInstallService.FormatDownloadStatus(
            downloadedBytes: 52_428_800,
            totalBytes: 345_155_345,
            bytesPerSecond: 12_582_912);
        Assert(status.Contains("50.0 / 329.2 MB") && status.Contains("(15%)") && status.Contains("12.0 MB/s"),
            $"unexpected download status format: {status}");
    }

    private static async Task TestEndToEndInstallAndUpdateAsync()
    {
        string temp = CreateTempDir();
        try
        {
            byte[] zipV1 = CreateMockGameZip("Potassium-Warriors-V2.0/BananaShooter2.exe", "V2.0-PAYLOAD");
            byte[] zipV2 = CreateMockGameZip("BananaShooter2.exe", "V2.1-PAYLOAD");
            string shaV1 = "sha256:" + Convert.ToHexString(SHA256.HashData(zipV1)).ToLowerInvariant();
            string shaV2 = "sha256:" + Convert.ToHexString(SHA256.HashData(zipV2)).ToLowerInvariant();

            using var http = new HttpClient(new MockBinaryHandler(new Dictionary<string, byte[]>
            {
                ["https://example.test/v1.zip"] = zipV1,
                ["https://example.test/v2.zip"] = zipV2,
            }));
            using var service = new DownloadAndInstallService(http);

            var rel1 = new GitHubRelease { TagName = "V2.0", Name = "Potassium Warriors V2.0" };
            var asset1 = new GitHubAsset { Id = 101, Name = "V2.0-Windows-x64.zip", Size = zipV1.Length, Digest = shaV1, BrowserDownloadUrl = "https://example.test/v1.zip" };
            InstalledGameState s1 = await service.DownloadAndInstallAsync(temp, rel1, asset1);

            string? exe1 = GamePathFinder.FindGameExecutable(LauncherConfig.GetGameDirectory(temp));
            Assert(exe1 != null && File.ReadAllText(exe1) == "V2.0-PAYLOAD", "V2.0 install payload mismatch");
            Assert(s1.TagName == "V2.0" && InstalledStateStore.Load(temp)?.AssetId == 101, "V2.0 installed.json mismatch");

            var rel2 = new GitHubRelease { TagName = "V2.1", Name = "Potassium Warriors V2.1" };
            var asset2 = new GitHubAsset { Id = 102, Name = "V2.1-Windows-x64.zip", Size = zipV2.Length, Digest = shaV2, BrowserDownloadUrl = "https://example.test/v2.zip" };
            InstalledGameState s2 = await service.DownloadAndInstallAsync(temp, rel2, asset2);

            string? exe2 = GamePathFinder.FindGameExecutable(LauncherConfig.GetGameDirectory(temp));
            Assert(exe2 != null && File.ReadAllText(exe2) == "V2.1-PAYLOAD", "V2.1 update payload mismatch");
            Assert(s2.TagName == "V2.1" && InstalledStateStore.Load(temp)?.AssetId == 102, "V2.1 installed.json mismatch");
            Assert(Directory.GetDirectories(temp, "game.backup.*").Length == 0, "backup folder must be cleaned after successful swap");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static async Task TestDownloadResumeAsync()
    {
        string temp = CreateTempDir();
        try
        {
            byte[] fullZip = CreateMockGameZip("BananaShooter2.exe", new string('X', 300_000));
            string sha = "sha256:" + Convert.ToHexString(SHA256.HashData(fullZip)).ToLowerInvariant();
            string downloadsDir = LauncherConfig.GetDownloadsDirectory(temp);
            Directory.CreateDirectory(downloadsDir);

            // Seed half of the file as if an earlier download was cancelled mid-way
            int partialLen = fullZip.Length / 2;
            string partPath = Path.Combine(downloadsDir, "release-555.zip.part");
            await File.WriteAllBytesAsync(partPath, fullZip[..partialLen]);

            var handler = new MockBinaryHandler(new Dictionary<string, byte[]> { ["https://example.test/resume.zip"] = fullZip }, supportRanges: true);
            using var http = new HttpClient(handler);
            using var service = new DownloadAndInstallService(http);

            var rel = new GitHubRelease { TagName = "V2.1" };
            var asset = new GitHubAsset { Id = 555, Name = "V2.1-Windows-x64.zip", Size = fullZip.Length, Digest = sha, BrowserDownloadUrl = "https://example.test/resume.zip" };
            await service.DownloadAndInstallAsync(temp, rel, asset);

            Assert(handler.LastRequestedRangeFrom == partialLen,
                $"expected Range resume from {partialLen}, got {handler.LastRequestedRangeFrom}");
            string? exe = GamePathFinder.FindGameExecutable(LauncherConfig.GetGameDirectory(temp));
            Assert(exe != null && File.ReadAllText(exe).Length == 300_000, "resumed install must extract intact payload");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static async Task TestDownloadCleanRestartOn200Async()
    {
        string temp = CreateTempDir();
        try
        {
            byte[] fullZip = CreateMockGameZip("BananaShooter2.exe", "CLEAN-RESTART");
            string sha = "sha256:" + Convert.ToHexString(SHA256.HashData(fullZip)).ToLowerInvariant();
            string downloadsDir = LauncherConfig.GetDownloadsDirectory(temp);
            Directory.CreateDirectory(downloadsDir);
            await File.WriteAllBytesAsync(Path.Combine(downloadsDir, "release-777.zip.part"), new byte[123]);

            var handler = new MockBinaryHandler(new Dictionary<string, byte[]> { ["https://example.test/restart.zip"] = fullZip }, supportRanges: false);
            using var http = new HttpClient(handler);
            using var service = new DownloadAndInstallService(http);

            var rel = new GitHubRelease { TagName = "V2.1" };
            var asset = new GitHubAsset { Id = 777, Name = "V2.1-Windows-x64.zip", Size = fullZip.Length, Digest = sha, BrowserDownloadUrl = "https://example.test/restart.zip" };
            await service.DownloadAndInstallAsync(temp, rel, asset);

            string? exe = GamePathFinder.FindGameExecutable(LauncherConfig.GetGameDirectory(temp));
            Assert(exe != null && File.ReadAllText(exe) == "CLEAN-RESTART", "HTTP 200 fallback must cleanly overwrite partial file");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static async Task TestFailedUpdatePreservesExistingGameAsync()
    {
        string temp = CreateTempDir();
        try
        {
            // Seed valid existing V2.0 installation
            string gameDir = LauncherConfig.GetGameDirectory(temp);
            Directory.CreateDirectory(gameDir);
            string existingExe = Path.Combine(gameDir, "BananaShooter2.exe");
            File.WriteAllText(existingExe, "ORIGINAL-V2.0");
            InstalledStateStore.SaveAtomic(temp, new InstalledGameState { TagName = "V2.0", AssetId = 1 });

            // Bad archive with NO BananaShooter2.exe inside
            byte[] badZip = CreateMockGameZip("readme.txt", "no exe here");
            using var http = new HttpClient(new MockBinaryHandler(new Dictionary<string, byte[]>
            {
                ["https://example.test/bad.zip"] = badZip,
            }));
            using var service = new DownloadAndInstallService(http);

            bool threw = false;
            try
            {
                await service.DownloadAndInstallAsync(
                    temp,
                    new GitHubRelease { TagName = "V2.2" },
                    new GitHubAsset { Id = 2, Name = "V2.2-Windows-x64.zip", Size = badZip.Length, BrowserDownloadUrl = "https://example.test/bad.zip" });
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Assert(threw, "archive missing BananaShooter2.exe must throw");
            Assert(File.ReadAllText(existingExe) == "ORIGINAL-V2.0", "existing V2.0 exe must remain untouched");
            Assert(InstalledStateStore.Load(temp)?.TagName == "V2.0", "installed.json must still report V2.0");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static async Task TestZipSlipRejectedAsync()
    {
        string temp = CreateTempDir();
        try
        {
            string zipPath = Path.Combine(temp, "evil.zip");
            using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                ZipArchiveEntry entry = archive.CreateEntry("../../escape.txt");
                using var writer = new StreamWriter(entry.Open());
                writer.Write("pwned");
            }

            string extractDir = Path.Combine(temp, "staging");
            bool threw = false;
            try
            {
                await DownloadAndInstallService.ExtractZipSafelyAsync(zipPath, extractDir);
            }
            catch (InvalidDataException)
            {
                threw = true;
            }

            Assert(threw, "Zip-Slip path traversal must be rejected");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestSwapRollback()
    {
        string temp = CreateTempDir();
        try
        {
            string gameDir = LauncherConfig.GetGameDirectory(temp);
            Directory.CreateDirectory(gameDir);
            File.WriteAllText(Path.Combine(gameDir, "BananaShooter2.exe"), "SAFE-OLD-BUILD");

            string nonExistentPayload = Path.Combine(temp, "does-not-exist");
            bool threw = false;
            try
            {
                DownloadAndInstallService.SwapIntoGameDirectoryWithRollback(
                    temp,
                    nonExistentPayload,
                    gameDir,
                    new InstalledGameState { TagName = "V9.9", AssetId = 999 });
            }
            catch (DirectoryNotFoundException)
            {
                threw = true;
            }

            Assert(threw, "swap with missing payload must fail");
            Assert(File.ReadAllText(Path.Combine(gameDir, "BananaShooter2.exe")) == "SAFE-OLD-BUILD",
                "rollback must restore original game\\ directory completely");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestChannelDefinitions()
    {
        Assert(LauncherConfig.Channels.Count >= 2, "expected at least Main and Evade channels");
        ReleaseChannel main = LauncherConfig.DefaultChannel;
        Assert(main.Name == "Main" && main.TagPrefix == null && !main.AllowPrerelease && main.Folder == "main",
            "unexpected Main channel definition");

        ReleaseChannel evade = LauncherConfig.FindChannelOrDefault("Evade");
        Assert(evade.Name == "Evade" && evade.TagPrefix == "evade-" && evade.AllowPrerelease && evade.Folder == "evade",
            "unexpected Evade channel definition");

        Assert(LauncherConfig.FindChannelOrDefault("EVADE").Folder == "evade", "channel lookup by name must be case-insensitive");
        Assert(LauncherConfig.FindChannelOrDefault("evade").Folder == "evade", "channel lookup by folder must work");
        Assert(LauncherConfig.FindChannelOrDefault("does-not-exist").Folder == "main", "unknown channel must fall back to Main");
        Assert(LauncherConfig.FindChannelOrDefault(null).Folder == "main", "null channel must fall back to Main");
    }

    private static void TestMainChannelSelection()
    {
        ReleaseChannel main = LauncherConfig.DefaultChannel;
        var now = DateTimeOffset.UtcNow;
        var releases = new List<GitHubRelease>
        {
            new()
            {
                TagName = "evade-2026.12.28-2",
                Prerelease = true,
                PublishedAt = now.AddMinutes(10),
                Assets = new() { new() { Id = 1, Name = "PotassiumWarriors-Evade-Windows-x64.zip" } },
            },
            new()
            {
                // Even if an evade-* release was mistakenly published without --prerelease, Main must ignore it.
                TagName = "EVADE-2026.12.28-1",
                Prerelease = false,
                PublishedAt = now.AddMinutes(9),
                Assets = new() { new() { Id = 2, Name = "PotassiumWarriors-Evade-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "V2.3-rc1",
                Prerelease = true,
                PublishedAt = now.AddMinutes(8),
                Assets = new() { new() { Id = 3, Name = "Potassium-Warriors-V2.3-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "launcher-v1.1.0",
                PublishedAt = now.AddMinutes(7),
                Assets = new() { new() { Id = 4, Name = "PotassiumLauncher.exe" } },
            },
            new()
            {
                TagName = "V2.4",
                Draft = true,
                PublishedAt = now.AddMinutes(6),
                Assets = new() { new() { Id = 5, Name = "Potassium-Warriors-V2.4-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "V2.1",
                PublishedAt = now.AddMinutes(5),
                Assets = new() { new() { Id = 6, Name = "Potassium-Warriors-V2.1-Windows-x64.zip" } },
            },
        };

        GitHubRelease? chosen = ReleaseSelector.SelectLatestGameRelease(releases, main);
        Assert(chosen != null && chosen.TagName == "V2.1",
            $"Main channel should select V2.1, got {chosen?.TagName}");

        // Verify adding a future channel automatically excludes its prefix from Main.
        var extendedChannels = new ReleaseChannel[]
        {
            main,
            LauncherConfig.FindChannelOrDefault("evade"),
            new("Beta", TagPrefix: "beta-", AllowPrerelease: true, Folder: "beta"),
        };
        var betaRelease = new GitHubRelease { TagName = "beta-1", Prerelease = false, PublishedAt = now.AddMinutes(20) };
        Assert(!ReleaseSelector.IsReleaseInChannel(betaRelease, main, extendedChannels),
            "Main must automatically exclude newly defined prefixed channels");
    }

    private static void TestEvadeChannelSelection()
    {
        ReleaseChannel evade = LauncherConfig.FindChannelOrDefault("evade");
        var now = DateTimeOffset.UtcNow;
        var releases = new List<GitHubRelease>
        {
            new()
            {
                TagName = "V3.0",
                Prerelease = false,
                PublishedAt = now.AddMinutes(20),
                Assets = new() { new() { Id = 1, Name = "Potassium-Warriors-V3.0-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "evade-2026.12.29-draft",
                Draft = true,
                Prerelease = true,
                PublishedAt = now.AddMinutes(15),
                Assets = new() { new() { Id = 2, Name = "PotassiumWarriors-Evade-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "EVADE-2026.12.28-2",
                Prerelease = true,
                PublishedAt = now.AddMinutes(10),
                Assets = new() { new() { Id = 3, Name = "PotassiumWarriors-Evade-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "evade-2026.12.28-1",
                Prerelease = true,
                PublishedAt = now.AddMinutes(5),
                Assets = new() { new() { Id = 4, Name = "PotassiumWarriors-Evade-Windows-x64.zip" } },
            },
            new()
            {
                TagName = "evade-2026.12.28-3-no-zip",
                Prerelease = true,
                PublishedAt = now.AddMinutes(12),
                Assets = new() { new() { Id = 5, Name = "notes.txt" } },
            },
        };

        GitHubRelease? chosen = ReleaseSelector.SelectLatestGameRelease(releases, evade);
        Assert(chosen != null && chosen.TagName == "EVADE-2026.12.28-2",
            $"Evade channel should select newest evade-* prerelease with Windows zip (EVADE-2026.12.28-2), got {chosen?.TagName}");

        GitHubAsset? asset = ReleaseSelector.SelectWindowsAsset(chosen!.Assets);
        Assert(asset != null && asset.Id == 3, "Evade channel must pick Windows-x64.zip asset");
    }

    private static async Task TestEmptyChannelAsync()
    {
        ReleaseChannel main = LauncherConfig.DefaultChannel;
        ReleaseChannel evade = LauncherConfig.FindChannelOrDefault("evade");

        var onlyMain = new List<GitHubRelease>
        {
            new()
            {
                TagName = "V2.1",
                PublishedAt = DateTimeOffset.UtcNow,
                Assets = new() { new() { Id = 10, Name = "Potassium-Warriors-V2.1-Windows-x64.zip" } },
            },
        };

        Assert(ReleaseSelector.SelectLatestGameRelease(onlyMain, evade) == null,
            "Evade selection must return null when no evade-* releases exist");

        Assert(ReleaseSelector.EvaluateGameUpdateStatus(null, false, null, null, checkSucceeded: true) == UpdateStatus.NoBuildsPublished,
            "succeeded check with null release must return NoBuildsPublished when not installed");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(new InstalledGameState { TagName = "evade-1" }, true, null, null, checkSucceeded: true) == UpdateStatus.NoBuildsPublished,
            "succeeded check with null release must return NoBuildsPublished even when a local build is installed");
        Assert(ReleaseSelector.EvaluateGameUpdateStatus(null, false, null, null, checkSucceeded: false) == UpdateStatus.CheckFailed,
            "failed check with null release must still return CheckFailed");

        string releasesJson = """
            [
              {
                "id": 1,
                "tag_name": "V2.1",
                "name": "Potassium Warriors V2.1",
                "draft": false,
                "prerelease": false,
                "published_at": "2026-12-20T00:00:00Z",
                "assets": [
                  { "id": 100, "name": "Potassium-Warriors-V2.1-Windows-x64.zip", "size": 12345 }
                ]
              }
            ]
            """;

        var apiHandler = new MockGitHubApiHandler(releasesJson);
        using var http = new HttpClient(apiHandler);
        using var client = new GitHubReleasesClient(http);

        ReleaseCheckResult evadeResult = await client.CheckForUpdatesAsync(evade);
        Assert(evadeResult.Succeeded && evadeResult.GameRelease == null && evadeResult.GameAsset == null,
            "Evade check must succeed with null GameRelease when no evade-* builds are published");
        Assert(!apiHandler.RequestedLatestEndpoint,
            "Evade check must NOT fall back to /releases/latest");

        ReleaseCheckResult mainResult = await client.CheckForUpdatesAsync(main);
        Assert(mainResult.Succeeded && mainResult.GameRelease?.TagName == "V2.1" && mainResult.GameAsset?.Id == 100,
            "Main check must return V2.1 from the same releases list");
    }

    private static void TestPerChannelPaths()
    {
        string root = Path.Combine(Path.GetTempPath(), "PotassiumWarriorsTestRoot");
        ReleaseChannel main = LauncherConfig.DefaultChannel;
        ReleaseChannel evade = LauncherConfig.FindChannelOrDefault("evade");

        Assert(LauncherConfig.GetChannelGameDirectory(root, main) == Path.Combine(root, "channels", "main", "game"),
            "Main game dir must be channels/main/game");
        Assert(LauncherConfig.GetChannelInstalledStatePath(root, main) == Path.Combine(root, "channels", "main", "installed.json"),
            "Main state path must be channels/main/installed.json");
        Assert(LauncherConfig.GetChannelGameDirectory(root, evade) == Path.Combine(root, "channels", "evade", "game"),
            "Evade game dir must be channels/evade/game");
        Assert(LauncherConfig.GetChannelInstalledStatePath(root, evade) == Path.Combine(root, "channels", "evade", "installed.json"),
            "Evade state path must be channels/evade/installed.json");
        Assert(LauncherConfig.GetSettingsPath(root) == Path.Combine(root, "settings.json"),
            "settings path must be settings.json under install root");
    }

    private static async Task TestSideBySideChannelInstallsAsync()
    {
        string temp = CreateTempDir();
        try
        {
            ReleaseChannel main = LauncherConfig.DefaultChannel;
            ReleaseChannel evade = LauncherConfig.FindChannelOrDefault("evade");
            string mainRoot = LauncherConfig.GetChannelRoot(temp, main);
            string evadeRoot = LauncherConfig.GetChannelRoot(temp, evade);

            byte[] mainZip = CreateMockGameZip("BananaShooter2.exe", "MAIN-V2.1");
            byte[] evadeZip1 = CreateMockGameZip("BananaShooter2.exe", "EVADE-1");
            byte[] evadeZip2 = CreateMockGameZip("BananaShooter2.exe", "EVADE-2");

            using var http = new HttpClient(new MockBinaryHandler(new Dictionary<string, byte[]>
            {
                ["https://example.test/main.zip"] = mainZip,
                ["https://example.test/evade1.zip"] = evadeZip1,
                ["https://example.test/evade2.zip"] = evadeZip2,
            }));
            using var service = new DownloadAndInstallService(http);

            await service.DownloadAndInstallAsync(
                mainRoot,
                new GitHubRelease { TagName = "V2.1" },
                new GitHubAsset { Id = 10, Name = "Potassium-Warriors-V2.1-Windows-x64.zip", Size = mainZip.Length, BrowserDownloadUrl = "https://example.test/main.zip" });

            await service.DownloadAndInstallAsync(
                evadeRoot,
                new GitHubRelease { TagName = "evade-2026.12.28-1", Prerelease = true },
                new GitHubAsset { Id = 20, Name = "PotassiumWarriors-Evade-Windows-x64.zip", Size = evadeZip1.Length, BrowserDownloadUrl = "https://example.test/evade1.zip" });

            await service.DownloadAndInstallAsync(
                evadeRoot,
                new GitHubRelease { TagName = "evade-2026.12.28-2", Prerelease = true },
                new GitHubAsset { Id = 21, Name = "PotassiumWarriors-Evade-Windows-x64.zip", Size = evadeZip2.Length, BrowserDownloadUrl = "https://example.test/evade2.zip" });

            string? mainExe = GamePathFinder.FindGameExecutable(LauncherConfig.GetChannelGameDirectory(temp, main));
            string? evadeExe = GamePathFinder.FindGameExecutable(LauncherConfig.GetChannelGameDirectory(temp, evade));

            Assert(mainExe != null && File.ReadAllText(mainExe) == "MAIN-V2.1",
                "Main install must remain untouched after installing and updating Evade");
            Assert(evadeExe != null && File.ReadAllText(evadeExe) == "EVADE-2",
                "Evade install must be updated to EVADE-2");
            Assert(InstalledStateStore.Load(mainRoot)?.TagName == "V2.1",
                "Main installed.json must still track V2.1");
            Assert(InstalledStateStore.Load(evadeRoot)?.TagName == "evade-2026.12.28-2",
                "Evade installed.json must track evade-2026.12.28-2");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestLegacyMigrationMove()
    {
        string temp = CreateTempDir();
        try
        {
            string legacyGameDir = LauncherConfig.GetGameDirectory(temp);
            string dataSubDir = Path.Combine(legacyGameDir, "BananaShooter2_Data");
            Directory.CreateDirectory(dataSubDir);
            File.WriteAllText(Path.Combine(legacyGameDir, "BananaShooter2.exe"), "LEGACY-V2.1");
            File.WriteAllText(Path.Combine(dataSubDir, "level0"), "DATA-PAYLOAD");
            InstalledStateStore.SaveAtomic(temp, new InstalledGameState { TagName = "V2.1", AssetId = 42 });

            LegacyMigrationResult result = LegacyInstallMigrator.MigrateIfNeeded(temp);
            Assert(result.Outcome == LegacyMigrationOutcome.Migrated,
                $"expected Migrated outcome, got {result.Outcome} ({result.ErrorMessage})");

            // Must be a MOVE, not a copy: legacy root paths should be gone.
            Assert(!Directory.Exists(legacyGameDir), "legacy game/ directory must be moved, not copied");
            Assert(!File.Exists(LauncherConfig.GetInstalledStatePath(temp)), "legacy installed.json must be moved, not copied");

            ReleaseChannel main = LauncherConfig.DefaultChannel;
            string mainGameDir = LauncherConfig.GetChannelGameDirectory(temp, main);
            string mainRoot = LauncherConfig.GetChannelRoot(temp, main);
            Assert(File.ReadAllText(Path.Combine(mainGameDir, "BananaShooter2.exe")) == "LEGACY-V2.1",
                "migrated Main executable must preserve payload");
            Assert(File.ReadAllText(Path.Combine(mainGameDir, "BananaShooter2_Data", "level0")) == "DATA-PAYLOAD",
                "migrated subdirectories must be preserved");
            Assert(InstalledStateStore.Load(mainRoot)?.TagName == "V2.1" && InstalledStateStore.Load(mainRoot)?.AssetId == 42,
                "migrated Main installed.json must preserve metadata");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestLegacyMigrationIdempotentAndResume()
    {
        string temp = CreateTempDir();
        try
        {
            ReleaseChannel main = LauncherConfig.DefaultChannel;
            string mainRoot = LauncherConfig.GetChannelRoot(temp, main);
            string mainGameDir = LauncherConfig.GetChannelGameDirectory(temp, main);
            Directory.CreateDirectory(mainGameDir);
            File.WriteAllText(Path.Combine(mainGameDir, "BananaShooter2.exe"), "NEW-MAIN");

            // Partial resume: main/game exists without installed.json, and legacy installed.json still exists (no legacy game/).
            InstalledStateStore.SaveAtomic(temp, new InstalledGameState { TagName = "V2.1", AssetId = 77 });
            LegacyMigrationResult resumed = LegacyInstallMigrator.MigrateIfNeeded(temp);
            Assert(resumed.Outcome == LegacyMigrationOutcome.Migrated,
                $"expected resumed migration for orphaned state file, got {resumed.Outcome}");
            Assert(InstalledStateStore.Load(mainRoot)?.AssetId == 77, "resumed migration must move installed.json");
            Assert(!File.Exists(LauncherConfig.GetInstalledStatePath(temp)), "legacy installed.json must be moved on resume");

            // Already migrated: if a legacy game/ somehow exists alongside channels/main/game, do NOT overwrite Main.
            string legacyGameDir = LauncherConfig.GetGameDirectory(temp);
            Directory.CreateDirectory(legacyGameDir);
            File.WriteAllText(Path.Combine(legacyGameDir, "BananaShooter2.exe"), "STALE-LEGACY");
            LegacyMigrationResult skipped = LegacyInstallMigrator.MigrateIfNeeded(temp);
            Assert(skipped.Outcome == LegacyMigrationOutcome.AlreadyMigrated,
                $"expected AlreadyMigrated when channels/main/game exists, got {skipped.Outcome}");
            Assert(File.ReadAllText(Path.Combine(mainGameDir, "BananaShooter2.exe")) == "NEW-MAIN",
                "existing Main install must never be overwritten by legacy migration");

            // Legacy game/ without installed.json still migrates cleanly.
            string tempNoState = CreateTempDir();
            try
            {
                string noStateLegacyGame = LauncherConfig.GetGameDirectory(tempNoState);
                Directory.CreateDirectory(noStateLegacyGame);
                File.WriteAllText(Path.Combine(noStateLegacyGame, "BananaShooter2.exe"), "NO-STATE");
                LegacyMigrationResult r = LegacyInstallMigrator.MigrateIfNeeded(tempNoState);
                Assert(r.Outcome == LegacyMigrationOutcome.Migrated, "legacy game/ without installed.json must still migrate");
                Assert(!Directory.Exists(noStateLegacyGame), "legacy game/ must be moved");
                Assert(File.ReadAllText(Path.Combine(LauncherConfig.GetChannelGameDirectory(tempNoState, main), "BananaShooter2.exe")) == "NO-STATE",
                    "migrated game/ without installed.json must keep executable");
            }
            finally
            {
                Directory.Delete(tempNoState, recursive: true);
            }
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestLegacyMigrationFailureSafeFallback()
    {
        string temp = CreateTempDir();
        try
        {
            string legacyGameDir = LauncherConfig.GetGameDirectory(temp);
            Directory.CreateDirectory(legacyGameDir);
            File.WriteAllText(Path.Combine(legacyGameDir, "BananaShooter2.exe"), "LOCKED-GAME");
            InstalledStateStore.SaveAtomic(temp, new InstalledGameState { TagName = "V2.1", AssetId = 88 });

            // 1. Directory move fails (e.g. game is running / file locked): must not throw and must leave legacy intact.
            LegacyMigrationResult failedDirMove = LegacyInstallMigrator.MigrateIfNeeded(
                temp,
                moveDirectory: (_, _) => throw new IOException("Simulated file lock"),
                moveFile: File.Move);

            Assert(failedDirMove.Outcome == LegacyMigrationOutcome.Failed,
                "failing directory move must return Failed without throwing");
            Assert(File.ReadAllText(Path.Combine(legacyGameDir, "BananaShooter2.exe")) == "LOCKED-GAME",
                "legacy game/ must remain intact after failed migration");
            Assert(InstalledStateStore.Load(temp)?.AssetId == 88,
                "legacy installed.json must remain intact after failed migration");

            // 2. Directory move succeeds, state move fails, and state copy also fails (obstructed target): must roll back game/ move!
            ReleaseChannel main = LauncherConfig.DefaultChannel;
            string mainStatePath = LauncherConfig.GetChannelInstalledStatePath(temp, main);
            Directory.CreateDirectory(mainStatePath); // Directory at file path forces File.Copy to throw too.

            LegacyMigrationResult rolledBack = LegacyInstallMigrator.MigrateIfNeeded(
                temp,
                moveDirectory: Directory.Move,
                moveFile: (_, _) => throw new IOException("Simulated state file lock"));

            Assert(rolledBack.Outcome == LegacyMigrationOutcome.Failed,
                "unrecoverable state transfer failure must return Failed");
            Assert(File.ReadAllText(Path.Combine(legacyGameDir, "BananaShooter2.exe")) == "LOCKED-GAME",
                "rollback must restore legacy game/ directory when state transfer fails completely");
            Assert(!Directory.Exists(LauncherConfig.GetChannelGameDirectory(temp, main)),
                "rolled-back channels/main/game must not remain behind");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestSettingsPersistence()
    {
        string temp = CreateTempDir();
        try
        {
            // Missing settings.json -> defaults to Main
            Assert(LauncherSettingsStore.LoadSelectedChannel(temp).Folder == "main",
                "missing settings.json must default to Main");

            // Save Evade and reload
            ReleaseChannel evade = LauncherConfig.FindChannelOrDefault("evade");
            LauncherSettingsStore.SaveSelectedChannel(temp, evade);
            Assert(File.Exists(LauncherConfig.GetSettingsPath(temp)), "settings.json must be written under install root");
            Assert(LauncherSettingsStore.LoadSelectedChannel(temp).Folder == "evade",
                "settings.json must persist Evade channel");

            // Switch back to Main and reload
            LauncherSettingsStore.SaveSelectedChannel(temp, LauncherConfig.DefaultChannel);
            Assert(LauncherSettingsStore.LoadSelectedChannel(temp).Folder == "main",
                "settings.json must persist switch back to Main");

            // Corrupt JSON falls back cleanly to Main
            File.WriteAllText(LauncherConfig.GetSettingsPath(temp), "{ not valid json !!!");
            Assert(LauncherSettingsStore.LoadSelectedChannel(temp).Folder == "main",
                "corrupt settings.json must fall back safely to Main");

            // Unknown channel falls back cleanly to Main
            LauncherSettingsStore.SaveAtomic(temp, new LauncherSettings { SelectedChannel = "retired-channel" });
            Assert(LauncherSettingsStore.LoadSelectedChannel(temp).Folder == "main",
                "unknown channel in settings.json must fall back safely to Main");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static byte[] CreateMockGameZip(string entryPath, string content)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryPath);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(content);
        }

        return ms.ToArray();
    }

    private static string CreateTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "potassium-launcher-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private sealed class MockBinaryHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, byte[]> _files;
        private readonly bool _supportRanges;

        public long? LastRequestedRangeFrom { get; private set; }

        public MockBinaryHandler(Dictionary<string, byte[]> files, bool supportRanges = true)
        {
            _files = files;
            _supportRanges = supportRanges;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            if (!_files.TryGetValue(url, out byte[]? data))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            RangeItemHeaderValue? range = request.Headers.Range?.Ranges.FirstOrDefault();
            if (range?.From != null)
            {
                LastRequestedRangeFrom = range.From.Value;
                if (_supportRanges)
                {
                    long from = range.From.Value;
                    if (from >= data.Length)
                    {
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable));
                    }

                    byte[] slice = data[(int)from..];
                    var partial = new HttpResponseMessage(HttpStatusCode.PartialContent)
                    {
                        Content = new ByteArrayContent(slice),
                    };
                    partial.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, data.Length - 1, data.Length);
                    return Task.FromResult(partial);
                }
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(data),
            });
        }
    }

    private sealed class MockGitHubApiHandler : HttpMessageHandler
    {
        private readonly string _releasesListJson;

        public bool RequestedLatestEndpoint { get; private set; }

        public MockGitHubApiHandler(string releasesListJson)
        {
            _releasesListJson = releasesListJson;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            if (url.EndsWith("/releases/latest", StringComparison.OrdinalIgnoreCase))
            {
                RequestedLatestEndpoint = true;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_releasesListJson, System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}
