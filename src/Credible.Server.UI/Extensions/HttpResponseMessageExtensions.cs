using Credible.Shared.Models;

namespace Credible.Server.UI.Extensions;

public static class HttpResponseMessageExtensions
{
    public static async Task<ErrorResponse?> GetErrorResponseAsync(this HttpResponseMessage message)
    {
        if (message.IsSuccessStatusCode)
        {
            return null;
        }

        try
        {
            return await message.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ErrorResponse);
        }
        catch
        {
            return null;
        }
    }
}
