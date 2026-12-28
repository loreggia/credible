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
    /// <param name="language">The recipient's language, or null for the default one.</param>
    /// <param name="createMessage">Creates the mail; it's called with the language set.</param>
    Task SendAsync(string email, string? language, Func<EmailMessage> createMessage);
}
