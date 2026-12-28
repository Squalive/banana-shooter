using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PotassiumLauncher.Core;

public sealed class GitHubReleasesClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public GitHubReleasesClient(HttpClient? httpClient = null)
    {
        if (httpClient != null)
        {
            _http = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _http = CreateDefaultHttpClient();
            _ownsHttpClient = true;
        }
    }

    public static HttpClient CreateDefaultHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            AllowAutoRedirect = true,
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(LauncherConfig.UserAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    /// <summary>
    /// Queries GitHub Releases in a single unauthenticated API call for the default channel (Main).
    /// </summary>
    public Task<ReleaseCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default) =>
        CheckForUpdatesAsync(LauncherConfig.DefaultChannel, cancellationToken);

    /// <summary>
    /// Queries GitHub Releases in a single unauthenticated API call to discover both the newest
    /// game release for <paramref name="channel"/> and any optional launcher-v* self-update release.
    /// Falls back to /releases/latest for unprefixed non-prerelease channels if not found on page 1.
    /// Returns Succeeded=true with GameRelease=null when the API succeeds but the channel has no releases yet.
    /// </summary>
    public async Task<ReleaseCheckResult> CheckForUpdatesAsync(
        ReleaseChannel channel,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channel);

        try
        {
            using HttpResponseMessage listResp = await _http.GetAsync(LauncherConfig.ReleasesListUrl, cancellationToken);
            if (!listResp.IsSuccessStatusCode)
            {
                return BuildHttpErrorResult(listResp, channel);
            }

            string json = await listResp.Content.ReadAsStringAsync(cancellationToken);
            List<GitHubRelease>? releases = JsonSerializer.Deserialize<List<GitHubRelease>>(json, JsonOptions);

            GitHubRelease? gameRelease = ReleaseSelector.SelectLatestGameRelease(releases, channel);
            GitHubRelease? launcherRelease = ReleaseSelector.SelectLatestLauncherRelease(releases);

            if (gameRelease == null
                && string.IsNullOrWhiteSpace(channel.TagPrefix)
                && !channel.AllowPrerelease)
            {
                using HttpResponseMessage latestResp = await _http.GetAsync(LauncherConfig.LatestReleaseUrl, cancellationToken);
                if (latestResp.IsSuccessStatusCode)
                {
                    string latestJson = await latestResp.Content.ReadAsStringAsync(cancellationToken);
                    GitHubRelease? single = JsonSerializer.Deserialize<GitHubRelease>(latestJson, JsonOptions);
                    if (ReleaseSelector.IsReleaseInChannel(single, channel))
                    {
                        gameRelease = single;
                    }
                }
            }

            return new ReleaseCheckResult
            {
                Succeeded = true,
                Channel = channel,
                GameRelease = gameRelease,
                GameAsset = gameRelease != null ? ReleaseSelector.SelectWindowsAsset(gameRelease.Assets) : null,
                LauncherRelease = launcherRelease,
                LauncherAsset = launcherRelease != null ? ReleaseSelector.SelectLauncherAsset(launcherRelease.Assets) : null,
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                Channel = channel,
                ErrorMessage = "Timed out while contacting GitHub.",
            };
        }
        catch (HttpRequestException ex)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                Channel = channel,
                ErrorMessage = $"Could not reach GitHub ({ex.Message}).",
            };
        }
        catch (JsonException ex)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                Channel = channel,
                ErrorMessage = $"Unexpected response from GitHub API ({ex.Message}).",
            };
        }
    }

    private static ReleaseCheckResult BuildHttpErrorResult(HttpResponseMessage response, ReleaseChannel channel)
    {
        bool rateLimited = response.StatusCode == HttpStatusCode.TooManyRequests
            || (response.StatusCode == HttpStatusCode.Forbidden
                && response.Headers.TryGetValues("X-RateLimit-Remaining", out IEnumerable<string>? values)
                && values.Any(v => v == "0"));

        if (rateLimited)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                Channel = channel,
                IsRateLimited = true,
                ErrorMessage = "GitHub API rate limit reached. Wait a bit and click Check Again.",
            };
        }

        return new ReleaseCheckResult
        {
            Succeeded = false,
            Channel = channel,
            ErrorMessage = $"GitHub API returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
        };
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}
