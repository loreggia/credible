using System.Data.Common;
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
        var connectionStringBuilder = new DbConnectionStringBuilder
        {
            ConnectionString = _configuration.GetConnectionString("Smtp"),
        };
        var endpoint = connectionStringBuilder["Endpoint"]
            ?? throw new InvalidOperationException("Invalid Smtp connection string.");
        var endpointUri = new Uri(endpoint.ToString()!);
        var userInfo = endpointUri.UserInfo.Split(':');
        var userName = userInfo.Length > 0 ? userInfo[0] : null;
        var password = userInfo.Length > 1 ? userInfo[1] : null;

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

        using var client = new SmtpClient(endpointUri.Host, endpointUri.Port) { EnableSsl = options.Smtp.EnableSsl };

        if (!string.IsNullOrEmpty(userName))
        {
            client.Credentials = new NetworkCredential(userName, password);
        }

        try
        {
            // SmtpClient.Timeout only applies to the synchronous Send
            using var timeout = new CancellationTokenSource(options.Timeout);
            await client.SendMailAsync(mail, timeout.Token);
            _logger.LogInformation("SMTP message sent to {email}.", email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMTP message to {to}. Subject: {subject}", email, message.Subject);
            throw;
        }
    }
}
