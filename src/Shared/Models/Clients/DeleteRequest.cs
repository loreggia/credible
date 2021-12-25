using MediatR;

namespace Credible.Shared.Models.Clients;

public record DeleteRequest(string Id) : IRequest;
