using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Email;

public class SmtpEmailSender : IEmailSender
{
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly IOptions<EmailOptions> _options;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var options = _options.Value;

        var from = new MailAddress(options.FromAddress, options.FromName);
        var to = new MailAddress(email);
        var message = new MailMessage(from, to)
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = htmlMessage,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true
        };

        var client = new SmtpClient(options.Smtp.Host, options.Smtp.Port)
        {
            EnableSsl = options.Smtp.EnableSsl
        };

        if (!string.IsNullOrEmpty(options.Smtp.Username))
        {
            client.Credentials = new NetworkCredential(options.Smtp.Username, options.Smtp.Password);
        }

        try
        {
            await client.SendMailAsync(message);
            _logger.LogInformation("SMTP message sent to {email}.", email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMTP message to {to}. Subject: {subject}", email, subject);
            throw;
        }
    }
}
