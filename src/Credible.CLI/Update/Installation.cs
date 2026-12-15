using System.Runtime.InteropServices;

namespace Credible.CLI.Update;

/// <summary>
/// The running CLI as an installation that can be updated; tests replace it.
/// </summary>
public interface IInstallation
{
    CliVersion Version { get; }

    /// <summary>
    /// The path of the executable; null when the CLI doesn't run as its own executable (e.g. <c>dotnet credible.dll</c>).
    /// </summary>
    string? ExecutablePath { get; }

    /// <summary>
    /// The runtime of the release archive for this platform, e.g. <c>linux-x64</c>; null when no release is published
    /// for it.
    /// </summary>
    string? RuntimeIdentifier { get; }
}

public sealed class Installation : IInstallation
{
    /// <summary>
    /// The runtimes the releases have an archive for (the <c>cli-binaries</c> job of the release workflow).
    /// </summary>
    public static readonly IReadOnlyList<string> ReleasedRuntimes =
    [
        "linux-x64",
        "linux-arm64",
        "osx-x64",
        "osx-arm64",
        "win-x64",
    ];

    public CliVersion Version => CliVersion.Current;

    public string? ExecutablePath { get; } = GetExecutablePath();

    public string? RuntimeIdentifier { get; } = GetRuntimeIdentifier();

    private static string? GetExecutablePath()
    {
        var path = Environment.ProcessPath;
        return
            !string.IsNullOrEmpty(path)
            && string.Equals(Path.GetFileNameWithoutExtension(path), "credible", StringComparison.OrdinalIgnoreCase)
            ? path
            : null;
    }

    private static string? GetRuntimeIdentifier()
    {
        var os =
            OperatingSystem.IsWindows() ? "win"
            : OperatingSystem.IsLinux() ? "linux"
            : OperatingSystem.IsMacOS() ? "osx"
            : null;
        var architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => null,
        };

        var runtime = $"{os}-{architecture}";
        return os != null && architecture != null && ReleasedRuntimes.Contains(runtime) ? runtime : null;
    }
}
