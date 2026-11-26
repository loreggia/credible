using System.Text;
using System.Text.RegularExpressions;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Formats a secret value for the output formats of <see cref="GetSecretCommand"/>.
/// </summary>
public static partial class SecretOutput
{
    public const string Raw = "raw";
    public const string GitHub = "github";
    public const string AzureDevOps = "azure";
    public const string DotEnv = "dotenv";
    public const string Shell = "shell";

    public static readonly string[] Formats = [Raw, GitHub, AzureDevOps, DotEnv, Shell];

    /// <summary>
    /// Whether the name can be used as an environment/pipeline variable name in every format.
    /// </summary>
    public static bool IsValidVariableName(string name) => VariableNameRegex().IsMatch(name);

    /// <summary>
    /// GitHub Actions workflow commands that mask the value in the job log. Multiline values are masked line by line,
    /// see https://docs.github.com/actions/reference/workflow-commands-for-github-actions#masking-a-value-in-a-log.
    /// </summary>
    public static string GitHubMask(string value)
    {
        var builder = new StringBuilder();

        foreach (var line in SplitLines(value).Where(l => l.Length > 0))
        {
            builder.Append("::add-mask::").Append(EscapeGitHubData(line)).Append('\n');
        }

        return builder.ToString();
    }

    /// <summary>
    /// An entry for the <c>$GITHUB_ENV</c> file, using the multiline syntax so that any value can be written.
    /// </summary>
    public static string GitHubEnv(string name, string value, string delimiter)
    {
        if (SplitLines(value).Contains(delimiter))
        {
            throw new ArgumentException("The value must not contain the delimiter.", nameof(delimiter));
        }

        return $"{name}<<{delimiter}\n{value}\n{delimiter}\n";
    }

    /// <summary>
    /// An Azure DevOps logging command that sets a secret pipeline variable,
    /// see https://learn.microsoft.com/azure/devops/pipelines/scripts/logging-commands#setvariable-initialize-or-modify-the-value-of-a-variable.
    /// </summary>
    public static string AzureDevOpsVariable(string name, string value) =>
        $"##vso[task.setvariable variable={name};issecret=true]{EscapeAzureDevOpsData(value)}\n";

    /// <summary>
    /// A <c>.env</c> line with a double-quoted value.
    /// </summary>
    public static string DotEnvLine(string name, string value)
    {
        var escaped = value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);

        return $"{name}=\"{escaped}\"\n";
    }

    /// <summary>
    /// A POSIX shell <c>export</c> statement with a single-quoted value, e.g. for <c>eval "$(credible ...)"</c>.
    /// </summary>
    public static string ShellExport(string name, string value) =>
        $"export {name}='{value.Replace("'", "'\\''", StringComparison.Ordinal)}'\n";

    private static string EscapeGitHubData(string value) =>
        value
            .Replace("%", "%25", StringComparison.Ordinal)
            .Replace("\r", "%0D", StringComparison.Ordinal)
            .Replace("\n", "%0A", StringComparison.Ordinal);

    private static string EscapeAzureDevOpsData(string value) =>
        value
            .Replace("%", "%AZP25", StringComparison.Ordinal)
            .Replace("\r", "%0D", StringComparison.Ordinal)
            .Replace("\n", "%0A", StringComparison.Ordinal);

    private static string[] SplitLines(string value) => value.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex VariableNameRegex();
}
