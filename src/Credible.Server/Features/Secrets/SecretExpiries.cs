using System.Globalization;
using Credible.Server.Resources;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.Options;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Tells whether secret values have expired or expire soon, by <see cref="SecretsOptions.ExpiryWarningDays"/>.
/// </summary>
public sealed class SecretExpiries
{
    private readonly IOptionsMonitor<SecretsOptions> _options;
    private readonly TimeProvider _timeProvider;

    public SecretExpiries(IOptionsMonitor<SecretsOptions> options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Whether expired values are refused, see <see cref="SecretsOptions.BlockExpired"/>.
    /// </summary>
    public bool BlockExpired => _options.CurrentValue.BlockExpired;

    /// <summary>
    /// The current time.
    /// </summary>
    public DateTimeOffset Now => _timeProvider.GetUtcNow();

    /// <summary>
    /// The latest expiry that counts as expiring soon.
    /// </summary>
    public DateTimeOffset WarningLimit => Now.AddDays(_options.CurrentValue.ExpiryWarningDays);

    /// <summary>
    /// The expiry of a value.
    /// </summary>
    /// <param name="expiresAt">When the value expires, or null.</param>
    /// <returns>The expiry, or null if the value doesn't expire.</returns>
    public SecretExpiry? Of(DateTimeOffset? expiresAt)
    {
        if (expiresAt is not { } at)
        {
            return null;
        }

        var expired = at <= Now;
        return new SecretExpiry(at, expired, !expired && at <= WarningLimit);
    }

    /// <summary>
    /// Whether a value with this expiry is refused, because it has expired and expired values are blocked.
    /// </summary>
    /// <param name="expiresAt">When the value expires, or null.</param>
    public bool IsBlocked(DateTimeOffset? expiresAt) => BlockExpired && expiresAt is { } at && at <= Now;

    /// <summary>
    /// The message for a value that has expired, e.g. <c>Apps/Db expired on 2026-11-20.</c>
    /// </summary>
    /// <param name="path">The secret's path.</param>
    /// <param name="environment">The environment of the override, or null for the default value.</param>
    /// <param name="expiresAt">When it expired.</param>
    public static string ExpiredMessage(string path, string? environment, DateTimeOffset expiresAt) =>
        environment == null
            ? string.Format(CultureInfo.CurrentCulture, SecretsTexts.Expired, path, FormatDate(expiresAt))
            : string.Format(
                CultureInfo.CurrentCulture,
                SecretsTexts.ExpiredFor,
                path,
                FormatDate(expiresAt),
                environment
            );

    /// <summary>
    /// The message for a value that has expired or expires soon, e.g. <c>Apps/Db expires in 6 days.</c>
    /// </summary>
    /// <param name="path">The secret's path.</param>
    /// <param name="expiry">When the value expires.</param>
    /// <param name="now">The current time.</param>
    public static string WarningMessage(string path, SecretExpiry expiry, DateTimeOffset now)
    {
        if (expiry.IsExpired || expiry.ExpiresAt <= now)
        {
            return ExpiredMessage(path, null, expiry.ExpiresAt);
        }

        return expiry.DaysLeft(now) switch
        {
            1 => string.Format(CultureInfo.CurrentCulture, SecretsTexts.ExpiresInOneDay, path),
            var days => string.Format(CultureInfo.CurrentCulture, SecretsTexts.ExpiresInDays, path, days),
        };
    }

    // the same in every language, as the CLI shows it
    private static string FormatDate(DateTimeOffset date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
