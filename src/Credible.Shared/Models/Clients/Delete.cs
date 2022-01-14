using MediatR;

namespace Credible.Shared.Models.Clients;

public record ClientDeleteRequest(string Id) : IRequest;
