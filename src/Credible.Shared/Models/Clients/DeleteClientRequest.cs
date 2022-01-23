using MediatR;

namespace Credible.Shared.Models.Clients;

public record DeleteClientRequest(string Id) : IRequest;
