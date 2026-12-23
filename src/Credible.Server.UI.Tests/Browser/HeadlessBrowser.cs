using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Credible.Server.UI.Tests.Browser;

/// <summary>
/// Runs a page with the UI's real scripts in an installed Chrome, Chromium or Edge, for what bUnit can't check: it
/// doesn't run JavaScript.
/// </summary>
internal static class HeadlessBrowser
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Loads a page and returns the text it sends with <c>POST /result</c> once it's done. Without a browser the test
    /// is skipped, except on CI, where it fails.
    /// </summary>
    /// <param name="html">The page.</param>
    /// <param name="scripts">
    /// The static web assets the page can import, by their path on the page's server, e.g. <c>/fluent.js</c>; see
    /// <see cref="FindAsset" />.
    /// </param>
    /// <param name="cancellationToken">Cancels the run.</param>
    public static async Task<string> RunAsync(
        string html,
        IReadOnlyDictionary<string, string> scripts,
        CancellationToken cancellationToken
    )
    {
        var browser = FindBrowser();
        if (browser == null)
        {
            const string message = "No Chrome, Chromium or Edge found; set CHROME_PATH to its executable.";
            if (Environment.GetEnvironmentVariable("CI") != null)
            {
                throw new InvalidOperationException(message);
            }

            Skip.Test(message);
        }

        var files = scripts.ToDictionary(s => s.Key, s => FindAsset(s.Value));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        using var listener = StartListener(out var address);
        // ends the wait for the next request
        await using var stop = timeout.Token.Register(listener.Abort);

        var profile = Directory.CreateTempSubdirectory("credible-browser-test-");
        try
        {
            using var process = StartBrowser(browser!, profile.FullName, address);
            try
            {
                return await ServeAsync(listener, html, files);
            }
            catch (Exception exception) when (timeout.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException(
                    $"The page sent no result within {_timeout.TotalSeconds} seconds ({browser}).",
                    exception
                );
            }
            finally
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
        finally
        {
            await DeleteAsync(profile);
        }
    }

    private static HttpListener StartListener(out string address)
    {
        // HttpListener can't pick a free port itself
        using (var socket = new TcpListener(IPAddress.Loopback, 0))
        {
            socket.Start();
            address = $"http://localhost:{((IPEndPoint)socket.LocalEndpoint).Port}/";
        }

        var listener = new HttpListener { Prefixes = { address } };
        listener.Start();
        return listener;
    }

    private static Process StartBrowser(string browser, string profile, string address)
    {
        var startInfo = new ProcessStartInfo(browser)
        {
            UseShellExecute = false,
            ArgumentList =
            {
                "--headless=new",
                "--disable-gpu",
                "--no-first-run",
                $"--user-data-dir={profile}",
                address,
            },
        };
        return Process.Start(startInfo) ?? throw new InvalidOperationException($"{browser} didn't start.");
    }

    /// <summary>
    /// Serves the page and its scripts until the page sends its result.
    /// </summary>
    private static async Task<string> ServeAsync(HttpListener listener, string html, Dictionary<string, string> files)
    {
        while (true)
        {
            var context = await listener.GetContextAsync();
            using var response = context.Response;
            var path = context.Request.Url!.AbsolutePath;
            if (path == "/result")
            {
                using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
                return await reader.ReadToEndAsync();
            }

            if (path == "/")
            {
                response.ContentType = "text/html; charset=utf-8";
                await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(html));
            }
            else if (files.TryGetValue(path, out var file))
            {
                response.ContentType = "text/javascript; charset=utf-8";
                await response.OutputStream.WriteAsync(await File.ReadAllBytesAsync(file));
            }
            else
            {
                // e.g. the favicon
                response.StatusCode = (int)HttpStatusCode.NotFound;
            }
        }
    }

    /// <summary>
    /// The file of a static web asset, of the UI or of a package it references (in the version it references).
    /// </summary>
    /// <param name="path">The path within the project's or package's static web assets.</param>
    private static string FindAsset(string path)
    {
        var manifest = Path.Combine(AppContext.BaseDirectory, "Credible.Server.UI.staticwebassets.runtime.json");
        using var document = JsonDocument.Parse(File.ReadAllText(manifest));
        return document
            .RootElement.GetProperty("ContentRoots")
            .EnumerateArray()
            .Select(root => Path.Combine(root.GetString()!, path))
            .FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException($"{path} isn't in the content roots of {manifest}.");
    }

    private static string? FindBrowser()
    {
        if (Environment.GetEnvironmentVariable("CHROME_PATH") is { Length: > 0 } configured)
        {
            return configured;
        }

        IEnumerable<string> candidates;
        if (OperatingSystem.IsWindows())
        {
            string[] roots =
            [
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ];
            string[] executables = ["Google/Chrome/Application/chrome.exe", "Microsoft/Edge/Application/msedge.exe"];
            candidates = executables.SelectMany(_ => roots, (executable, root) => Path.Combine(root, executable));
        }
        else if (OperatingSystem.IsMacOS())
        {
            candidates =
            [
                "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge",
            ];
        }
        else
        {
            string[] executables = ["google-chrome", "chromium", "chromium-browser", "microsoft-edge"];
            var directories = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
            candidates = executables.SelectMany(
                _ => directories,
                (executable, directory) => Path.Combine(directory, executable)
            );
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Deletes the browser's profile. Its last processes can hold files of it for a moment after it exited; what's still locked then stays in the temp directory rather than failing the test.
    /// </summary>
    private static async Task DeleteAsync(DirectoryInfo directory)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                directory.Delete(recursive: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(200);
            }
        }
    }
}
