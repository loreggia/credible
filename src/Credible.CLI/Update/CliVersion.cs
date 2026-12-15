using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Credible.CLI.Update;

/// <summary>
/// A version of the CLI as its releases are tagged (<c>X.Y.Z</c>, or <c>X.Y.Z-preview.0.N</c> as MinVer stamps builds
/// after a tag), compared by the rules of Semantic Versioning: a prerelease comes before its release.
/// </summary>
public sealed class CliVersion : IComparable<CliVersion>, IEquatable<CliVersion>
{
    private CliVersion(int major, int minor, int patch, string? preRelease)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
        PreRelease = preRelease;
    }

    /// <summary>
    /// The version of this executable, without the commit hash the SDK appends.
    /// </summary>
    public static CliVersion Current { get; } = GetCurrent();

    public int Major { get; }

    public int Minor { get; }

    public int Patch { get; }

    /// <summary>
    /// The prerelease part after the <c>-</c>, e.g. <c>preview.0.5</c>; null for a release.
    /// </summary>
    public string? PreRelease { get; }

    public bool IsPreRelease => PreRelease != null;

    /// <summary>
    /// Parses <c>X.Y.Z</c> or <c>X.Y.Z-pre</c>, with or without a leading <c>v</c> and the <c>+metadata</c>.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out CliVersion? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
        {
            value = value[1..];
        }

        var metadataIndex = value.IndexOf('+');
        if (metadataIndex >= 0)
        {
            value = value[..metadataIndex];
        }

        string? preRelease = null;
        var preReleaseIndex = value.IndexOf('-');
        if (preReleaseIndex >= 0)
        {
            preRelease = value[(preReleaseIndex + 1)..];
            value = value[..preReleaseIndex];
            if (
                preRelease.Length == 0
                || preRelease
                    .Split('.')
                    .Any(p =>
                        p.Length == 0
                        || !p.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
                        // numeric identifiers have no leading zeros
                        || (IsNumeric(p) && p.Length > 1 && p[0] == '0')
                    )
            )
            {
                return false;
            }
        }

        var parts = value.Split('.');
        if (
            parts.Length != 3
            || !TryParseNumber(parts[0], out var major)
            || !TryParseNumber(parts[1], out var minor)
            || !TryParseNumber(parts[2], out var patch)
        )
        {
            return false;
        }

        version = new CliVersion(major, minor, patch, preRelease);
        return true;
    }

    public int CompareTo(CliVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        var result = Major.CompareTo(other.Major);
        if (result == 0)
        {
            result = Minor.CompareTo(other.Minor);
        }
        if (result == 0)
        {
            result = Patch.CompareTo(other.Patch);
        }
        if (result != 0)
        {
            return result;
        }

        return (PreRelease, other.PreRelease) switch
        {
            (null, null) => 0,
            (null, _) => 1,
            (_, null) => -1,
            _ => ComparePreRelease(PreRelease, other.PreRelease),
        };
    }

    public bool Equals(CliVersion? other) => CompareTo(other) == 0;

    public override bool Equals(object? obj) => obj is CliVersion other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Major, Minor, Patch, PreRelease);

    public override string ToString() =>
        PreRelease == null ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}.{Patch}-{PreRelease}";

    public static bool operator >(CliVersion left, CliVersion right) => left.CompareTo(right) > 0;

    public static bool operator <(CliVersion left, CliVersion right) => left.CompareTo(right) < 0;

    public static bool operator >=(CliVersion left, CliVersion right) => left.CompareTo(right) >= 0;

    public static bool operator <=(CliVersion left, CliVersion right) => left.CompareTo(right) <= 0;

    private static int ComparePreRelease(string left, string right)
    {
        var leftParts = left.Split('.');
        var rightParts = right.Split('.');
        for (var i = 0; i < Math.Min(leftParts.Length, rightParts.Length); i++)
        {
            var result = (IsNumeric(leftParts[i]), IsNumeric(rightParts[i])) switch
            {
                // of any size, without leading zeros: the longer is larger
                (true, true) => leftParts[i].Length != rightParts[i].Length
                    ? leftParts[i].Length.CompareTo(rightParts[i].Length)
                    : string.CompareOrdinal(leftParts[i], rightParts[i]),
                // numeric identifiers come before alphanumeric ones
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(leftParts[i], rightParts[i]),
            };
            if (result != 0)
            {
                return result;
            }
        }

        return leftParts.Length.CompareTo(rightParts.Length);
    }

    private static bool IsNumeric(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    /// <summary>
    /// A number of the version core: digits without leading zeros.
    /// </summary>
    private static bool TryParseNumber(string text, out int number)
    {
        number = 0;
        return IsNumeric(text) && (text.Length == 1 || text[0] != '0') && int.TryParse(text, out number);
    }

    private static CliVersion GetCurrent()
    {
        var assembly = typeof(CliVersion).Assembly;
        var informationalVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (TryParse(informationalVersion, out var version))
        {
            return version;
        }

        var assemblyVersion = assembly.GetName().Version;
        return assemblyVersion == null
            ? new CliVersion(0, 0, 0, null)
            : new CliVersion(assemblyVersion.Major, assemblyVersion.Minor, Math.Max(0, assemblyVersion.Build), null);
    }
}
