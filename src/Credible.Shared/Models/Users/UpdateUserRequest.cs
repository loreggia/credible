namespace Credible.Shared.Models.Users;

public record UpdateUserRequest(
    Guid Uid,
    string Email,
    bool IsAdmin,
    IEnumerable<Guid>? Groups,
    IEnumerable<Guid>? Roles = null
);
