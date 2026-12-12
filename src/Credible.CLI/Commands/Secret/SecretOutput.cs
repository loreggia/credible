using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Formats a secret value for the output formats of <see cref="GetSecretCommand"/> and <see cref="ExportCommand"/>.
/// </summary>
public static partial class SecretOutput
{
    public const string Raw = "raw";
    public const string GitHub = "github";
    public const string AzureDevOps = "azure";
    public const string DotEnv = "dotenv";
    public const string Shell = "shell";
    public const string TeamCity = "teamcity";
    public const string Json = "json";
    public const string Properties = "properties";
    public const string DotNetUserSecrets = "dotnet-user-secrets";

    /// <summary>
    /// The formats of <c>secret get</c>.
    /// </summary>
    public static readonly string[] Formats = [Raw, GitHub, AzureDevOps, DotEnv, Shell, TeamCity];

    /// <summary>
    /// A TeamCity service message that sets the environment variable of the following build steps, see
    /// https://www.jetbrains.com/help/teamcity/service-messages.html#Adding+or+Changing+a+Build+Parameter. TeamCity
    /// only masks the value in the build log if the parameter is defined as a password parameter.
    /// </summary>
    public static string TeamCityParameter(string name, string value) =>
        $"##teamcity[setParameter name='env.{EscapeTeamCity(name)}' value='{EscapeTeamCity(value)}']\n";

    /// <summary>
    /// A line of a Java <c>.properties</c> file. Characters outside printable ASCII are written as <c>\uXXXX</c>,
    /// since <c>.properties</c> files are read as ISO-8859-1 by default.
    /// </summary>
    public static string PropertiesLine(string name, string value) =>
        $"{EscapeProperties(name, isKey: true)}={EscapeProperties(value, isKey: false)}\n";

    private static string EscapeTeamCity(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            builder.Append(
                c switch
                {
                    '|' => "||",
                    '\'' => "|'",
                    '\n' => "|n",
                    '\r' => "|r",
                    '[' => "|[",
                    ']' => "|]",
                    '\u0085' => "|x",
                    '\u2028' => "|l",
                    '\u2029' => "|p",
                    _ => c.ToString(),
                }
            );
        }

        return builder.ToString();
    }

    private static string EscapeProperties(string value, bool isKey)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            switch (c)
            {
                case '\\':
                    builder.Append(@"\\");
                    break;
                case '\n':
                    builder.Append(@"\n");
                    break;
                case '\r':
                    builder.Append(@"\r");
                    break;
                case '\t':
                    builder.Append(@"\t");
                    break;
                case '\f':
                    builder.Append(@"\f");
                    break;
                // the separators and comment characters of a key, and the leading space of a value, which would be
                // skipped
                case ' ' when isKey || builder.Length == 0:
                case '=' or ':' when isKey:
                case '#' or '!' when isKey || builder.Length == 0:
                    builder.Append('\\').Append(c);
                    break;
                case < ' ' or > '~':
                    builder.Append(@"\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        return builder.ToString();
    }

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
    /// A <c>.env</c> line. The value is single-quoted, which <c>.env</c> readers (Node.js <c>--env-file</c>, the
    /// <c>dotenv</c> npm package, Docker Compose) read literally, so <c>$</c>, <c>"</c> and <c>\</c> survive. A value
    /// with a single quote or a line break can't be single-quoted, so it's double-quoted and escaped with backslashes,
    /// which not every reader undoes the same way.
    /// </summary>
    public static string DotEnvLine(string name, string value)
    {
        if (value.IndexOfAny(['\'', '\r', '\n']) < 0)
        {
            return $"{name}='{value}'\n";
        }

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
