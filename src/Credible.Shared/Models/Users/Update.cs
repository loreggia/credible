using MediatR;

namespace Credible.Shared.Models.Users;

public record UpdateUserRequest(Guid Uid, string Email, IEnumerable<Guid>? Groups) : IRequest;
