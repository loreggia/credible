namespace Credible.Shared.Models.Users;

public record UserDetailResponse(Guid Uid, string Email, IEnumerable<Guid> Groups);
