using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record UpdateClientRequest(string Id, string Name) : IRequest;
