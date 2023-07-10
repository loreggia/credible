namespace Credible.Shared.Models.Users;

public record CreateUserResponse(Guid Uid, string Email, string Password, bool IsAdmin);
