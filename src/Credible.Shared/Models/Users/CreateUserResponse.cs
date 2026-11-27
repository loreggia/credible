namespace Credible.Shared.Models.Users;

/// <summary>
/// The created user. They have no password yet: they get a mail with a link to set one.
/// </summary>
/// <param name="Uid">The user's ID.</param>
/// <param name="Email">The user's email address.</param>
/// <param name="IsAdmin">Whether the user is an administrator.</param>
/// <param name="SetPasswordMailSent">
/// Whether the mail with the link to set a password was sent; if not, e.g. because email isn't configured, reset the
/// password with a generated one (<see cref="ResetUserPasswordRequest.GeneratePassword"/>).
/// </param>
public record CreateUserResponse(Guid Uid, string Email, bool IsAdmin, bool SetPasswordMailSent);
