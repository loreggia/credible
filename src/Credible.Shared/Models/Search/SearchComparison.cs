using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Credible.Shared.Resources;

namespace Credible.Shared.Models.Search;

/// <summary>
/// The value of a date operator such as <c>expires:&lt;14d</c> or <c>updated:&gt;2026-01-01</c>: <c>&lt;</c> or
/// <c>&gt;</c>, then a date (<c>yyyy-MM-dd</c>, UTC) or a duration from now in hours, days or weeks
/// (<c>12h</c>, <c>14d</c>, <c>2w</c>).
/// </summary>
/// <param name="IsLess">Whether it's <c>&lt;</c>: before the date, or less than the duration away.</param>
/// <param name="Duration">The duration, or null for a date.</param>
/// <param name="Date">The date, or null for a duration.</param>
public readonly record struct SearchComparison(bool IsLess, TimeSpan? Duration, DateOnly? Date)
{
    /// <summary>
    /// How the value is written, for error messages.
    /// </summary>
    public static string Format => SearchQueryTexts.ComparisonFormat;

    public static bool TryParse(string? value, [NotNullWhen(true)] out SearchComparison? comparison)
    {
        comparison = null;
        if (string.IsNullOrEmpty(value) || value.Length < 3 || value[0] is not ('<' or '>'))
        {
            return false;
        }

        var isLess = value[0] == '<';
        var rest = value[1..];
        if (DateOnly.TryParseExact(rest, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            comparison = new SearchComparison(isLess, null, date);
            return true;
        }

        if (
            !int.TryParse(rest[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
            || amount > 100_000
        )
        {
            return false;
        }

        TimeSpan? duration = char.ToLowerInvariant(rest[^1]) switch
        {
            'h' => TimeSpan.FromHours(amount),
            'd' => TimeSpan.FromDays(amount),
            'w' => TimeSpan.FromDays(amount * 7),
            _ => null,
        };
        if (duration == null)
        {
            return false;
        }

        comparison = new SearchComparison(isLess, duration, null);
        return true;
    }

    /// <summary>
    /// Whether a date matches. For a date: whether it's before (<c>&lt;</c>) or after (<c>&gt;</c>) it. For a
    /// duration in the future (<paramref name="isPast"/> false, e.g. <c>expires:&lt;14d</c>): whether it's less or
    /// more than the duration from now. In the past (e.g. <c>updated:&lt;30d</c>): whether it's less or more than
    /// the duration ago.
    /// </summary>
    /// <param name="value">The date to compare.</param>
    /// <param name="now">The current time.</param>
    /// <param name="isPast">Whether a duration counts back from now.</param>
    public bool Matches(DateTimeOffset value, DateTimeOffset now, bool isPast)
    {
        if (Date is { } date)
        {
            var bound = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            return IsLess ? value < bound : value > bound;
        }

        var duration = Duration ?? TimeSpan.Zero;
        if (isPast)
        {
            // less than 30 days ago is later than 30 days before now
            var since = now - duration;
            return IsLess ? value > since : value < since;
        }

        var until = now + duration;
        return IsLess ? value < until : value > until;
    }
}
