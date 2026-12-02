using Credible.Shared.Transport;

namespace Credible.Shared.Models.Clients;

/// <summary>
/// A key added to a client.
/// </summary>
/// <param name="Key">The key.</param>
/// <param name="PrivateKey">The generated private key as PKCS#8 PEM; null when the public key was given.</param>
public sealed record ClientKeyResponse(ClientKeyInfo Key, [property: Sensitive] string? PrivateKey);
