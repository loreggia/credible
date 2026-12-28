using System.Globalization;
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
            ? string.Create(CultureInfo.InvariantCulture, $"{path} expired on {expiresAt:yyyy-MM-dd}.")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{path} expired on {expiresAt:yyyy-MM-dd} for {environment}."
            );
}
