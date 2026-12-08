using Credible.Shared.Models.Authentication;

namespace Credible.Shared.Models.Connection;

/// <summary>
/// Who a request is authenticated as, e.g. for the CLI's <c>whoami</c>.
/// </summary>
/// <param name="Type">A user (signed in with <c>credible login</c> or the UI) or a client (client credentials).</param>
/// <param name="Id">The user's uid or the client's id.</param>
/// <param name="Name">The user's name or the client's display name.</param>
/// <param name="Email">The user's email; null for a client.</param>
public record ConnectionIdentityResponse(IdentityType Type, string Id, string Name, string? Email);
