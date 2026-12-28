using System.Text.Json.Serialization;

namespace PotassiumLauncher.Core;

public sealed class GitHubRelease
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("body")]
    public string Body { get; set; } = string.Empty;

    [JsonPropertyName("draft")]
    public bool Draft { get; set; }

    [JsonPropertyName("prerelease")]
    public bool Prerelease { get; set; }

    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; set; }

    [JsonPropertyName("published_at")]
    public DateTimeOffset? PublishedAt { get; set; }

    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; set; } = string.Empty;

    [JsonPropertyName("assets")]
    public List<GitHubAsset> Assets { get; set; } = new();
}

public sealed class GitHubAsset
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("digest")]
    public string? Digest { get; set; }

    [JsonPropertyName("browser_download_url")]
    public string BrowserDownloadUrl { get; set; } = string.Empty;

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;
}

public sealed class InstalledGameState
{
    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = string.Empty;

    [JsonPropertyName("release_name")]
    public string ReleaseName { get; set; } = string.Empty;

    [JsonPropertyName("asset_id")]
    public long AssetId { get; set; }

    [JsonPropertyName("asset_name")]
    public string AssetName { get; set; } = string.Empty;

    [JsonPropertyName("asset_size")]
    public long AssetSize { get; set; }

    [JsonPropertyName("asset_digest")]
    public string? AssetDigest { get; set; }

    [JsonPropertyName("installed_at_utc")]
    public DateTimeOffset InstalledAtUtc { get; set; }

    [JsonPropertyName("executable_relative_path")]
    public string ExecutableRelativePath { get; set; } = string.Empty;
}

public sealed class LauncherSettings
{
    [JsonPropertyName("selected_channel")]
    public string SelectedChannel { get; set; } = LauncherConfig.DefaultChannel.Folder;
}

public enum UpdateStatus
{
    NotInstalled,
    UpdateAvailable,
    UpToDate,
    CheckFailed,
    NoReleaseAsset,
    NoBuildsPublished,
}

public enum InstallPhase
{
    Downloading,
    Verifying,
    Extracting,
    Installing,
    Complete,
}

public readonly record struct DownloadProgressReport(
    InstallPhase Phase,
    long BytesDownloaded,
    long TotalBytes,
    double BytesPerSecond,
    string StatusText);

public sealed class ReleaseCheckResult
{
    public bool Succeeded { get; init; }
    public string? ErrorMessage { get; init; }
    public bool IsRateLimited { get; init; }
    public ReleaseChannel? Channel { get; init; }
    public GitHubRelease? GameRelease { get; init; }
    public GitHubAsset? GameAsset { get; init; }
    public GitHubRelease? LauncherRelease { get; init; }
    public GitHubAsset? LauncherAsset { get; init; }
}
