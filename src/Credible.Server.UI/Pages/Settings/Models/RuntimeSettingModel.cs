using System.Globalization;
using Credible.Shared.Models.Settings;

namespace Credible.Server.UI.Pages.Settings.Models;

/// <summary>
/// A runtime setting being edited on the Settings page.
/// </summary>
public sealed class RuntimeSettingModel
{
    public RuntimeSettingModel(RuntimeSetting setting)
    {
        Setting = setting;
        Draft = setting.IsSensitive ? null : setting.Value;
        Units = SettingUnits.For(setting.Type);
        ShowAmount();
    }

    /// <summary>
    /// The number entered for a setting entered with a unit (see <see cref="Units"/>), in <see cref="Unit"/>.
    /// </summary>
    public string? Amount { get; private set; }

    /// <summary>
    /// Why the <see cref="Amount"/> isn't valid, or null if it is.
    /// </summary>
    public string? AmountError { get; private set; }

    /// <summary>
    /// The unit of the <see cref="Amount"/>; null if the setting isn't entered with a unit.
    /// </summary>
    public SettingUnit? Unit { get; private set; }

    /// <summary>
    /// The units the value can be entered in, e.g. seconds and minutes for a duration; null if it's entered as is.
    /// </summary>
    public IReadOnlyList<SettingUnit>? Units { get; }

    /// <summary>
    /// The value entered. For a sensitive setting, empty unless a new value is entered: the current one isn't known.
    /// </summary>
    public string? Draft { get; set; }

    /// <summary>
    /// Whether the value is changed, so it's saved.
    /// </summary>
    public bool IsChanged =>
        IsResetPending || (Setting.IsSensitive ? !string.IsNullOrEmpty(Draft) : (Draft ?? "") != (Setting.Value ?? ""));

    /// <summary>
    /// Whether the database value is removed on save, so the setting goes back to its default.
    /// </summary>
    public bool IsResetPending { get; private set; }

    public RuntimeSetting Setting { get; }

    /// <summary>
    /// Whether the switch of a boolean setting is on.
    /// </summary>
    public bool IsOn => string.Equals(Draft, "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The change to send, or null if it's unchanged.
    /// </summary>
    public RuntimeSettingChange? ToChange()
    {
        if (!IsChanged)
        {
            return null;
        }

        return new RuntimeSettingChange(Setting.Key, IsResetPending ? null : Draft ?? "");
    }

    /// <summary>
    /// Goes back to the default on save.
    /// </summary>
    public void Reset()
    {
        IsResetPending = true;
        Draft = Setting.IsSensitive ? null : Setting.DefaultValue;
        ShowAmount();
    }

    /// <summary>
    /// Sets the number entered for a setting entered with a unit, which cancels a pending reset.
    /// </summary>
    /// <param name="amount">The number, in <see cref="Unit"/>.</param>
    public void SetAmount(string? amount)
    {
        IsResetPending = false;
        Amount = amount;
        UpdateDraftFromAmount();
    }

    /// <summary>
    /// Sets the unit of the number entered, which keeps the number, so it changes the value.
    /// </summary>
    /// <param name="name">The unit's <see cref="SettingUnit.Name"/>.</param>
    public void SetUnit(string? name)
    {
        var unit = Units?.FirstOrDefault(u => u.Name == name);
        if (unit == null || unit == Unit)
        {
            return;
        }

        IsResetPending = false;
        Unit = unit;
        UpdateDraftFromAmount();
    }

    /// <summary>
    /// Sets the value entered, which cancels a pending reset.
    /// </summary>
    /// <param name="value">The value.</param>
    public void SetDraft(string? value)
    {
        IsResetPending = false;
        Draft = value;
    }

    // shows the value as a number in the largest unit it's a whole number of
    private void ShowAmount()
    {
        if (Units == null)
        {
            return;
        }

        AmountError = null;
        var value = SettingUnits.Parse(Setting.Type, Draft);
        if (value == null)
        {
            Unit ??= Units[0];
            Amount = Draft;
            return;
        }

        Unit = SettingUnits.BestUnit(Units, value.Value);
        Amount = SettingUnits.ToAmount(value.Value, Unit);
    }

    private void UpdateDraftFromAmount()
    {
        if (Unit == null)
        {
            return;
        }

        AmountError = null;
        if (
            !decimal.TryParse(
                Amount?.Trim(),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var amount
            )
        )
        {
            // still a change, so the action bar shows it; it can't be saved until it's fixed
            AmountError = "Enter a number of 0 or more.";
            Draft = Amount;
            return;
        }

        try
        {
            Draft = SettingUnits.Format(Setting.Type, amount * Unit.Factor);
        }
        catch (OverflowException)
        {
            AmountError = "Enter a smaller number.";
            Draft = Amount;
        }
    }
}
