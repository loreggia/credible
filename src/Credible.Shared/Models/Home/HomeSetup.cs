namespace Credible.Shared.Models.Home;

/// <summary>
/// How far the server is set up, which decides how prominently the home page shows its getting started steps.
/// </summary>
/// <param name="HasSecrets">Whether there's at least one secret.</param>
/// <param name="HasClients">Whether there's at least one client that pipelines can use.</param>
public sealed record HomeSetup(bool HasSecrets, bool HasClients)
{
    /// <summary>
    /// Whether there's a secret and a client to fetch it with.
    /// </summary>
    public bool IsSetUp => HasSecrets && HasClients;
}
