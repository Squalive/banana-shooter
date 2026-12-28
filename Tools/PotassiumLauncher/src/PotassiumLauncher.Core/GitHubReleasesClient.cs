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
    /// Queries GitHub Releases in a single unauthenticated API call to discover both the newest
    /// game release (ignoring launcher-v* tags) and any optional launcher-v* self-update release.
    /// Falls back to /releases/latest if the list endpoint returns empty.
    /// </summary>
    public async Task<ReleaseCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage listResp = await _http.GetAsync(LauncherConfig.ReleasesListUrl, cancellationToken);
            if (!listResp.IsSuccessStatusCode)
            {
                return BuildHttpErrorResult(listResp);
            }

            string json = await listResp.Content.ReadAsStringAsync(cancellationToken);
            List<GitHubRelease>? releases = JsonSerializer.Deserialize<List<GitHubRelease>>(json, JsonOptions);

            GitHubRelease? gameRelease = ReleaseSelector.SelectLatestGameRelease(releases);
            GitHubRelease? launcherRelease = ReleaseSelector.SelectLatestLauncherRelease(releases);

            if (gameRelease == null)
            {
                using HttpResponseMessage latestResp = await _http.GetAsync(LauncherConfig.LatestReleaseUrl, cancellationToken);
                if (latestResp.IsSuccessStatusCode)
                {
                    string latestJson = await latestResp.Content.ReadAsStringAsync(cancellationToken);
                    GitHubRelease? single = JsonSerializer.Deserialize<GitHubRelease>(latestJson, JsonOptions);
                    if (single != null && !single.Draft && !ReleaseSelector.IsLauncherReleaseTag(single.TagName))
                    {
                        gameRelease = single;
                    }
                }
            }

            if (gameRelease == null)
            {
                return new ReleaseCheckResult
                {
                    Succeeded = false,
                    ErrorMessage = "No published game releases were found on GitHub.",
                };
            }

            return new ReleaseCheckResult
            {
                Succeeded = true,
                GameRelease = gameRelease,
                GameAsset = ReleaseSelector.SelectWindowsAsset(gameRelease.Assets),
                LauncherRelease = launcherRelease,
                LauncherAsset = launcherRelease != null ? ReleaseSelector.SelectLauncherAsset(launcherRelease.Assets) : null,
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                ErrorMessage = "Timed out while contacting GitHub.",
            };
        }
        catch (HttpRequestException ex)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                ErrorMessage = $"Could not reach GitHub ({ex.Message}).",
            };
        }
        catch (JsonException ex)
        {
            return new ReleaseCheckResult
            {
                Succeeded = false,
                ErrorMessage = $"Unexpected response from GitHub API ({ex.Message}).",
            };
        }
    }

    private static ReleaseCheckResult BuildHttpErrorResult(HttpResponseMessage response)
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
                IsRateLimited = true,
                ErrorMessage = "GitHub API rate limit reached. Wait a bit and click Check Again.",
            };
        }

        return new ReleaseCheckResult
        {
            Succeeded = false,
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
