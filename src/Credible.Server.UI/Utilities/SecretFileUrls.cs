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
    /// <param name="version">A version of the file instead of the current one, or null.</param>
    public static string Get(
        string? baseAddress,
        Guid secretUid,
        string? environment,
        string? oneTimeToken,
        int? version = null
    )
    {
        var query = $"ott={Uri.EscapeDataString(oneTimeToken ?? "")}";
        if (version != null)
        {
            query = $"version={version}&{query}";
        }

        if (!string.IsNullOrEmpty(environment))
        {
            query = $"environment={Uri.EscapeDataString(environment)}&{query}";
        }

        return $"{baseAddress}/Secrets/File/{secretUid}?{query}";
    }
}
