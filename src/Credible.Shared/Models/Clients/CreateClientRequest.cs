namespace Credible.Shared.Models.Clients;

/// <summary>
/// Creates a client that authenticates with a key pair.
/// </summary>
/// <param name="Name">The client's name.</param>
/// <param name="PublicKey">
/// The client's public key, as PEM or as a JSON Web Key; when null, the server generates a key pair and returns the
/// private key once.
/// </param>
public sealed record CreateClientRequest(string Name, string? PublicKey = null);
