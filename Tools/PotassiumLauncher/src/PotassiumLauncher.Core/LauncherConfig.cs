namespace PotassiumLauncher.Core;

/// <summary>
/// Definition of a selectable game release channel.
/// Adding a new channel is a single entry in <see cref="LauncherConfig.Channels"/>.
/// </summary>
public sealed record ReleaseChannel(
    string Name,
    string? TagPrefix,
    bool AllowPrerelease,
    string Folder)
{
    public override string ToString() => Name;
}

/// <summary>
/// Central configuration constants for the Potassium Warriors Windows auto-update launcher.
/// Edit these constants to point the launcher at another fork, repository, or asset naming pattern.
/// </summary>
public static class LauncherConfig
{
    public const string RepoOwner = "MikeY10002";
    public const string RepoName = "potassium-warriors";

    // Release channels shown in the "Version" dropdown (first entry is the default).
    // Add a new channel in one line: Name, TagPrefix (null = default/unprefixed), AllowPrerelease, Folder.
    public static readonly IReadOnlyList<ReleaseChannel> Channels = new ReleaseChannel[]
    {
        new("Main", TagPrefix: null, AllowPrerelease: false, Folder: "main"),
        new("Evade", TagPrefix: "evade-", AllowPrerelease: true, Folder: "evade"),
    };

    public static ReleaseChannel DefaultChannel => Channels[0];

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
    public const string CurrentLauncherVersion = "1.1.0";

    public const string WindowTitle = "Potassium Warriors Launcher";
    public const string UserAgent = "PotassiumWarriorsLauncher/1.1 (+https://github.com/MikeY10002/potassium-warriors)";

    public const string InstallRootFolderName = "PotassiumWarriors";
    public const string ChannelsFolderName = "channels";
    public const string GameFolderName = "game";
    public const string DownloadsFolderName = "downloads";
    public const string StagingFolderName = "staging";
    public const string InstalledStateFileName = "installed.json";
    public const string SettingsFileName = "settings.json";

    public static string ReleasesListUrl =>
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases?per_page=100";

    public static string LatestReleaseUrl =>
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";

    public static string ReleasesPageUrl =>
        $"https://github.com/{RepoOwner}/{RepoName}/releases";

    public static ReleaseChannel FindChannelOrDefault(string? nameOrFolder)
    {
        if (string.IsNullOrWhiteSpace(nameOrFolder))
        {
            return DefaultChannel;
        }

        string trimmed = nameOrFolder.Trim();
        foreach (ReleaseChannel channel in Channels)
        {
            if (string.Equals(channel.Folder, trimmed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(channel.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return channel;
            }
        }

        return DefaultChannel;
    }

    public static string GetDefaultInstallRoot()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = AppContext.BaseDirectory;
        }

        return Path.Combine(localAppData, InstallRootFolderName);
    }

    public static string GetSettingsPath(string installRoot) =>
        Path.Combine(installRoot, SettingsFileName);

    public static string GetChannelsDirectory(string installRoot) =>
        Path.Combine(installRoot, ChannelsFolderName);

    public static string GetChannelRoot(string installRoot, ReleaseChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        return Path.Combine(installRoot, ChannelsFolderName, channel.Folder);
    }

    public static string GetChannelGameDirectory(string installRoot, ReleaseChannel channel) =>
        Path.Combine(GetChannelRoot(installRoot, channel), GameFolderName);

    public static string GetChannelInstalledStatePath(string installRoot, ReleaseChannel channel) =>
        Path.Combine(GetChannelRoot(installRoot, channel), InstalledStateFileName);

    public static string GetGameDirectory(string installRoot) =>
        Path.Combine(installRoot, GameFolderName);

    public static string GetInstalledStatePath(string installRoot) =>
        Path.Combine(installRoot, InstalledStateFileName);

    public static string GetDownloadsDirectory(string installRoot) =>
        Path.Combine(installRoot, DownloadsFolderName);

    public static string GetStagingDirectory(string installRoot) =>
        Path.Combine(installRoot, StagingFolderName);
}
