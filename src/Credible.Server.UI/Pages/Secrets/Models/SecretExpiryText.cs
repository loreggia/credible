using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Pages.Secrets.Models;

public static class SecretExpiryText
{
    /// <summary>
    /// The expiry as a label, e.g. "Expires in 6 days" or "Expired on 2026-11-20".
    /// </summary>
    /// <param name="expiry">The expiry.</param>
    public static string Of(SecretExpiry expiry)
    {
        var text = expiry.Describe(DateTimeOffset.UtcNow);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>
    /// The expiry of an environment's value as a sentence, e.g. "Production value expires in 6 days" or "Default value
    /// expired on 2026-11-20".
    /// </summary>
    /// <param name="expiry">The environment's expiry.</param>
    public static string Of(EnvironmentExpiry expiry) =>
        $"{expiry.EnvironmentName ?? "Default"} value {expiry.Expiry.Describe(DateTimeOffset.UtcNow)}";
}
