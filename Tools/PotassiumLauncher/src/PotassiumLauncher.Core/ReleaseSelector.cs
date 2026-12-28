namespace PotassiumLauncher.Core;

/// <summary>
/// Pure selection and comparison logic for GitHub Releases, Windows assets,
/// game update detection, and optional launcher self-updates.
/// </summary>
public static class ReleaseSelector
{
    public static bool IsLauncherReleaseTag(string? tagName)
    {
        return !string.IsNullOrWhiteSpace(tagName)
            && tagName.Trim().StartsWith(LauncherConfig.LauncherTagPrefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Selects the newest published, non-prerelease, non-launcher game release.
    /// Prefers the newest qualifying release that actually has a Windows .zip asset.
    /// </summary>
    public static GitHubRelease? SelectLatestGameRelease(IReadOnlyList<GitHubRelease>? releases)
    {
        if (releases == null || releases.Count == 0)
        {
            return null;
        }

        var candidates = releases
            .Where(r => r != null && !r.Draft && !r.Prerelease && !IsLauncherReleaseTag(r.TagName))
            .OrderByDescending(r => r.PublishedAt ?? DateTimeOffset.MinValue)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        GitHubRelease? withAsset = candidates.FirstOrDefault(r => SelectWindowsAsset(r.Assets) != null);
        return withAsset ?? candidates[0];
    }

    /// <summary>
    /// Selects the newest published, non-prerelease launcher self-update release
    /// whose tag starts with "launcher-v" and contains PotassiumLauncher.exe.
    /// </summary>
    public static GitHubRelease? SelectLatestLauncherRelease(IReadOnlyList<GitHubRelease>? releases)
    {
        if (releases == null || releases.Count == 0)
        {
            return null;
        }

        return releases
            .Where(r => r != null && !r.Draft && !r.Prerelease && IsLauncherReleaseTag(r.TagName))
            .OrderByDescending(r => r.PublishedAt ?? DateTimeOffset.MinValue)
            .FirstOrDefault(r => SelectLauncherAsset(r.Assets) != null);
    }

    /// <summary>
    /// Picks the Windows build archive from a release's asset list:
    /// 1. Asset ending with "Windows-x64.zip" (case-insensitive).
    /// 2. Fallback: any asset whose name contains "Windows" and ends with ".zip" (case-insensitive).
    /// </summary>
    public static GitHubAsset? SelectWindowsAsset(IReadOnlyList<GitHubAsset>? assets)
    {
        if (assets == null || assets.Count == 0)
        {
            return null;
        }

        foreach (GitHubAsset asset in assets)
        {
            if (asset == null || string.IsNullOrWhiteSpace(asset.Name))
            {
                continue;
            }

            if (asset.Name.EndsWith(LauncherConfig.PrimaryAssetSuffix, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        foreach (GitHubAsset asset in assets)
        {
            if (asset == null || string.IsNullOrWhiteSpace(asset.Name))
            {
                continue;
            }

            if (asset.Name.Contains(LauncherConfig.FallbackAssetContains, StringComparison.OrdinalIgnoreCase)
                && asset.Name.EndsWith(LauncherConfig.FallbackAssetSuffix, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        return null;
    }

    public static GitHubAsset? SelectLauncherAsset(IReadOnlyList<GitHubAsset>? assets)
    {
        if (assets == null || assets.Count == 0)
        {
            return null;
        }

        return assets.FirstOrDefault(a =>
            a != null
            && string.Equals(a.Name, LauncherConfig.LauncherAssetName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Compares installed tag + asset ID (+ digest when available) against the latest GitHub release.
    /// Does not rely on semver so tags like "V2.1" or re-uploaded hotfix assets work reliably.
    /// </summary>
    public static UpdateStatus EvaluateGameUpdateStatus(
        InstalledGameState? installed,
        bool gameExecutableExists,
        GitHubRelease? latestRelease,
        GitHubAsset? latestAsset)
    {
        if (latestRelease == null)
        {
            return UpdateStatus.CheckFailed;
        }

        if (latestAsset == null)
        {
            return UpdateStatus.NoReleaseAsset;
        }

        if (installed == null || !gameExecutableExists)
        {
            return UpdateStatus.NotInstalled;
        }

        bool sameTag = string.Equals(
            installed.TagName?.Trim(),
            latestRelease.TagName?.Trim(),
            StringComparison.Ordinal);
        bool sameAssetId = installed.AssetId == latestAsset.Id && latestAsset.Id != 0;

        if (!sameTag || !sameAssetId)
        {
            return UpdateStatus.UpdateAvailable;
        }

        if (!string.IsNullOrWhiteSpace(latestAsset.Digest)
            && !string.IsNullOrWhiteSpace(installed.AssetDigest)
            && !string.Equals(installed.AssetDigest.Trim(), latestAsset.Digest.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return UpdateStatus.UpdateAvailable;
        }

        return UpdateStatus.UpToDate;
    }

    public static bool IsLauncherSelfUpdateAvailable(
        string currentLauncherVersion,
        GitHubRelease? latestLauncherRelease,
        GitHubAsset? latestLauncherAsset)
    {
        if (latestLauncherRelease == null || latestLauncherAsset == null)
        {
            return false;
        }

        string currentTag = LauncherConfig.LauncherTagPrefix + (currentLauncherVersion ?? string.Empty).Trim();
        return !string.Equals(currentTag, latestLauncherRelease.TagName?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Extracts a lowercase 64-character hex SHA-256 hash from a GitHub asset digest string
    /// (e.g. "sha256:6ae8f3..."), or returns null if absent / not sha256.
    /// </summary>
    public static string? TryParseSha256Digest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest))
        {
            return null;
        }

        string trimmed = digest.Trim();
        const string prefix = "sha256:";
        if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string hex = trimmed.Substring(prefix.Length).Trim();
        if (hex.Length != 64)
        {
            return null;
        }

        for (int i = 0; i < hex.Length; i++)
        {
            char c = hex[i];
            bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!isHex)
            {
                return null;
            }
        }

        return hex.ToLowerInvariant();
    }
}
