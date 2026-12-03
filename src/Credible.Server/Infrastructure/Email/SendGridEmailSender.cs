using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace Credible.Server.Infrastructure.Email;

public class SendGridEmailSender : IEmailSender
{
    private readonly ILogger<SendGridEmailSender> _logger;
    private readonly IOptionsMonitor<EmailOptions> _options;

    public SendGridEmailSender(IOptionsMonitor<EmailOptions> options, ILogger<SendGridEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        _logger.LogInformation("Sending email to {to} via SendGrid. Subject: {subject}", email, subject);

        var options = _options.CurrentValue;

        var client = new SendGridClient(options.SendGrid.ApiKey);
        // set or derived from the authority, checked by EmailOptionsValidator
        var from = new EmailAddress(options.FromAddress!, options.FromName);
        var to = new EmailAddress(email);
        var message = MailHelper.CreateSingleEmail(from, to, subject, htmlMessage, htmlMessage);
        message.SetClickTracking(false, false);
        using var timeout = new CancellationTokenSource(options.Timeout);
        var response = await client.SendEmailAsync(message, timeout.Token);

        if (response.IsSuccessStatusCode)
        {
            _logger.LogInformation("Email to {to} sent via SendGrid.", email);
        }
        else
        {
            _logger.LogError("Failed to send email to {to} via SendGrid. Subject: {subject}", email, subject);
            throw new InvalidOperationException($"SendGrid returned {(int)response.StatusCode} {response.StatusCode}.");
        }
    }
}
