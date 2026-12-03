using System.Data.Common;
using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Email;

public class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly IOptionsMonitor<EmailOptions> _options;

    public SmtpEmailSender(
        IOptionsMonitor<EmailOptions> options,
        IConfiguration configuration,
        ILogger<SmtpEmailSender> logger
    )
    {
        _options = options;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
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
        var message = new MailMessage(from, to)
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = htmlMessage,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true,
        };

        var client = new SmtpClient(endpointUri.Host, endpointUri.Port) { EnableSsl = options.Smtp.EnableSsl };

        if (!string.IsNullOrEmpty(userName))
        {
            client.Credentials = new NetworkCredential(userName, password);
        }

        try
        {
            // SmtpClient.Timeout only applies to the synchronous Send
            using var timeout = new CancellationTokenSource(options.Timeout);
            await client.SendMailAsync(message, timeout.Token);
            _logger.LogInformation("SMTP message sent to {email}.", email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMTP message to {to}. Subject: {subject}", email, subject);
            throw;
        }
    }
}
