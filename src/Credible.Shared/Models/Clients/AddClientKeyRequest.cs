namespace Credible.Shared.Models.Clients;

/// <summary>
/// Adds a key to a client, next to its other keys, e.g. to rotate keys without downtime.
/// </summary>
/// <param name="Id">The client ID.</param>
/// <param name="PublicKey">
/// The public key, as PEM or as a JSON Web Key; when null, the server generates a key pair and returns the private
/// key once.
/// </param>
public sealed record AddClientKeyRequest(string Id, string? PublicKey = null);
