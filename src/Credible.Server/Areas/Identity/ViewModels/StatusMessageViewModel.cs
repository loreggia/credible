namespace Credible.Server.Areas.Identity.ViewModels;

/// <summary>
/// The result of an action, shown at the top of a page.
/// </summary>
/// <param name="Text">The message, or null if there is none.</param>
/// <param name="IsError">Whether the action failed.</param>
public sealed record StatusMessageViewModel(string? Text, bool IsError = false);
