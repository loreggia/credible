using System.Text.Json;
using Credible.Shared.Models;

namespace Credible.Server.UI.Extensions;

public static class HttpResponseMessageExtensions
{
    /// <summary>
    /// Reads why a request failed: the error the server sent, or the status when the response has no error body.
    /// </summary>
    /// <param name="message">The response.</param>
    /// <returns>The error, or null when the request succeeded.</returns>
    public static async Task<ErrorResponse?> GetErrorResponseAsync(this HttpResponseMessage message)
    {
        if (message.IsSuccessStatusCode)
        {
            return null;
        }

        try
        {
            var error = await message.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ErrorResponse);
            if (!string.IsNullOrWhiteSpace(error?.Message))
            {
                return error;
            }
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // e.g. an empty body or a proxy's error page
        }

        var reason = message.ReasonPhrase ?? message.StatusCode.ToString();
        return new ErrorResponse(string.Format(CultureInfo.CurrentCulture, CommonTexts.RequestFailed, reason));
    }
}
