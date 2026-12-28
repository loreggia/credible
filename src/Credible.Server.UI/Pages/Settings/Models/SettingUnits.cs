using Credible.Shared.Models.Settings;

namespace Credible.Server.UI.Pages.Settings.Models;

/// <summary>
/// A unit a setting's value can be entered in.
/// </summary>
/// <param name="Name">What identifies it, e.g. <c>MB</c>; <see cref="SettingUnits.UnitText"/> is what's shown.</param>
/// <param name="Factor">How many of the stored unit (seconds, bytes) one of it is.</param>
public sealed record SettingUnit(string Name, decimal Factor);

/// <summary>
/// The units of the setting types that are entered as a number with a unit (durations and sizes), and the conversion
/// between the number and the stored value (e.g. <c>00:00:10</c>, <c>5242880</c>).
/// </summary>
public static class SettingUnits
{
    // the choices whose stored value (an enum's name) isn't how it's written
    private static readonly Dictionary<string, string> ChoiceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Smtp"] = "SMTP",
    };

    private static readonly IReadOnlyList<SettingUnit> Durations =
    [
        new("seconds", 1),
        new("minutes", 60),
        new("hours", 60 * 60),
        new("days", 24 * 60 * 60),
    ];

    private static readonly IReadOnlyList<SettingUnit> Sizes =
    [
        new("bytes", 1),
        new("KB", 1024),
        new("MB", 1024 * 1024),
        new("GB", 1024 * 1024 * 1024),
    ];

    /// <summary>
    /// The units of a setting type, smallest first, or null if its value isn't entered with a unit.
    /// </summary>
    /// <param name="type">The setting type.</param>
    public static IReadOnlyList<SettingUnit>? For(RuntimeSettingType type) =>
        type switch
        {
            RuntimeSettingType.Duration => Durations,
            RuntimeSettingType.ByteSize => Sizes,
            _ => null,
        };

    /// <summary>
    /// The largest unit the value is a whole number of, so it's shown as e.g. 5 MB rather than 5242880 bytes.
    /// </summary>
    /// <param name="units">The units.</param>
    /// <param name="value">The value in the stored unit.</param>
    public static SettingUnit BestUnit(IReadOnlyList<SettingUnit> units, decimal value) =>
        value == 0 ? units[0] : units.Last(u => value % u.Factor == 0 || u == units[0]);

    /// <summary>
    /// A number in the stored unit as a number of <paramref name="unit"/>, e.g. <c>5</c> for 5242880 bytes in MB.
    /// </summary>
    /// <param name="value">The number in the stored unit.</param>
    /// <param name="unit">The unit.</param>
    public static string ToAmount(decimal value, SettingUnit unit) =>
        (value / unit.Factor).ToString("0.############", CultureInfo.InvariantCulture);

    /// <summary>
    /// A stored value for people, e.g. <c>10 seconds</c> for <c>00:00:10</c> or <c>SMTP</c> for <c>Smtp</c>, or the
    /// value as is if there's no other way to write it or it isn't valid.
    /// </summary>
    /// <param name="type">The setting type.</param>
    /// <param name="value">The stored value.</param>
    public static string? Describe(RuntimeSettingType type, string? value)
    {
        if (type == RuntimeSettingType.Choice && value != null)
        {
            return ChoiceNames.GetValueOrDefault(value, value);
        }

        if (type == RuntimeSettingType.Language)
        {
            return Languages.All.FirstOrDefault(l => l.Tag == value)?.Name ?? value;
        }

        var units = For(type);
        if (units == null || Parse(type, value) is not { } number)
        {
            return value;
        }

        var unit = BestUnit(units, number);
        var amount = number / unit.Factor;
        return string.Format(
            CultureInfo.CurrentCulture,
            AmountText(unit.Name, amount == 1),
            amount.ToString("0.############", CultureInfo.CurrentCulture)
        );
    }

    /// <summary>
    /// The unit as it's shown, e.g. <c>minutes</c>.
    /// </summary>
    /// <param name="name">The unit's <see cref="SettingUnit.Name"/>.</param>
    public static string UnitText(string name) =>
        name switch
        {
            "seconds" => SettingsTexts.UnitSeconds,
            "minutes" => SettingsTexts.UnitMinutes,
            "hours" => SettingsTexts.UnitHours,
            "days" => SettingsTexts.UnitDays,
            "bytes" => SettingsTexts.UnitBytes,
            _ => name,
        };

    private static string AmountText(string name, bool isOne) =>
        name switch
        {
            "seconds" => isOne ? SettingsTexts.OneSecond : SettingsTexts.ManySeconds,
            "minutes" => isOne ? SettingsTexts.OneMinute : SettingsTexts.ManyMinutes,
            "hours" => isOne ? SettingsTexts.OneHour : SettingsTexts.ManyHours,
            "days" => isOne ? SettingsTexts.OneDay : SettingsTexts.ManyDays,
            "bytes" => isOne ? SettingsTexts.OneByte : SettingsTexts.ManyBytes,
            _ => $"{{0}} {name}",
        };

    /// <summary>
    /// The stored value as a number in the stored unit (seconds, bytes), or null if it isn't valid.
    /// </summary>
    /// <param name="type">The setting type.</param>
    /// <param name="value">The stored value.</param>
    public static decimal? Parse(RuntimeSettingType type, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return type switch
        {
            RuntimeSettingType.Duration when TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var duration) =>
                duration.Ticks / (decimal)TimeSpan.TicksPerSecond,
            RuntimeSettingType.ByteSize
                when long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size) => size,
            _ => null,
        };
    }

    /// <summary>
    /// The value to store for a number in the stored unit (seconds, bytes); sizes are rounded to whole bytes.
    /// </summary>
    /// <param name="type">The setting type.</param>
    /// <param name="value">The number.</param>
    /// <exception cref="OverflowException">The value is too large.</exception>
    public static string Format(RuntimeSettingType type, decimal value) =>
        type == RuntimeSettingType.Duration
            ? new TimeSpan(decimal.ToInt64(decimal.Round(value * TimeSpan.TicksPerSecond))).ToString(
                "c",
                CultureInfo.InvariantCulture
            )
            : decimal.ToInt64(decimal.Round(value)).ToString(CultureInfo.InvariantCulture);
}
