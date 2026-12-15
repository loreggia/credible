namespace Credible.Shared.Models.Clients;

/// <summary>
/// Adds a federated credential to a client, or changes one.
/// </summary>
/// <param name="ClientId">The client ID.</param>
/// <param name="Uid">The credential's uid when it's changed; null when it's added.</param>
/// <param name="Name">A name to tell the client's credentials apart.</param>
/// <param name="Provider">The CI system it's set up for, for the UI's presets.</param>
/// <param name="Issuer">The id token's issuer, one of the server's allowed issuers.</param>
/// <param name="Audience">The audience the id token must have.</param>
/// <param name="Subject">The subject the id token must have (<c>*</c> matches any text), or null to match on the claim
/// conditions only.</param>
/// <param name="ClaimConditions">Further claims the id token must have, by claim name; null for none.</param>
public sealed record SaveFederatedCredentialRequest(
    string ClientId,
    Guid? Uid,
    string Name,
    FederatedProvider Provider,
    string Issuer,
    string Audience,
    string? Subject,
    IReadOnlyDictionary<string, string>? ClaimConditions
);
