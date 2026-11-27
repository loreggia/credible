namespace Credible.Shared.Models.Users;

public record UserDetailResponse(
    Guid Uid,
    string Email,
    bool IsAdmin,
    IReadOnlyList<Guid> Groups,
    IReadOnlyList<Guid> Roles
);
