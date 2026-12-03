namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Sends mails.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Renders the mail and sends it.
    /// </summary>
    /// <param name="email">The recipient's address.</param>
    /// <param name="message">The mail.</param>
    Task SendAsync(string email, EmailMessage message);
}
