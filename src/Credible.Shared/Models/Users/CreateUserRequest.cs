namespace Credible.Shared.Models.Users;

public record CreateUserRequest(string Email, bool IsAdmin, IEnumerable<Guid>? Groups, IEnumerable<Guid>? Roles = null);
