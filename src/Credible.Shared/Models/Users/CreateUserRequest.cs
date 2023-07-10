namespace Credible.Shared.Models.Users;

public record CreateUserRequest(string Email, bool IsAdmin, IEnumerable<Guid>? Groups) : IRequest<CreateUserResponse>;
