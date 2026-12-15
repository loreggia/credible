namespace Credible.Shared.Models.Clients;

/// <summary>
/// A client in the list of clients.
/// </summary>
/// <param name="Id">The client ID.</param>
/// <param name="Name">The client's name.</param>
/// <param name="Keys">The public keys the client can authenticate with.</param>
/// <param name="FederatedCredentialCount">How many federated credentials (CI identities) the client trusts.</param>
public sealed record ClientListItem(
    string Id,
    string Name,
    IReadOnlyList<ClientKeyInfo> Keys,
    int FederatedCredentialCount
);
