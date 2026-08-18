using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LizardLauncher.Services;

internal sealed record LatestReleaseInfo(string TagDisplay, Version ParsedVersion, string HtmlUrl, string? ZipBrowserUrl);

internal static class GitHubReleaseChecker
{
    private const string RepoOwner = "PotJoke";
    private const string RepoName = "LizardW2Hack";

    private static readonly Uri LatestReleaseUri = new(
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest");

    private static readonly HttpClient Http = CreateHttpClient();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static HttpClient CreateHttpClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(18) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(
            $"LizardW2Hack-Launcher/{LizardLauncher.LauncherVersion.Display} (github.com/{RepoOwner}/{RepoName})");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static async Task<LatestReleaseInfo?> TryGetLatestReleaseAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(LatestReleaseUri, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var dto = await JsonSerializer.DeserializeAsync<GitHubReleaseDto>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        if (dto == null || string.IsNullOrWhiteSpace(dto.TagName))
            return null;

        if (!LooseVersionParser.TryParse(dto.TagName, out var version))
            return null;

        var htmlUrl = dto.HtmlUrl?.Trim();
        if (string.IsNullOrEmpty(htmlUrl))
            return null;

        var zipUrl = PickZipDownloadUrl(dto.Assets);
        return new LatestReleaseInfo(dto.TagName.Trim(), version, htmlUrl, zipUrl);
    }

    private static string? PickZipDownloadUrl(List<GitHubAssetDto>? assets)
    {
        if (assets == null || assets.Count == 0)
            return null;

        static bool IsZip(GitHubAssetDto a) =>
            !string.IsNullOrEmpty(a.BrowserDownloadUrl) &&
            a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

        var zips = assets.Where(IsZip).ToList();
        if (zips.Count == 0)
            return null;

        static int Score(GitHubAssetDto a)
        {
            var n = a.Name;
            if (n.Contains("launcher", StringComparison.OrdinalIgnoreCase)) return 0;
            if (n.Contains("lizard", StringComparison.OrdinalIgnoreCase)) return 1;
            return 2;
        }

        var best = zips.OrderBy(Score).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).First();
        return best.BrowserDownloadUrl;
    }

    private sealed class GitHubReleaseDto
    {
        [JsonPropertyName("tag_name")]
        public string TagName { get; init; } = "";

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; init; }

        [JsonPropertyName("assets")]
        public List<GitHubAssetDto>? Assets { get; init; }
    }

    private sealed class GitHubAssetDto
    {
        [JsonPropertyName("name")]
        public string Name { get; init; } = "";

        [JsonPropertyName("browser_download_url")]
        public string BrowserDownloadUrl { get; init; } = "";
    }
}
