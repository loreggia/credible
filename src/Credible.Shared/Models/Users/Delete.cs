using MediatR;

namespace Credible.Shared.Models.Users;

public record DeleteRequest(Guid Uid) : IRequest;
