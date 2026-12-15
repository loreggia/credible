using Credible.Shared.Models.Clients;

namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// An external identity a client trusts (workload identity federation): a CI job whose OIDC id token has this issuer and
/// audience and matches the subject and claim conditions authenticates as the client, without a key.
/// </summary>
public class FederatedCredentialEntity : Entity
{
    /// <summary>
    /// The ID (not the client ID) of the OpenIddict application of the client.
    /// </summary>
    [MaxLength(450)]
    public string ApplicationId { get; set; } = null!;

    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>
    /// The CI system it was set up for; only the UI's presets use it.
    /// </summary>
    public FederatedProvider Provider { get; set; }

    [MaxLength(500)]
    public string Issuer { get; set; } = null!;

    [MaxLength(500)]
    public string Audience { get; set; } = null!;

    /// <summary>
    /// The subject the id token must have; <c>*</c> matches any text. Null to match on the claim conditions only.
    /// </summary>
    [MaxLength(1000)]
    public string? Subject { get; set; }

    /// <summary>
    /// Further claims the id token must have, by claim name (stored as JSON).
    /// </summary>
    public Dictionary<string, string> ClaimConditions { get; set; } = [];

    /// <summary>
    /// When a pipeline last authenticated with the credential.
    /// </summary>
    public DateTimeOffset? LastUsedAt { get; set; }
}
