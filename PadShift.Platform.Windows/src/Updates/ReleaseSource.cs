using System.Text.Json;
using Velopack.Sources;

namespace PadShift.Platform.Windows.Updates;

/// <summary>
///     The newest versions on GitHub. Velopack itself looks at the newest ten only, so ten betas would hide the last
///     finished
///     version from everyone who wants no betas.
/// </summary>
/// <remarks>
///     https://docs.github.com/rest/releases/releases#list-releases, at most 100 at once. Their order is not by date:
///     beta.10 came after beta.7.
/// </remarks>
internal sealed class ReleaseSource(string repository, bool includesBetas, IFileDownloader? downloader = null)
    : GithubSource(repository, null, includesBetas, downloader) {
    // Each one costs a request, and GitHub allows 60 an hour without an account.
    private const int Used = 3;

    protected override async Task<GithubRelease[]> GetReleases(bool includePrereleases) {
        var address = new Uri(GetApiBaseUrl(RepoUri), $"repos{RepoUri.AbsolutePath}/releases?per_page=100");
        var headers = new Dictionary<string, string> { ["Accept"] = "application/vnd.github.v3+json" };
        var found = JsonSerializer.Deserialize<GithubRelease[]>(
            await Downloader.DownloadString(address.ToString(), headers).ConfigureAwait(false)
        ) ?? [];
        return [
            .. found.Where(r => includePrereleases || !r.Prerelease).OrderByDescending(r => r.PublishedAt).Take(Used)
        ];
    }
}
