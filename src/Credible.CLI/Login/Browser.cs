using System.Diagnostics;

namespace Credible.CLI.Login;

/// <summary>
/// Opens the sign-in page in the user's browser, so tests can replace it.
/// </summary>
public interface IBrowser
{
    /// <summary>
    /// Whether there's likely a browser to open: not on Linux without a display, e.g. over SSH or in a container.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Opens the URL; false if it couldn't be.
    /// </summary>
    bool TryOpen(string url);
}

public sealed class SystemBrowser : IBrowser
{
    private readonly ICliEnvironment _environment;
    private readonly ILogger<SystemBrowser> _logger;

    public SystemBrowser(ICliEnvironment environment, ILogger<SystemBrowser> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public bool IsAvailable =>
        OperatingSystem.IsWindows()
        || OperatingSystem.IsMacOS()
        || !string.IsNullOrEmpty(_environment.GetEnvironmentVariable("DISPLAY"))
        || !string.IsNullOrEmpty(_environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    public bool TryOpen(string url)
    {
        try
        {
            var startInfo =
                OperatingSystem.IsWindows() ? new ProcessStartInfo(url) { UseShellExecute = true }
                : OperatingSystem.IsMacOS() ? new ProcessStartInfo("open", [url])
                : new ProcessStartInfo("xdg-open", [url]);
            startInfo.RedirectStandardOutput = !OperatingSystem.IsWindows();
            startInfo.RedirectStandardError = !OperatingSystem.IsWindows();
            using var process = Process.Start(startInfo);
            return process != null;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not open the browser.");
            return false;
        }
    }
}
