using System.Net;

namespace Credible.CLI.Update;

/// <summary>
/// The CLI's releases, where the install scripts get them too: the GitHub releases of loreggia/credible, or a mirror
/// with the same layout in <c>CREDIBLE_DOWNLOAD_URL</c>. Finding the latest version needs a redirect to it (see
/// <see cref="GetLatestVersionAsync"/>); a mirror without one still works with an explicit version.
/// </summary>
public interface IReleaseSource
{
    /// <summary>
    /// The releases' URL, e.g. <c>https://github.com/loreggia/credible/releases</c>.
    /// </summary>
    Uri BaseUrl { get; }

    /// <summary>
    /// The version of the latest release: the tag <c>&lt;base&gt;/latest</c> redirects to (GitHub), else the version
    /// <c>&lt;base&gt;/latest/download/checksums.txt</c> redirects to (a mirror).
    /// </summary>
    /// <exception cref="CliException">The releases can't be reached, or the answer has no version.</exception>
    Task<CliVersion> GetLatestVersionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Downloads a file of a release, e.g. <c>checksums.txt</c>.
    /// </summary>
    /// <exception cref="CliException">The releases can't be reached, or the release or file doesn't exist.</exception>
    Task<byte[]> DownloadAsync(CliVersion version, string fileName, CancellationToken cancellationToken);
}

public sealed class ReleaseSource : IReleaseSource
{
    /// <summary>
    /// The HTTP client of the releases; it doesn't follow redirects itself (see <see cref="SendAsync"/>).
    /// </summary>
    public const string ClientName = "Releases";

    /// <summary>
    /// The environment variable with the releases' URL, as in the install scripts.
    /// </summary>
    public const string Variable = "CREDIBLE_DOWNLOAD_URL";

    public const string DefaultUrl = "https://github.com/loreggia/credible/releases";

    // far more than the archives (a few dozen MB), so a wrong URL can't fill the memory
    private const long MaxDownloadSize = 256L * 1024 * 1024;
    private const int MaxRedirects = 10;

    /// <summary>
    /// How long a download may take in all.
    /// </summary>
    public static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How long finding the latest version may take in all.
    /// </summary>
    public static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(30);

    private readonly IHttpClientFactory _httpClientFactory;

    public ReleaseSource(IHttpClientFactory httpClientFactory, ICliEnvironment environment)
    {
        _httpClientFactory = httpClientFactory;

        var url = environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(url))
        {
            url = DefaultUrl;
        }

