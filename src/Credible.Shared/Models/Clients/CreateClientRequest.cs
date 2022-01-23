using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record CreateClientRequest(string Name) : IRequest<CreateClientResponse>;
