namespace Credible.Shared.Models.Clients;

/// <summary>
/// A public key a client can authenticate with.
/// </summary>
/// <param name="Id">The key's ID (<c>kid</c>), its JWK thumbprint (RFC 7638).</param>
/// <param name="Algorithm">The algorithm the client signs with, <c>ES256</c> or <c>RS256</c>.</param>
/// <param name="AddedAt">When the key was added.</param>
public sealed record ClientKeyInfo(string Id, string Algorithm, DateTimeOffset? AddedAt);
