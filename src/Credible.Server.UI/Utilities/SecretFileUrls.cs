namespace Credible.Server.UI.Utilities;

public static class SecretFileUrls
{
    /// <summary>
    /// The URL that downloads the file of a file secret with a one-time token.
    /// </summary>
    /// <param name="baseAddress">The API's base address, without a trailing slash.</param>
    /// <param name="secretUid">The secret.</param>
    /// <param name="environment">The environment's name, or null for the default file.</param>
    /// <param name="oneTimeToken">The one-time token.</param>
    public static string Get(string? baseAddress, Guid secretUid, string? environment, string? oneTimeToken)
    {
        var query = $"ott={Uri.EscapeDataString(oneTimeToken ?? "")}";
        if (!string.IsNullOrEmpty(environment))
        {
            query = $"environment={Uri.EscapeDataString(environment)}&{query}";
        }

        return $"{baseAddress}/Secrets/File/{secretUid}?{query}";
    }
}
