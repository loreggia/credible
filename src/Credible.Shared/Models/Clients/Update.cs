using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record UpdateRequest(string Id, string Name) : IRequest;
