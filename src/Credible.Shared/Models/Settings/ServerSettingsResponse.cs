namespace Credible.Shared.Models.Settings;

/// <summary>
/// The server settings that the UI needs before the user signs in.
/// </summary>
/// <param name="RegistrationEnabled">Whether visitors can create a local account on the registration page.</param>
public record ServerSettingsResponse(bool RegistrationEnabled);
