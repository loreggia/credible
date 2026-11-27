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

    public static Task ShowErrorAsync(this INotificationService notifications, string message)
    {
        return ShowAsync(notifications, ToastIntent.Error, message);
    }

    public static Task HandleExceptionAsync(this INotificationService notifications, Exception ex)
    {
        return notifications.ShowErrorAsync($"An error occurred: {ex.Message}");
    }

    public static Task HandleResponseAsync(this INotificationService notifications, HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            return notifications.ShowErrorAsync($"Could not save data: {response.ReasonPhrase}");
        }

        var message = response.RequestMessage?.Method == HttpMethod.Delete ? "Item removed." : "Changes saved.";
        return notifications.ShowSuccessAsync(message);
    }

    private static Task ShowAsync(INotificationService notifications, ToastIntent intent, string message)
    {
        return notifications.ShowToastAsync(options =>
        {
            options.Intent = intent;
            options.Title = message;
            options.AllowDismiss = true;

            // errors stay until they are dismissed, the others use the default lifetime
            if (intent == ToastIntent.Error)
            {
                options.Lifetime = TimeSpan.Zero;
            }
        });
    }
}
