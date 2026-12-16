using System.Text;

namespace Credible.CLI.Commands;

/// <summary>
/// Asks before a destructive change (deleting a secret or a folder): on a terminal the user answers, in a pipeline
/// <c>--yes</c> confirms it, as nobody can answer there.
/// </summary>
public static class Confirmation
{
    public static readonly Option<bool> YesOption = new("--yes", "-y")
    {
        Description = "Don't ask for confirmation (needed when stdin isn't a terminal, e.g. in a pipeline)",
    };

    /// <summary>
    /// Returns if the change is confirmed, by <see cref="YesOption"/> or by the user's answer.
    /// </summary>
    /// <param name="environment">The process environment, for stdin.</param>
    /// <param name="parseResult">The command line, for <see cref="YesOption"/>.</param>
    /// <param name="question">The question, e.g. <c>Delete the secret Apps/Db?</c></param>
    /// <exception cref="CliException">Not confirmed: <see cref="Globals.ExitCodes.InvalidArgument"/> without a
    /// terminal, <see cref="Globals.ExitCodes.UnknownError"/> when the user says no (nothing changed).</exception>
    public static void Require(ICliEnvironment environment, ParseResult parseResult, string question)
    {
        if (parseResult.GetValue(YesOption))
        {
            return;
        }

        if (environment.IsInputRedirected)
        {
            throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                true,
                $"{question} Nobody can answer without a terminal: add --yes to confirm."
            );
        }

        // stderr, so stdout stays for command output
        Console.Error.Write($"{question} [y/N] ");
        using var reader = new StreamReader(environment.OpenStandardInput(), Encoding.UTF8);
        var answer = reader.ReadLine()?.Trim();
        if (
            !string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new CliException(Globals.ExitCodes.UnknownError, true, "Cancelled; nothing was changed.");
        }
    }
}
