namespace Credible.Shared.Models.Clients;

/// <summary>
/// Lists a client's federated credentials.
/// </summary>
/// <param name="ClientId">The client ID.</param>
public sealed record FederatedCredentialListRequest(string ClientId);
