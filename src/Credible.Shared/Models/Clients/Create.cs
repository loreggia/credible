using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record CreateRequest(string Name) : IRequest<CreateResponse>;

public sealed record CreateResponse(string Name, string ClientId, string ClientSecret);