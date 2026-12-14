using System.Collections.Concurrent;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Credible.CLI.Update;

namespace Credible.CLI.Tests;

/// <summary>
/// The CLI's releases as GitHub serves them: <c>releases/latest</c> redirects to the latest release's tag, and the files
/// of <c>releases/download/vX.Y.Z/</c> redirect to a download host.
/// </summary>
public sealed class FakeReleaseServer : HttpMessageHandler
{
    public const string BaseUrl = ReleaseSource.DefaultUrl;

    private const string DownloadHost = "https://downloads.test";

    /// <summary>
    /// The files of each release, by version and file name.
    /// </summary>
    public Dictionary<string, Dictionary<string, byte[]>> Releases { get; } = new();

    public string? LatestVersion { get; set; }

    /// <summary>
    /// Thrown by every request when set, e.g. to simulate no network.
    /// </summary>
    public Exception? Error { get; set; }

    /// <summary>
    /// How long each response takes.
    /// </summary>
    public TimeSpan Delay { get; set; }

    public ConcurrentQueue<Uri> Requests { get; } = new();

    /// <summary>
    /// Whether the downloads redirect to http instead of https.
    /// </summary>
    public bool DownloadOverHttp { get; set; }

    /// <summary>
    /// The old URL of the releases (e.g. before the repository was renamed), which redirects everything to
    /// <see cref="BaseUrl"/> (301).
    /// </summary>
    public string? MovedFrom { get; set; }

    /// <summary>
    /// <c>false</c> for a mirror whose <c>latest</c> is a page (200) instead of a redirect to the tag.
    /// </summary>
    public bool LatestRedirectsToTag { get; set; } = true;

    /// <summary>
    /// For a broken mirror: <c>latest</c> redirects to itself.
    /// </summary>
    public bool LatestRedirectLoop { get; set; }

    /// <summary>
    /// For a static mirror: <c>latest/download/&lt;file&gt;</c> serves the latest release's files itself instead of
    /// redirecting to <c>download/vX.Y.Z/&lt;file&gt;</c>.
    /// </summary>
    public bool StaticLatestDownloads { get; set; }

    /// <summary>
    /// Whether the connection breaks while the content of a download is read.
    /// </summary>
    public bool BreakDownloads { get; set; }

    /// <summary>
    /// Publishes a release with the archive of each runtime, holding an executable with the given content, and its
    /// <c>checksums.txt</c>.
    /// </summary>
    public void AddRelease(string version, string executableContent, bool latest = true)
    {
        var files = new Dictionary<string, byte[]>();
        var checksums = new StringBuilder();
        foreach (var runtime in Installation.ReleasedRuntimes)
        {
            var fileName = ReleaseArchive.GetFileName(runtime);
            var archive = CreateArchive(runtime, Encoding.UTF8.GetBytes(executableContent));
            files[fileName] = archive;
            checksums.Append($"{Convert.ToHexStringLower(SHA256.HashData(archive))}  {fileName}\n");
        }

        files[ReleaseArchive.ChecksumsFileName] = Encoding.UTF8.GetBytes(checksums.ToString());
        Releases[version] = files;
        if (latest)
        {
            LatestVersion = version;
        }
    }

    public static byte[] CreateArchive(string runtime, byte[] executable)
    {
        var name = ReleaseArchive.GetExecutableName(runtime);
        using var buffer = new MemoryStream();
        if (runtime.StartsWith("win-", StringComparison.Ordinal))
        {
            using var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true);
            using var entry = zip.CreateEntry(name).Open();
            entry.Write(executable);
        }
        else
        {
            using var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true);
            using var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true);
            tar.WriteEntry(
                new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(executable) }
            );
        }

        return buffer.ToArray();
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var url = request.RequestUri!;
        Requests.Enqueue(url);
        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        if (Error != null)
        {
            throw Error;
        }

        var address = url.ToString();
        if (MovedFrom != null && address.StartsWith(MovedFrom, StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.MovedPermanently)
            {
                Headers = { Location = new Uri(BaseUrl + address[MovedFrom.Length..]) },
            };
        }

        if (address == $"{BaseUrl}/latest")
        {
            return LatestRedirectLoop ? Redirect($"{BaseUrl}/latest")
                : LatestVersion == null ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : LatestRedirectsToTag ? Redirect($"{BaseUrl}/tag/v{LatestVersion}")
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>latest</html>") };
        }

        if (address.StartsWith($"{BaseUrl}/latest/download/", StringComparison.Ordinal))
        {
            var fileName = Uri.UnescapeDataString(address[$"{BaseUrl}/latest/download/".Length..]);
            if (LatestVersion == null)
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            return StaticLatestDownloads
                ? Releases[LatestVersion].TryGetValue(fileName, out var latestContent)
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(latestContent) }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
                : Redirect($"{BaseUrl}/download/v{LatestVersion}/{fileName}");
        }

        if (address.StartsWith($"{BaseUrl}/download/v", StringComparison.Ordinal))
        {
            var host = DownloadOverHttp ? DownloadHost.Replace("https:", "http:") : DownloadHost;
            return Redirect(host + address[$"{BaseUrl}/download".Length..]);
        }

        // https://downloads.test/vX.Y.Z/<file>
        if (address.StartsWith(DownloadHost + "/v", StringComparison.Ordinal))
        {
            var parts = url.AbsolutePath.Trim('/').Split('/');
            if (
                parts.Length == 2
                && Releases.TryGetValue(parts[0][1..], out var files)
                && files.TryGetValue(Uri.UnescapeDataString(parts[1]), out var content)
            )
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = BreakDownloads ? new StreamContent(new BrokenStream()) : new ByteArrayContent(content),
                };
            }
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Redirect(string location) =>
        new(HttpStatusCode.Found) { Headers = { Location = new Uri(location) } };

    /// <summary>
    /// The content of a connection that breaks: reading it fails as <c>HttpClient</c>'s does (an
    /// <see cref="IOException"/>).
    /// </summary>
    private sealed class BrokenStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new IOException("The response ended prematurely.");

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

public sealed class FakeInstallation : IInstallation
{
    public CliVersion Version { get; set; } = Parse("1.0.0");

    public string? ExecutablePath { get; set; }

    public string? RuntimeIdentifier { get; set; } = "linux-x64";

    public static CliVersion Parse(string version) =>
        CliVersion.TryParse(version, out var parsed) ? parsed : throw new ArgumentException(version);
}
