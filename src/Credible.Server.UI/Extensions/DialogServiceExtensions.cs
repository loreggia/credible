namespace Credible.Server.UI.Extensions;

public static class DialogServiceExtensions
{
    /// <summary>
    /// Asks the user to confirm an action.
    /// </summary>
    /// <param name="dialogService">The dialog service.</param>
    /// <param name="title">The dialog's title.</param>
    /// <param name="message">The question.</param>
    /// <param name="confirmText">The text of the button that confirms, naming the action (e.g. "Delete").</param>
    /// <returns><c>true</c> when the user confirmed.</returns>
    public static async Task<bool> ConfirmAsync(
        this IDialogService dialogService,
        string title,
        string message,
        string confirmText
    )
    {
        var result = await dialogService.ShowConfirmationAsync(message, title, confirmText, "Cancel");
        return !result.Cancelled;
    }
}
