using Microsoft.Extensions.Options;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Sends mails through the SendGrid API.
/// </summary>
public class SendGridEmailProvider : IEmailProvider
{
    private readonly ILogger<SendGridEmailProvider> _logger;
    private readonly IOptionsMonitor<EmailOptions> _options;

    public SendGridEmailProvider(IOptionsMonitor<EmailOptions> options, ILogger<SendGridEmailProvider> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task SendAsync(string email, RenderedEmail message)
    {
        var options = _options.CurrentValue;

        var client = new SendGridClient(options.SendGrid.ApiKey);
        // set or derived from the authority, checked by EmailOptionsValidator
        var from = new EmailAddress(options.FromAddress!, options.FromName);
        var to = new EmailAddress(email);
        var mail = MailHelper.CreateSingleEmail(from, to, message.Subject, message.Text, message.Html);
        mail.SetClickTracking(false, false);
        using var timeout = new CancellationTokenSource(options.Timeout);
        var response = await client.SendEmailAsync(mail, timeout.Token);

        if (response.IsSuccessStatusCode)
        {
            // Without the recipient's address: it's personal data, and the subject tells the mails apart
            _logger.LogInformation("Email sent via SendGrid. Subject: {subject}", message.Subject);
        }
        else
        {
            _logger.LogError("Failed to send email via SendGrid. Subject: {subject}", message.Subject);
            throw new InvalidOperationException($"SendGrid returned {(int)response.StatusCode} {response.StatusCode}.");
        }
    }
}
