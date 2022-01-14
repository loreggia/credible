using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record ClientCreateRequest(string Name) : IRequest<ClientCreateResponse>;

public sealed record ClientCreateResponse(string Name, string ClientId, string ClientSecret);
