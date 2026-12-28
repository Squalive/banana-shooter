namespace PotassiumLauncher.Core;

/// <summary>
/// Central configuration constants for the Potassium Warriors Windows auto-update launcher.
/// Edit these constants to point the launcher at another fork, repository, or asset naming pattern.
/// </summary>
public static class LauncherConfig
{
    public const string RepoOwner = "MikeY10002";
    public const string RepoName = "potassium-warriors";

    // Asset selection rules (case-insensitive):
    // 1. Prefer any asset ending with PrimaryAssetSuffix (e.g. "Potassium-Warriors-V2.1-Windows-x64.zip").
    // 2. Fallback: any asset whose name contains FallbackAssetContains and ends with FallbackAssetSuffix.
    public const string PrimaryAssetSuffix = "Windows-x64.zip";
    public const string FallbackAssetContains = "Windows";
    public const string FallbackAssetSuffix = ".zip";

    public const string GameExecutableName = "BananaShooter2.exe";

    // Launcher self-update release convention (normal game update lookup ignores these tags).
    public const string LauncherTagPrefix = "launcher-v";
    public const string LauncherAssetName = "PotassiumLauncher.exe";
    public const string CurrentLauncherVersion = "1.0.0";

    public const string WindowTitle = "Potassium Warriors Launcher";
    public const string UserAgent = "PotassiumWarriorsLauncher/1.0 (+https://github.com/MikeY10002/potassium-warriors)";

    public const string InstallRootFolderName = "PotassiumWarriors";
    public const string GameFolderName = "game";
    public const string DownloadsFolderName = "downloads";
    public const string StagingFolderName = "staging";
    public const string InstalledStateFileName = "installed.json";

    public static string ReleasesListUrl =>
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases?per_page=25";

    public static string LatestReleaseUrl =>
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";

    public static string ReleasesPageUrl =>
        $"https://github.com/{RepoOwner}/{RepoName}/releases";

    public static string GetDefaultInstallRoot()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = AppContext.BaseDirectory;
        }

        return Path.Combine(localAppData, InstallRootFolderName);
    }

    public static string GetGameDirectory(string installRoot) =>
        Path.Combine(installRoot, GameFolderName);

    public static string GetInstalledStatePath(string installRoot) =>
        Path.Combine(installRoot, InstalledStateFileName);

    public static string GetDownloadsDirectory(string installRoot) =>
        Path.Combine(installRoot, DownloadsFolderName);

    public static string GetStagingDirectory(string installRoot) =>
        Path.Combine(installRoot, StagingFolderName);
}
