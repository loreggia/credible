using Credible.Shared.Transport;

namespace Credible.Shared.Models.Users;

/// <summary>
/// The result of resetting a user's password.
/// </summary>
/// <param name="Uid">The user's ID.</param>
/// <param name="SetPasswordMailSent">Whether the mail with the link to set a new password was sent.</param>
/// <param name="Password">The generated password, if one was requested.</param>
public record ResetUserPasswordResponse(Guid Uid, bool SetPasswordMailSent, [property: Sensitive] string? Password);
