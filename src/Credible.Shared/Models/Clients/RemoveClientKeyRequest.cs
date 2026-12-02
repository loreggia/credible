namespace Credible.Shared.Models.Clients;

/// <summary>
/// Removes a key from a client; a client's last key can't be removed.
/// </summary>
/// <param name="Id">The client ID.</param>
/// <param name="KeyId">The key's ID.</param>
public sealed record RemoveClientKeyRequest(string Id, string KeyId);