        // https only: the checksums come over the same connection, so they don't protect a download over http
        if (
            !Uri.TryCreate(url.TrimEnd('/') + "/", UriKind.Absolute, out var baseUrl)
            || baseUrl.Scheme != Uri.UriSchemeHttps
        )
        {
            throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                logMessage: true,
                $"{Variable} '{url}' is not an https URL: the CLI only updates itself over https."
            );
        }

        BaseUrl = baseUrl;
    }

    public Uri BaseUrl { get; }

    public async Task<CliVersion> GetLatestVersionAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(LookupTimeout);
        try
        {
            return await FindLatestVersionAsync(timeout.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CliException(
                Globals.ExitCodes.ConnectionFailed,
                logMessage: true,
                $"{BaseUrl} did not tell the latest version within {LookupTimeout.TotalSeconds:0} seconds.",
                ex
            );
        }
    }

    private async Task<CliVersion> FindLatestVersionAsync(CancellationToken cancellationToken)
    {
        // GitHub: .../releases/latest redirects to .../releases/tag/vX.Y.Z (perhaps after other redirects, e.g. of a
        // renamed repository)
        var latest = new Uri(BaseUrl, "latest");
        CliVersion? version;
        HttpStatusCode? latestStatus;
        try
        {
            (version, latestStatus) = await FindVersionInRedirectsAsync(latest, cancellationToken);
        }
        catch (CliException ex) when (ex.ExitCode != Globals.ExitCodes.ConnectionFailed)
        {
            // e.g. a redirect loop: the second way may still work
            (version, latestStatus) = (null, null);
        }

        if (version != null)
        {
            return version;
        }

        // a mirror that redirects the download of the latest release (the install scripts' URL) to its version's
        var checksums = new Uri(BaseUrl, $"latest/download/{ReleaseArchive.ChecksumsFileName}");
        (version, var checksumsStatus) = await FindVersionInRedirectsAsync(checksums, cancellationToken);
        if (version != null)
        {
            return version;
        }

        if (latestStatus == HttpStatusCode.NotFound && checksumsStatus == HttpStatusCode.NotFound)
        {
            throw new CliException(
                Globals.ExitCodes.UpdateFailed,
                logMessage: true,
                $"There is no release at {BaseUrl}."
            );
        }

        throw new CliException(
            Globals.ExitCodes.UpdateFailed,
            logMessage: true,
            $"The version of the latest release at {BaseUrl} is unknown: neither {latest} nor {checksums} redirects "
                + "to a version (e.g. .../tag/v1.2.0). Pass the version to install with --version."
        );
    }

    public async Task<byte[]> DownloadAsync(CliVersion version, string fileName, CancellationToken cancellationToken)
    {
        var url = new Uri(BaseUrl, $"download/v{version}/{Uri.EscapeDataString(fileName)}");

        // the client's timeout only covers the headers: this one covers the content too, so a stalled download ends
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);
        try
        {
            using var response = (await SendAsync(url, timeout.Token))!;

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    $"The release {version} has no {fileName} ({url})."
                );
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    $"The download of {url} failed: {(int)response.StatusCode} {response.ReasonPhrase}."
                );
            }

            if (response.Content.Headers.ContentLength > MaxDownloadSize)
            {
                throw TooLarge(url);
            }

            await using var content = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(chunk, timeout.Token)) > 0)
            {
                if (buffer.Length + read > MaxDownloadSize)
                {
                    throw TooLarge(url);
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
        // the connection broke while the content was read (HttpIOException)
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw NotReachable(url, ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CliException(
                Globals.ExitCodes.ConnectionFailed,
                logMessage: true,
                $"The download of {url} did not finish within {DownloadTimeout.TotalMinutes:0} minutes.",
                ex
            );
        }
    }

    /// <summary>
    /// Follows the redirects of <paramref name="url"/> until one goes to a version (a path segment such as
    /// <c>v1.2.0</c>), and returns it; else null and the status code of the last response.
    /// </summary>
    private async Task<(CliVersion? Version, HttpStatusCode Status)> FindVersionInRedirectsAsync(
        Uri url,
        CancellationToken cancellationToken
    )
    {
        CliVersion? version = null;
        using var response = await SendAsync(url, cancellationToken, target =>
        {
            version = target
                .AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => CliVersion.TryParse(Uri.UnescapeDataString(segment), out var v) ? v : null)
                .LastOrDefault(v => v != null);
            return version == null;
        });
        return (version, response?.StatusCode ?? HttpStatusCode.Redirect);
    }

    /// <summary>
    /// Sends a GET and follows its redirects (e.g. GitHub's to its download host), but never from https to http.
    /// <paramref name="follow"/> decides for each redirect whether to follow it; the result is null when it doesn't.
    /// </summary>
    private async Task<HttpResponseMessage?> SendAsync(
        Uri url,
        CancellationToken cancellationToken,
        Func<Uri, bool>? follow = null
    )
    {
        var current = url;
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            var response = await SendRequestAsync(request, url, cancellationToken);
            if (!IsRedirect(response.StatusCode) || response.Headers.Location is not { } location)
            {
                return response;
            }

            response.Dispose();
            var next = location.IsAbsoluteUri ? location : new Uri(current, location);
            if (redirects >= MaxRedirects)
            {
                throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    $"The download of {url} failed: too many redirects."
                );
            }

            if (current.Scheme == Uri.UriSchemeHttps && next.Scheme != Uri.UriSchemeHttps)
            {
                throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    $"The download of {url} failed: it redirects from https to {next.Scheme} ({next})."
                );
            }

            if (follow != null && !follow(next))
            {
                return null;
            }

            current = next;
        }
    }

    private async Task<HttpResponseMessage> SendRequestAsync(
        HttpRequestMessage request,
        Uri url,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await _httpClientFactory
                .CreateClient(ClientName)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw NotReachable(url, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CliException(
                Globals.ExitCodes.ConnectionFailed,
                logMessage: true,
                $"{url} did not respond in time.",
                ex
            );
        }
    }

    private static bool IsRedirect(HttpStatusCode statusCode) => (int)statusCode is >= 300 and < 400;

    private static CliException NotReachable(Uri url, Exception ex) =>
        new(Globals.ExitCodes.ConnectionFailed, logMessage: true, $"Could not reach {url}: {ex.Message}", ex);

    private static CliException TooLarge(Uri url) =>
        new(
            Globals.ExitCodes.UpdateFailed,
            logMessage: true,
            $"The download of {url} is larger than {MaxDownloadSize / 1024 / 1024} MB."
        );
}
