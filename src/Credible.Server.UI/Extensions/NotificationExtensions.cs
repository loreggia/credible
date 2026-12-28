using System.Net;

namespace Credible.Server.UI.Extensions;

/// <summary>
/// Shows the app's feedback messages as Fluent UI toasts. Errors stay until the user dismisses them.
/// </summary>
public static class NotificationExtensions
{
    public static Task ShowSuccessAsync(this INotificationService notifications, string message)
    {
        return ShowAsync(notifications, ToastIntent.Success, message);
    }

    public static Task ShowWarningAsync(this INotificationService notifications, string message)
    {
        return ShowAsync(notifications, ToastIntent.Warning, message);
    }

    public static Task ShowErrorAsync(this INotificationService notifications, string message, string? details = null)
    {
        return ShowAsync(notifications, ToastIntent.Error, message, details);
    }

    /// <summary>
    /// Shows an error that isn't tied to a form, e.g. when a list fails to load. Aborted requests aren't shown, see
    /// <see cref="ExceptionExtensions.IsCancellation" />.
    /// </summary>
    /// <param name="notifications">The notification service.</param>
    /// <param name="ex">The exception.</param>
    public static Task HandleExceptionAsync(this INotificationService notifications, Exception ex)
    {
        return ex.ToErrorResponse() is { } error ? notifications.ShowErrorAsync(error.Message) : Task.CompletedTask;
    }

    /// <summary>
    /// Confirms a change made outside a dialog, e.g. a deletion from a list, or shows why the server refused it: the
    /// server's message, with the validation errors below it. A dialog shows its errors in a <c>FormError</c> instead.
    /// </summary>
    /// <param name="notifications">The notification service.</param>
    /// <param name="response">The response to the save or delete request.</param>
    public static async Task HandleResponseAsync(this INotificationService notifications, HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var error = (await response.GetErrorResponseAsync())!;
            var details = string.Join(
                " ",
                error.Details.Select(d => d.Description).Where(d => !string.IsNullOrWhiteSpace(d))
            );
            await notifications.ShowErrorAsync(error.Message, details.Length > 0 ? details : null);
            return;
        }

        var message =
            response.RequestMessage?.Method == HttpMethod.Delete ? CommonTexts.ItemRemoved : CommonTexts.ChangesSaved;
        await notifications.ShowSuccessAsync(message);
    }

    private static Task ShowAsync(
        INotificationService notifications,
        ToastIntent intent,
        string message,
        string? details = null
    )
    {
        return notifications.ShowToastAsync(options =>
        {
            options.Intent = intent;
            // both are HTML to Fluent UI, which doesn't show the toast if a name in them looks like an unsafe tag
            options.Title = WebUtility.HtmlEncode(message);
            options.Message = WebUtility.HtmlEncode(details);
            options.AllowDismiss = true;

            // errors stay until they are dismissed, the others use the default lifetime
            if (intent == ToastIntent.Error)
            {
                options.Lifetime = TimeSpan.Zero;
            }
        });
    }
}
