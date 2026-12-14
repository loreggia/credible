using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Sends mails to the SMTP server of the <c>Smtp</c> connection string.
/// </summary>
public class SmtpEmailProvider : IEmailProvider
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailProvider> _logger;
    private readonly IOptionsMonitor<EmailOptions> _options;

    public SmtpEmailProvider(
        IOptionsMonitor<EmailOptions> options,
        IConfiguration configuration,
        ILogger<SmtpEmailProvider> logger
    )
    {
        _options = options;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendAsync(string email, RenderedEmail message)
    {
        var options = _options.CurrentValue;
        var connection = SmtpConnection.Parse(_configuration.GetConnectionString("Smtp"));

        // set or derived from the authority, checked by EmailOptionsValidator
        var from = new MailAddress(options.FromAddress!, options.FromName);
        var to = new MailAddress(email);
        // multipart/alternative: the plain text part first, clients show the last part they support
        using var mail = new MailMessage(from, to)
        {
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.Text,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false,
        };
        mail.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(message.Html, Encoding.UTF8, MediaTypeNames.Text.Html)
        );

        using var client = new SmtpClient(connection.Host, connection.Port) { EnableSsl = options.Smtp.EnableSsl };

        if (connection.UserName is not null)
        {
            client.Credentials = new NetworkCredential(connection.UserName, connection.Password);
        }

        try
        {
            // SmtpClient.Timeout only applies to the synchronous Send
            using var timeout = new CancellationTokenSource(options.Timeout);
            await client.SendMailAsync(mail, timeout.Token);
            // Without the recipient's address: it's personal data, and the subject tells the mails apart
            _logger.LogInformation("SMTP message sent. Subject: {subject}", message.Subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMTP message. Subject: {subject}", message.Subject);
            throw;
        }
    }
}
