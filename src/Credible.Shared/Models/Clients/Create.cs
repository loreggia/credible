using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record CreateClientRequest(string Name) : IRequest<CreateClientResponse>;

public sealed record CreateClientResponse(string Name, string ClientId, string ClientSecret);
