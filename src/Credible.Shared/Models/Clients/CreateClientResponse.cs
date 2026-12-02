using Credible.Shared.Transport;

namespace Credible.Shared.Models.Clients;

public sealed record CreateClientResponse(string Name, string Id, [property: Sensitive] string Secret);
