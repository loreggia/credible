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
    }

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
}
