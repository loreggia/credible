using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Settings.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Settings;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Settings;

/// <summary>
/// The settings administrators can change at runtime, grouped by section. Changes are saved together, so the server
/// validates them together.
/// </summary>
public partial class Settings
{
    private ErrorResponse? _error;
    private bool _isSaving;
    private List<RuntimeSettingModel>? _settings;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Inject]
    public IPermissionsService PermissionsService { get; set; } = null!;

    // whether it can be saved: something changed, and every number with a unit is valid
    private bool CanSave =>
        ChangeCount > 0 && !_isSaving && _settings?.Where(Applies).All(s => s.AmountError == null) == true;

    // the changes that are saved: those of the settings that apply, so the hidden ones keep their values
    private int ChangeCount => _settings?.Where(Applies).Count(s => s.IsChanged) ?? 0;

    private string UnsavedText =>
        ChangeCount switch
        {
            0 => SettingsTexts.UnsavedNone,
            1 => SettingsTexts.UnsavedOne,
            var count => string.Format(CultureInfo.CurrentCulture, SettingsTexts.UnsavedMany, count),
        };

    protected override async Task OnInitializedAsync()
    {
        // the others see AreaAccess's message, and would only get a 403
        if (!(await PermissionsService.GetAsync()).IsAdmin)
        {
            return;
        }

        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Settings/Runtime",
                GeneratedJsonContext.Default.RuntimeSettingsResponse
            );
            Show(response);
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
    }

    // whether a setting applies with the values entered, e.g. the SendGrid settings only for the SendGrid provider
    private bool Applies(RuntimeSettingModel model)
    {
        var condition = model.Setting.AppliesWhen;
        if (condition == null)
        {
            return true;
        }

        var other = _settings?.FirstOrDefault(s => s.Setting.Key == condition.Key);
        return other == null || string.Equals(other.Draft, condition.Value, StringComparison.OrdinalIgnoreCase);
    }

    // the description, what a reset goes back to, and whether a restart is needed
    private static string Description(RuntimeSettingModel model)
    {
        var parts = new List<string?> { model.Setting.Description, DefaultHint(model) };
        if (model.Setting.RequiresRestart)
        {
            parts.Add(SettingsTexts.RestartRequired);
        }

        return string.Join(" ", parts.Where(p => !string.IsNullOrEmpty(p)));
    }

    private static string? DefaultHint(RuntimeSettingModel model)
    {
        var setting = model.Setting;
        if (setting.IsSensitive || setting.Source != RuntimeSettingSource.Database || model.IsResetPending)
        {
            return null;
        }

        return string.IsNullOrEmpty(setting.DefaultValue)
            ? SettingsTexts.ResetHintEmpty
            : string.Format(
                CultureInfo.CurrentCulture,
                SettingsTexts.ResetHint,
                SettingUnits.Describe(setting.Type, setting.DefaultValue)
            );
    }

    private static TextInputType InputType(RuntimeSetting setting) =>
        setting.IsSensitive ? TextInputType.Password
        : setting.Type == RuntimeSettingType.Integer ? TextInputType.Number
        : TextInputType.Text;

    private static string? Placeholder(RuntimeSettingModel model)
    {
        var setting = model.Setting;
        if (setting.IsSensitive)
        {
            return model.IsResetPending ? SettingsTexts.RemovedOnSave
                : setting.HasValue ? SettingsTexts.SetHidden
                : SettingsTexts.NotSet;
        }

        return null;
    }

    private void Discard()
    {
        _error = null;
        _settings = _settings?.Select(s => new RuntimeSettingModel(s.Setting)).ToList();
    }

    private async Task SaveAsync()
    {
        if (_settings == null || !CanSave)
        {
            return;
        }

        _error = null;
        _isSaving = true;
        try
        {
            var changes = _settings.Where(Applies).Select(s => s.ToChange()).OfType<RuntimeSettingChange>().ToList();
            using var response = await HttpClient.PutAsJsonAsync(
                "Settings/Runtime",
                new UpdateRuntimeSettingsRequest(changes),
                GeneratedJsonContext.Default.UpdateRuntimeSettingsRequest
            );

            _error = await response.GetErrorResponseAsync();
            if (_error is null)
            {
                Show(await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.RuntimeSettingsResponse));
                await Notifications.ShowSuccessAsync(CommonTexts.ChangesSaved);
            }
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
        finally
        {
            _isSaving = false;
        }
    }

    private void Show(RuntimeSettingsResponse? response)
    {
        _settings = response?.Settings.Select(s => new RuntimeSettingModel(s)).ToList() ?? [];
    }
}
