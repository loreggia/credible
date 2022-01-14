using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record ClientUpdateRequest(string Id, string Name) : IRequest;
