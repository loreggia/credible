using Credible.Server.Infrastructure.Email;

namespace Credible.Server.Tests;

/// <summary>
/// Renders the sent mails, as the server does, and collects them instead of sending them.
/// </summary>
public class TestEmailSender : IEmailSender
{
    private readonly EmailRenderer _renderer;

    public TestEmailSender(EmailRenderer renderer)
    {
        _renderer = renderer;
    }

    /// <summary>
    /// The sent mails.
    /// </summary>
    public List<SentEmail> Messages { get; } = [];

    /// <summary>
    /// Whether sending fails, like with an unreachable or unconfigured SMTP server.
    /// </summary>
    public bool Fail { get; set; }

    public async Task SendAsync(string email, EmailMessage message)
    {
        if (Fail)
        {
            throw new InvalidOperationException("Sending failed.");
        }

        Messages.Add(new SentEmail(email, message, await _renderer.RenderAsync(message)));
    }
}

/// <summary>
/// A mail sent through the <see cref="TestEmailSender"/>.
/// </summary>
/// <param name="Email">The recipient's address.</param>
/// <param name="Message">The mail.</param>
/// <param name="Rendered">The mail as it would be sent.</param>
public sealed record SentEmail(string Email, EmailMessage Message, RenderedEmail Rendered);
