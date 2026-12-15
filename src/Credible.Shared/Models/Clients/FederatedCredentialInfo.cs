namespace Credible.Shared.Models.Clients;

/// <summary>
/// An external identity a client trusts: a CI job whose OIDC id token matches it authenticates as the client, without a
/// key.
/// </summary>
/// <param name="Uid">The credential's uid.</param>
/// <param name="Name">A name to tell the client's credentials apart.</param>
/// <param name="Provider">The CI system it was set up for, for the UI's presets.</param>
/// <param name="Issuer">The id token's issuer (<c>iss</c>), one of the server's allowed issuers.</param>
/// <param name="Audience">The audience (<c>aud</c>) the id token must have.</param>
/// <param name="Subject">The subject (<c>sub</c>) the id token must have; <c>*</c> matches any text. Null to match on the
/// claim conditions only.</param>
/// <param name="ClaimConditions">Further claims the id token must have, by claim name; <c>*</c> matches any text.</param>
/// <param name="LastUsedAt">When a pipeline last authenticated with it.</param>
public sealed record FederatedCredentialInfo(
    Guid Uid,
    string Name,
    FederatedProvider Provider,
    string Issuer,
    string Audience,
    string? Subject,
    IReadOnlyDictionary<string, string> ClaimConditions,
    DateTimeOffset? LastUsedAt
);
