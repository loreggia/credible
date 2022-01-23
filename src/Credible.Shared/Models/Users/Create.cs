using MediatR;

namespace Credible.Shared.Models.Users;

public record CreateUserRequest(string Email, IEnumerable<Guid>? Groups) : IRequest<CreateUserResponse>;

public record CreateUserResponse(Guid Uid, string Email, string Password);
