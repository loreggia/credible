using System.Net;

namespace Credible.Server.UI.Extensions;

public static class DialogServiceExtensions
{
    /// <summary>
    /// Opens a create or edit form in a side panel at the right, at the standard width: every form opens this way,
    /// centred dialogs are only for confirmations and notifications.
    /// </summary>
    /// <typeparam name="TDialog">The form's component.</typeparam>
    /// <param name="dialogService">The dialog service.</param>
    /// <param name="title">The panel's title, as plain text.</param>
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
            options.SetTitle(title);
            options.Alignment = DialogAlignment.End;
            options.Size = DialogSize.Medium;
            configure(options);
        });

    /// <summary>
    /// Sets the title of a dialog. It's HTML to Fluent UI, which throws if a name in it looks like an unsafe tag.
    /// </summary>
    /// <param name="options">The dialog's options.</param>
    /// <param name="title">The title, as plain text.</param>
    public static void SetTitle(this DialogOptions options, string title) =>
        options.Header.Title = WebUtility.HtmlEncode(title);

    /// <summary>
    /// Asks the user to confirm an action.
    /// </summary>
    /// <param name="dialogService">The dialog service.</param>
    /// <param name="title">The dialog's title.</param>
    /// <param name="message">The question, as plain text.</param>
    /// <param name="confirmText">The text of the button that confirms, naming the action (e.g. "Delete").</param>
    /// <returns><c>true</c> when the user confirmed.</returns>
    public static async Task<bool> ConfirmAsync(
        this IDialogService dialogService,
        string title,
        string message,
        string confirmText
    )
    {
        // HTML to Fluent UI, like the title of a dialog
        var result = await dialogService.ShowConfirmationAsync(
            WebUtility.HtmlEncode(message),
            title,
            confirmText,
            CommonTexts.Cancel
        );
        return !result.Cancelled;
    }
}
