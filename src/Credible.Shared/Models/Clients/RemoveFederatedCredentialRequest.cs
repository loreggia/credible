namespace Credible.Shared.Models.Clients;

/// <summary>
/// Removes a federated credential from a client.
/// </summary>
/// <param name="ClientId">The client ID.</param>
/// <param name="Uid">The credential's uid.</param>
public sealed record RemoveFederatedCredentialRequest(string ClientId, Guid Uid);
