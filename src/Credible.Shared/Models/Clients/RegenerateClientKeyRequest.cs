namespace Credible.Shared.Models.Clients;

/// <summary>
/// Replaces all of a client's keys with a new generated key pair.
/// </summary>
/// <param name="Id">The client ID.</param>
public sealed record RegenerateClientKeyRequest(string Id);
