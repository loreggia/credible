using System.Text.RegularExpressions;
using Credible.Shared.Resources;

namespace Credible.Shared.Models.Environments;

/// <summary>
/// The rules for environment names, shared by the server, the UI and the CLI. Names are used in paths, query strings
/// and command lines, so they're limited to letters, digits, <c>.</c>, <c>-</c> and <c>_</c>, starting with a letter or
/// digit.
/// </summary>
public static partial class EnvironmentNames
{
    public const int MaxLength = 64;

    /// <summary>
    /// The rule, for error messages.
    /// </summary>
    public static string Rule => EnvironmentNameTexts.Rule;

    /// <summary>
    /// Whether <paramref name="name"/> is a valid environment name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><c>true</c> if the name follows <see cref="Rule"/>.</returns>
    public static bool IsValid(string? name) => name is { Length: > 0 and <= MaxLength } && Pattern().IsMatch(name);

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex Pattern();
}
