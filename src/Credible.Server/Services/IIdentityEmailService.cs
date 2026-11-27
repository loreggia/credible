using Credible.Server.DataAccess.Entities;

namespace Credible.Server.Services;

public interface IIdentityEmailService
{
    Task SendEmailVerificationMessage(UserEntity user);

    /// <summary>
    /// Sends the user a mail with a link to set a new password. Errors (e.g. when email isn't configured) are logged,
    /// not thrown.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <returns>Whether the mail was sent.</returns>
    Task<bool> TrySendSetPasswordMessageAsync(UserEntity user);
}
