using Credible.Server.DataAccess.Entities;

namespace Credible.Server.Services;

/// <summary>
/// The mails of the user accounts, each with a link to an Identity page that carries a token.
/// </summary>
public interface IIdentityEmailService
{
    /// <summary>
    /// Sends the user a mail with a link to confirm their email address.
    /// </summary>
    /// <param name="user">The user.</param>
    Task SendEmailConfirmationAsync(UserEntity user);

    /// <summary>
    /// Sends a mail to the new address with a link that changes the user's address to it.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="newEmail">The new address.</param>
    Task SendEmailChangeConfirmationAsync(UserEntity user, string newEmail);

    /// <summary>
    /// Sends the user a mail with a link to reset their password, after they asked for it on the sign-in page.
    /// </summary>
    /// <param name="user">The user.</param>
    Task SendPasswordResetAsync(UserEntity user);

    /// <summary>
    /// Sends the user a mail with a link to set a new password, after an administrator created the account or reset its
    /// password. Errors (e.g. when email isn't configured) are logged, not thrown.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="isNewAccount">Whether the account was just created, else its password was reset.</param>
    /// <returns>Whether the mail was sent.</returns>
    Task<bool> TrySendSetPasswordMessageAsync(UserEntity user, bool isNewAccount);
}
