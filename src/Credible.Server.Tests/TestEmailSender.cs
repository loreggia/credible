using Microsoft.AspNetCore.Identity.UI.Services;

namespace Credible.Server.Tests;

/// <summary>
/// Collects the sent mails instead of sending them.
/// </summary>
public class TestEmailSender : IEmailSender
{
    /// <summary>
    /// The sent mails.
    /// </summary>
    public List<(string Email, string Subject, string HtmlMessage)> Messages { get; } = [];

    /// <summary>
    /// Whether sending fails, like with an unreachable or unconfigured SMTP server.
    /// </summary>
    public bool Fail { get; set; }

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        if (Fail)
        {
            throw new InvalidOperationException("Sending failed.");
        }

        Messages.Add((email, subject, htmlMessage));
        return Task.CompletedTask;
    }
}
