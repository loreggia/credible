namespace Credible.Server.UI.Extensions;

public static class SnackbarExtensions
{
    public static void HandleException(this ISnackbar snackbar, Exception ex)
    {
        snackbar.Add($"An error occurred: {ex.Message}", Severity.Error, options => options.RequireInteraction = true);
    }

    public static void HandleResponse(this ISnackbar snackbar, HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var message = "Changes saved.";

            if (response.RequestMessage?.Method == HttpMethod.Delete)
            {
                message = "Item removed.";
            }

            snackbar.Add(message, Severity.Success);
        }
        else
        {
            snackbar.Add($"Could not save data: {response.ReasonPhrase}", Severity.Error, options =>
                options.RequireInteraction = true
            );
        }
    }
}
