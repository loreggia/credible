namespace Credible.Server.UI.Extensions;

public static class DialogServiceExtensions
{
    /// <summary>
    /// Opens a create or edit form in a side panel at the right, at the standard width: every form opens this way,
    /// centred dialogs are only for confirmations and notifications.
    /// </summary>
    /// <typeparam name="TDialog">The form's component.</typeparam>
    /// <param name="dialogService">The dialog service.</param>
    /// <param name="title">The panel's title.</param>
    /// <param name="configure">Sets the form's parameters.</param>
    /// <returns>The result of the form; its task completes when the panel closes.</returns>
    public static Task<DialogResult> ShowPanelAsync<TDialog>(
        this IDialogService dialogService,
        string title,
        Action<DialogOptions> configure
    )
        where TDialog : ComponentBase =>
        dialogService.ShowDrawerAsync<TDialog>(options =>
        {
            options.Header.Title = title;
            options.Alignment = DialogAlignment.End;
            options.Size = DialogSize.Medium;
            configure(options);
        });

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
