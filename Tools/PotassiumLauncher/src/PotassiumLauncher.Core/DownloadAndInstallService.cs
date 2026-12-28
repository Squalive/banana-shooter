using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace PotassiumLauncher.Core;

public sealed class DownloadAndInstallService : IDisposable
{
    private const int DownloadBufferBytes = 128 * 1024;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public DownloadAndInstallService(HttpClient? httpClient = null)
    {
        if (httpClient != null)
        {
            _http = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
            };
            _http = new HttpClient(handler)
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd(LauncherConfig.UserAgent);
            _ownsHttpClient = true;
        }
    }

    /// <summary>
    /// Downloads (with resume support), verifies size + optional SHA-256 digest, extracts to a staging folder,
    /// locates BananaShooter2.exe, and atomically swaps the new build into game\ (rolling back on any failure).
    /// </summary>
    public async Task<InstalledGameState> DownloadAndInstallAsync(
        string installRoot,
        GitHubRelease release,
        GitHubAsset asset,
        IProgress<DownloadProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (release == null)
        {
            throw new ArgumentNullException(nameof(release));
        }

        if (asset == null)
        {
            throw new ArgumentNullException(nameof(asset));
        }

        if (string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
        {
            throw new InvalidOperationException("Release asset is missing a download URL.");
        }

        Directory.CreateDirectory(installRoot);
        string downloadsDir = LauncherConfig.GetDownloadsDirectory(installRoot);
        string stagingRoot = LauncherConfig.GetStagingDirectory(installRoot);
        string gameDir = LauncherConfig.GetGameDirectory(installRoot);
        Directory.CreateDirectory(downloadsDir);
        Directory.CreateDirectory(stagingRoot);

        CleanupStaleDownloads(downloadsDir, asset.Id);
        CleanupStaleStaging(stagingRoot);

        string partFilePath = Path.Combine(downloadsDir, $"release-{asset.Id}.zip.part");

        // 1. Download (or resume existing .part file for this exact asset ID)
        await DownloadFileWithResumeAsync(
            asset.BrowserDownloadUrl,
            partFilePath,
            asset.Size,
            progress,
            cancellationToken);

        // 2. Verify size and optional GitHub SHA-256 digest. Delete corrupt .part so Retry downloads cleanly.
        progress?.Report(new DownloadProgressReport(
            InstallPhase.Verifying,
            asset.Size,
            asset.Size,
            0,
            "Verifying download integrity..."));

        try
        {
            await VerifyFileAsync(partFilePath, asset.Size, asset.Digest, cancellationToken);
        }
        catch
        {
            TryDeleteFile(partFilePath);
            throw;
        }

        // 3. Extract safely to an isolated staging directory
        string runStagingDir = Path.Combine(stagingRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(runStagingDir);

        try
        {
            await ExtractZipSafelyAsync(partFilePath, runStagingDir, progress, cancellationToken);

            // 4. Verify BananaShooter2.exe exists inside the extracted tree before touching game\
            string? stagedExe = GamePathFinder.FindGameExecutable(runStagingDir, LauncherConfig.GameExecutableName);
            if (string.IsNullOrEmpty(stagedExe))
            {
                throw new InvalidOperationException(
                    $"Downloaded archive does not contain {LauncherConfig.GameExecutableName}. Your existing installation was kept untouched.");
            }

            string payloadRoot = GamePathFinder.ResolvePayloadRoot(runStagingDir, stagedExe);
            string exeRelativePath = Path.GetRelativePath(payloadRoot, stagedExe);

            // 5. Refuse to swap while the game executable is running from game\
            if (IsGameRunningFromDirectory(gameDir))
            {
                throw new InvalidOperationException(
                    $"{LauncherConfig.GameExecutableName} is currently running. Close the game and click Retry.");
            }

            progress?.Report(new DownloadProgressReport(
                InstallPhase.Installing,
                1,
                1,
                0,
                "Installing update..."));

            // 6. Atomic-ish swap: move existing game\ -> backup, move payloadRoot -> game\, save installed.json, delete backup
            InstalledGameState newState = new()
            {
                TagName = release.TagName,
                ReleaseName = string.IsNullOrWhiteSpace(release.Name) ? release.TagName : release.Name,
                AssetId = asset.Id,
                AssetName = asset.Name,
                AssetSize = asset.Size,
                AssetDigest = asset.Digest,
                InstalledAtUtc = DateTimeOffset.UtcNow,
                ExecutableRelativePath = exeRelativePath,
            };

            SwapIntoGameDirectoryWithRollback(installRoot, payloadRoot, gameDir, newState);

            // 7. Clean up temp zip and staging wrapper
            TryDeleteFile(partFilePath);
            TryDeleteDirectory(runStagingDir);

            progress?.Report(new DownloadProgressReport(
                InstallPhase.Complete,
                1,
                1,
                0,
                $"Installed {newState.TagName}. Ready to play!"));

            return newState;
        }
        catch
        {
            TryDeleteDirectory(runStagingDir);
            throw;
        }
    }

    public async Task DownloadFileWithResumeAsync(
        string url,
        string destinationPath,
        long expectedSize,
        IProgress<DownloadProgressReport>? progress,
        CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            long existingBytes = 0;
            if (File.Exists(destinationPath))
            {
                existingBytes = new FileInfo(destinationPath).Length;
                if (expectedSize > 0 && existingBytes == expectedSize)
                {
                    progress?.Report(new DownloadProgressReport(
                        InstallPhase.Downloading,
                        existingBytes,
                        expectedSize,
                        0,
                        FormatDownloadStatus(existingBytes, expectedSize, 0)));
                    return;
                }

                if (expectedSize > 0 && existingBytes > expectedSize)
                {
                    TryDeleteFile(destinationPath);
                    existingBytes = 0;
                }
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            bool requestedRange = existingBytes > 0;
            if (requestedRange)
            {
                request.Headers.Range = new RangeHeaderValue(existingBytes, null);
            }

            using HttpResponseMessage response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (requestedRange && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                TryDeleteFile(destinationPath);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Download failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
            }

            bool canAppend = requestedRange
                && response.StatusCode == HttpStatusCode.PartialContent
                && response.Content.Headers.ContentRange?.From == existingBytes;

            long startOffset = canAppend ? existingBytes : 0;
            long totalBytes = expectedSize > 0
                ? expectedSize
                : (response.Content.Headers.ContentRange?.Length
                    ?? (response.Content.Headers.ContentLength.HasValue
                        ? startOffset + response.Content.Headers.ContentLength.Value
                        : 0));

            FileMode fileMode = canAppend ? FileMode.Append : FileMode.Create;

            await using Stream networkStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(
                destinationPath,
                fileMode,
                FileAccess.Write,
                FileShare.None,
                DownloadBufferBytes,
                useAsync: true);

            byte[] buffer = new byte[DownloadBufferBytes];
            long totalDownloaded = startOffset;
            long windowBytes = 0;
            double smoothedSpeed = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();
            TimeSpan lastReportAt = TimeSpan.Zero;

            progress?.Report(new DownloadProgressReport(
                InstallPhase.Downloading,
                totalDownloaded,
                totalBytes,
                0,
                FormatDownloadStatus(totalDownloaded, totalBytes, 0)));

            while (true)
            {
                int bytesRead = await networkStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                if (bytesRead == 0)
                {
                    break;
                }

                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                totalDownloaded += bytesRead;
                windowBytes += bytesRead;

                TimeSpan now = stopwatch.Elapsed;
                double deltaSeconds = (now - lastReportAt).TotalSeconds;
                if (deltaSeconds >= 0.15)
                {
                    double instantSpeed = windowBytes / deltaSeconds;
                    smoothedSpeed = smoothedSpeed <= 0
                        ? instantSpeed
                        : (smoothedSpeed * 0.65) + (instantSpeed * 0.35);
                    windowBytes = 0;
                    lastReportAt = now;

                    progress?.Report(new DownloadProgressReport(
                        InstallPhase.Downloading,
                        totalDownloaded,
                        totalBytes,
                        smoothedSpeed,
                        FormatDownloadStatus(totalDownloaded, totalBytes, smoothedSpeed)));
                }
            }

            await fileStream.FlushAsync(cancellationToken);
            progress?.Report(new DownloadProgressReport(
                InstallPhase.Downloading,
                totalDownloaded,
                totalBytes > 0 ? totalBytes : totalDownloaded,
                smoothedSpeed,
                FormatDownloadStatus(totalDownloaded, totalBytes > 0 ? totalBytes : totalDownloaded, smoothedSpeed)));
            return;
        }

        throw new IOException("Could not resume or restart the download cleanly.");
    }

    public static async Task VerifyFileAsync(
        string filePath,
        long expectedSize,
        string? expectedDigest,
        CancellationToken cancellationToken = default)
    {
        var info = new FileInfo(filePath);
        if (!info.Exists)
        {
            throw new FileNotFoundException("Downloaded file is missing.", filePath);
        }

        if (expectedSize > 0 && info.Length != expectedSize)
        {
            throw new InvalidDataException(
                $"Downloaded size mismatch: expected {expectedSize:N0} bytes, got {info.Length:N0} bytes.");
        }

        string? expectedSha256 = ReleaseSelector.TryParseSha256Digest(expectedDigest);
        if (expectedSha256 != null)
        {
            await using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                DownloadBufferBytes,
                useAsync: true);
            byte[] hashBytes = await SHA256.HashDataAsync(stream, cancellationToken);
            string actualSha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
            if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"SHA-256 verification failed (expected {expectedSha256[..12]}..., got {actualSha256[..12]}...).");
            }
        }
    }

    public static Task ExtractZipSafelyAsync(
        string zipPath,
        string destinationDirectory,
        IProgress<DownloadProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            Directory.CreateDirectory(destinationDirectory);
            string destRoot = Path.GetFullPath(destinationDirectory);
            if (!destRoot.EndsWith(Path.DirectorySeparatorChar))
            {
                destRoot += Path.DirectorySeparatorChar;
            }

            using ZipArchive archive = ZipFile.OpenRead(zipPath);
            int totalEntries = Math.Max(1, archive.Entries.Count);
            int processed = 0;

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string targetPath = Path.GetFullPath(Path.Combine(destRoot, entry.FullName));
                if (!targetPath.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Archive contains an unsafe path: {entry.FullName}");
                }

                if (string.IsNullOrEmpty(entry.Name) && (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')))
                {
                    Directory.CreateDirectory(targetPath);
                }
                else
                {
                    string? parentDir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }

                    entry.ExtractToFile(targetPath, overwrite: true);
                }

                processed++;
                if (processed == totalEntries || processed % 10 == 0)
                {
                    int pct = (int)Math.Round(processed * 100.0 / totalEntries);
                    progress?.Report(new DownloadProgressReport(
                        InstallPhase.Extracting,
                        processed,
                        totalEntries,
                        0,
                        $"Extracting game files... {pct}%"));
                }
            }
        }, cancellationToken);
    }

    /// <summary>
    /// Atomically-ish swaps payloadRoot into gameDir using a backup folder on the same volume,
    /// restoring the previous gameDir if anything fails.
    /// </summary>
    public static void SwapIntoGameDirectoryWithRollback(
        string installRoot,
        string payloadRoot,
        string gameDir,
        InstalledGameState newState)
    {
        string backupDir = Path.Combine(installRoot, $"game.backup.{Guid.NewGuid():N}");
        bool movedOldToBackup = false;
        bool movedNewToGame = false;

        try
        {
            if (Directory.Exists(gameDir))
            {
                Directory.Move(gameDir, backupDir);
                movedOldToBackup = true;
            }

            Directory.Move(payloadRoot, gameDir);
            movedNewToGame = true;

            InstalledStateStore.SaveAtomic(installRoot, newState);
        }
        catch
        {
            // Roll back so the user never ends up with a half-installed or deleted game.
            if (movedNewToGame && Directory.Exists(gameDir))
            {
                string failedDir = Path.Combine(installRoot, $"game.failed.{Guid.NewGuid():N}");
                try
                {
                    Directory.Move(gameDir, failedDir);
                    TryDeleteDirectory(failedDir);
                }
                catch
                {
                    TryDeleteDirectory(gameDir);
                }
            }

            if (movedOldToBackup && Directory.Exists(backupDir) && !Directory.Exists(gameDir))
            {
                try
                {
                    Directory.Move(backupDir, gameDir);
                }
                catch
                {
                    // Keep backupDir intact on disk if restore itself failed.
                }
            }

            throw;
        }

        if (movedOldToBackup)
        {
            TryDeleteDirectory(backupDir);
        }
    }

    /// <summary>
    /// Downloads a newer PotassiumLauncher.exe, verifies size + digest + PE header, and schedules
    /// a tiny cmd.exe swap after this process exits (Windows only).
    /// </summary>
    public async Task<string> DownloadLauncherSelfUpdateAsync(
        string installRoot,
        GitHubAsset launcherAsset,
        IProgress<DownloadProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string downloadsDir = LauncherConfig.GetDownloadsDirectory(installRoot);
        Directory.CreateDirectory(downloadsDir);
        string stagedExe = Path.Combine(downloadsDir, $"launcher-{launcherAsset.Id}.exe.new");
        TryDeleteFile(stagedExe);

        await DownloadFileWithResumeAsync(
            launcherAsset.BrowserDownloadUrl,
            stagedExe,
            launcherAsset.Size,
            progress,
            cancellationToken);

        progress?.Report(new DownloadProgressReport(
            InstallPhase.Verifying,
            launcherAsset.Size,
            launcherAsset.Size,
            0,
            "Verifying launcher update..."));

        try
        {
            await VerifyFileAsync(stagedExe, launcherAsset.Size, launcherAsset.Digest, cancellationToken);
            byte[] header = new byte[2];
            using (var fs = File.OpenRead(stagedExe))
            {
                if (fs.Read(header, 0, 2) < 2 || header[0] != (byte)'M' || header[1] != (byte)'Z')
                {
                    throw new InvalidDataException("Downloaded launcher file is not a valid Windows executable.");
                }
            }
        }
        catch
        {
            TryDeleteFile(stagedExe);
            throw;
        }

        return stagedExe;
    }

    public static void LaunchSelfUpdateSwapScript(string currentExePath, string downloadedNewExePath)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Launcher self-update swap is only supported on Windows.");
        }

        string scriptPath = Path.Combine(Path.GetTempPath(), $"potassium-launcher-update-{Guid.NewGuid():N}.cmd");
        string script =
            "@echo off\r\n"
            + "for /L %%i in (1,1,15) do (\r\n"
            + "  ping 127.0.0.1 -n 2 >nul\r\n"
            + $"  move /Y \"{downloadedNewExePath}\" \"{currentExePath}\" >nul 2>&1\r\n"
            + "  if not errorlevel 1 goto :relaunch\r\n"
            + ")\r\n"
            + ":relaunch\r\n"
            + $"start \"\" \"{currentExePath}\"\r\n"
            + "del \"%~f0\" >nul 2>&1\r\n";
        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
    }

    public static string FormatDownloadStatus(long downloadedBytes, long totalBytes, double bytesPerSecond)
    {
        double dlMb = downloadedBytes / (1024.0 * 1024.0);
        string speedPart = bytesPerSecond > 1024
            ? $"  ({bytesPerSecond / (1024.0 * 1024.0):F1} MB/s)"
            : string.Empty;

        if (totalBytes > 0)
        {
            double totalMb = totalBytes / (1024.0 * 1024.0);
            int pct = (int)Math.Clamp(Math.Round(downloadedBytes * 100.0 / totalBytes), 0, 100);
            return $"Downloading... {dlMb:F1} / {totalMb:F1} MB ({pct}%){speedPart}";
        }

        return $"Downloading... {dlMb:F1} MB{speedPart}";
    }

    private static bool IsGameRunningFromDirectory(string gameDir)
    {
        if (!Directory.Exists(gameDir))
        {
            return false;
        }

        string fullGameDir = Path.GetFullPath(gameDir);
        string processName = Path.GetFileNameWithoutExtension(LauncherConfig.GameExecutableName);
        try
        {
            foreach (Process proc in Process.GetProcessesByName(processName))
            {
                using (proc)
                {
                    try
                    {
                        string? procPath = proc.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(procPath)
                            && Path.GetFullPath(procPath).StartsWith(fullGameDir, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                    catch
                    {
                        // Ignore processes whose MainModule cannot be queried.
                    }
                }
            }
        }
        catch
        {
            // Ignore process enumeration issues on restricted platforms.
        }

        return false;
    }

    private static void CleanupStaleDownloads(string downloadsDir, long activeAssetId)
    {
        string activeName = $"release-{activeAssetId}.zip.part";
        try
        {
            foreach (string file in Directory.GetFiles(downloadsDir, "*.zip.part"))
            {
                if (!string.Equals(Path.GetFileName(file), activeName, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteFile(file);
                }
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private static void CleanupStaleStaging(string stagingRoot)
    {
        try
        {
            foreach (string dir in Directory.GetDirectories(stagingRoot))
            {
                TryDeleteDirectory(dir);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}
