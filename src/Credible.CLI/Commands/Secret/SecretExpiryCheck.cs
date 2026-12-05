using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Warns about secret values that have expired or expire soon. The warnings are logged, so they go to stderr and
/// piped output stays clean.
/// </summary>
public static class SecretExpiryCheck
{
    public static readonly Option<bool> FailOnExpiredOption = new("--fail-on-expired")
    {
        Description = "Fail instead of warning when a secret value has expired",
    };

    /// <summary>
    /// Logs a warning for a value that has expired or expires soon, or an error for an expired one when
    /// <c>--fail-on-expired</c> is set.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="path">The secret's path.</param>
    /// <param name="value">The value.</param>
    /// <param name="parseResult">The command's parse result, for <see cref="FailOnExpiredOption"/>.</param>
    /// <returns>Whether the command goes on; false if it fails because the value has expired.</returns>
    public static bool Check(ILogger logger, string path, GetSecretValueResponse value, ParseResult parseResult) =>
        Check(logger, path, value.Expiry, parseResult);

    /// <inheritdoc cref="Check(ILogger, string, GetSecretValueResponse, ParseResult)"/>
    /// <param name="logger">The logger.</param>
    /// <param name="path">The secret's path.</param>
    /// <param name="expiry">The value's expiry, or null if it doesn't expire.</param>
    /// <param name="parseResult">The command's parse result, for <see cref="FailOnExpiredOption"/>.</param>
    public static bool Check(ILogger logger, string path, SecretExpiry? expiry, ParseResult parseResult)
    {
        if (expiry is null || !(expiry.IsExpired || expiry.IsExpiring))
        {
            return true;
        }

        var message = $"{path} {expiry.Describe(DateTimeOffset.UtcNow)}.";
        if (expiry.IsExpired && parseResult.GetValue(FailOnExpiredOption))
        {
            logger.LogError("{message}", message);
            return false;
        }

        logger.LogWarning("{message}", message);
        return true;
    }
}
