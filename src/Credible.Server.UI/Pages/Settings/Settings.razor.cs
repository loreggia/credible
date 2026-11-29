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

    private bool HasChanges => _settings?.Any(s => s.IsChanged) == true;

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

    // the description, what a reset goes back to, and whether a restart is needed
    private static string Description(RuntimeSettingModel model)
    {
        var parts = new List<string?> { model.Setting.Description, DefaultHint(model) };
        if (model.Setting.RequiresRestart)
        {
            parts.Add("Takes effect after a restart.");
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
            ? "Resetting removes the value."
            : $"Resetting goes back to {setting.DefaultValue}.";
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
            return model.IsResetPending ? "Removed on save"
                : setting.HasValue ? "Set; enter a new value to change it"
                : "Not set";
        }

        return setting.Type == RuntimeSettingType.Duration ? "hh:mm:ss" : null;
    }

    private void Discard()
    {
        _error = null;
        _settings = _settings?.Select(s => new RuntimeSettingModel(s.Setting)).ToList();
    }

    private async Task SaveAsync()
    {
        if (_settings == null)
        {
            return;
        }

        _error = null;
        _isSaving = true;
        try
        {
            var changes = _settings.Select(s => s.ToChange()).OfType<RuntimeSettingChange>().ToList();
            using var response = await HttpClient.PutAsJsonAsync(
                "Settings/Runtime",
                new UpdateRuntimeSettingsRequest(changes),
                GeneratedJsonContext.Default.UpdateRuntimeSettingsRequest
            );

            _error = await response.GetErrorResponseAsync();
            if (_error is null)
            {
                Show(await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.RuntimeSettingsResponse));
                await Notifications.ShowSuccessAsync("Changes saved.");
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
