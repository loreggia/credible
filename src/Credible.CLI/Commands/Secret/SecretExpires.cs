using System.Globalization;
using System.Text.RegularExpressions;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// The expiry of a value that's set: an ISO 8601 date or date and time (<c>2027-03-01</c>,
/// <c>2027-03-01T12:00:00Z</c>; without an offset in UTC), or a duration from now in days, hours or minutes
/// (<c>90d</c>, <c>12h</c>, <c>30m</c>).
/// </summary>
public static partial class SecretExpires
{
    public static readonly Option<string> Option = new("--expires")
    {
        Description =
            "When the value expires: a date or date and time ('2027-03-01', '2027-03-01T12:00:00Z'; UTC without an offset) or a duration from now ('90d', '12h', '30m') [default: it doesn't expire]",
    };

    static SecretExpires()
    {
        Option.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<string>() is { } value && !TryParse(value, TimeProvider.System, out _))
            {
                result.AddError(
                    $"'{value}' isn't a date ('2027-03-01', '2027-03-01T12:00:00Z') or a duration ('90d', '12h', '30m')."
                );
            }
        });
    }

    /// <summary>
    /// Parses an expiry.
    /// </summary>
    /// <param name="value">The date or the duration.</param>
    /// <param name="timeProvider">The time a duration counts from.</param>
    /// <param name="expiresAt">When the value expires.</param>
    /// <returns>Whether <paramref name="value"/> is an expiry.</returns>
    public static bool TryParse(string value, TimeProvider timeProvider, out DateTimeOffset expiresAt)
    {
        value = value.Trim();
        if (DurationPattern().Match(value) is { Success: true } match)
        {
            var amount = int.Parse(match.Groups["amount"].Value, CultureInfo.InvariantCulture);
            var duration = match.Groups["unit"].Value.ToLowerInvariant() switch
            {
                "d" => TimeSpan.FromDays(amount),
                "h" => TimeSpan.FromHours(amount),
                _ => TimeSpan.FromMinutes(amount),
            };
            expiresAt = timeProvider.GetUtcNow() + duration;
            return amount > 0;
        }

        return DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out expiresAt
            ) && DatePattern().IsMatch(value);
    }

    [GeneratedRegex(@"^(?<amount>\d{1,6})(?<unit>[dhmDHM])$")]
    private static partial Regex DurationPattern();

    // ISO 8601 only, so e.g. '03/01/2027' isn't read one way or the other
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}([T ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:?\d{2})?)?$")]
    private static partial Regex DatePattern();
}
