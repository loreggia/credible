using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Sends mails with the sender of the current <see cref="EmailOptions.Provider"/>, so changing it at runtime takes
/// effect right away.
/// </summary>
public class EmailSender : IEmailSender
{
    private readonly IOptionsMonitor<EmailOptions> _options;
    private readonly IServiceProvider _services;

    public EmailSender(IOptionsMonitor<EmailOptions> options, IServiceProvider services)
    {
        _options = options;
        _services = services;
    }

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        IEmailSender sender = _options.CurrentValue.Provider switch
        {
            EmailProviderType.Smtp => _services.GetRequiredService<SmtpEmailSender>(),
            EmailProviderType.SendGrid => _services.GetRequiredService<SendGridEmailSender>(),
            var provider => throw new InvalidOperationException($"Invalid email provider {provider}."),
        };
        return sender.SendEmailAsync(email, subject, htmlMessage);
    }
}

/// <summary>
/// Checks what data annotations can't: that there is a from address, set or derived from the authority, and the
/// settings of the chosen provider (the SendGrid API key is only required when mails are sent through SendGrid).
/// </summary>
public class EmailOptionsValidator : IValidateOptions<EmailOptions>
{
    public ValidateOptionsResult Validate(string? name, EmailOptions options)
    {
        // set by EmailOptionsDefaults if the authority is a URL
        if (string.IsNullOrWhiteSpace(options.FromAddress))
        {
            return ValidateOptionsResult.Fail(
                "The email from address is required if it can't be derived from the authority."
            );
        }

        if (options.Provider == EmailProviderType.SendGrid && string.IsNullOrWhiteSpace(options.SendGrid.ApiKey))
        {
            return ValidateOptionsResult.Fail("The SendGrid API key is required to send mails through SendGrid.");
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail("The email timeout has to be positive.");
        }

        return ValidateOptionsResult.Success;
    }
}
