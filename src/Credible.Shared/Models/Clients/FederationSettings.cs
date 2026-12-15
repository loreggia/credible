namespace Credible.Shared.Models.Clients;

/// <summary>
/// What federated credentials can use on this server.
/// </summary>
/// <param name="Issuers">The allowed issuers by name; a <c>*</c> stands for one path segment, e.g. Azure DevOps's
/// organization ID.</param>
/// <param name="DefaultAudience">The audience pipelines request by default: the server's issuer URI.</param>
public sealed record FederationSettings(IReadOnlyDictionary<string, string> Issuers, string DefaultAudience);
