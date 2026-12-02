using Credible.Shared.Transport;

namespace Credible.Shared.Models.Clients;

/// <summary>
/// The created client.
/// </summary>
/// <param name="Name">The client's name.</param>
/// <param name="Id">The client ID.</param>
/// <param name="Key">The client's key.</param>
/// <param name="PrivateKey">The generated private key as PKCS#8 PEM; null when the public key was given.</param>
public sealed record CreateClientResponse(
    string Name,
    string Id,
    ClientKeyInfo Key,
    [property: Sensitive] string? PrivateKey
);
