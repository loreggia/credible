namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Sends a rendered mail through one provider (<see cref="EmailProviderType"/>).
/// </summary>
public interface IEmailProvider
{
    /// <summary>
    /// Sends the mail.
    /// </summary>
    /// <param name="email">The recipient's address.</param>
    /// <param name="message">The rendered mail, with its HTML and plain text part.</param>
    Task SendAsync(string email, RenderedEmail message);
}
