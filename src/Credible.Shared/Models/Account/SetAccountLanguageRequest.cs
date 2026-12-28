namespace Credible.Shared.Models.Account;

/// <summary>
/// Sets the language the signed-in user sees Credible in.
/// </summary>
/// <param name="Language">One of <see cref="Languages.Supported"/>, or null for the browser's language.</param>
public record SetAccountLanguageRequest(string? Language);
