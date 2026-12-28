using Credible.Server.Resources;
using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Email;

public enum EmailProviderType
{
    Smtp,
    SendGrid,
}

public class EmailOptions
{
    public const string Section = "Credible:Email";

    public EmailOptions()
    {
        Provider = EmailProviderType.Smtp;
        Smtp = new();
        SendGrid = new();
    }

    /// <summary>
    /// The address mails are sent from. Without one, <c>credible@</c> and the host of the
    /// <see cref="Authentication.AuthenticationOptions.Authority"/> (<see cref="EmailOptionsDefaults"/>).
    /// </summary>
    [EmailAddress(
        ErrorMessageResourceType = typeof(SettingsTexts),
        ErrorMessageResourceName = nameof(SettingsTexts.FromAddressInvalid)
    )]
    public string? FromAddress { get; set; }

    public string? FromName { get; set; }

    [Required]
    public EmailProviderType Provider { get; set; }

    public SendGridOptions SendGrid { get; set; }

    public SmtpOptions Smtp { get; set; }

    /// <summary>
    /// How long sending a mail may take before it's cancelled. Mails are sent while the user waits, e.g. for a password
    /// reset, so this should be short.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);
}

public class SendGridOptions
{
    [Required]
    public string ApiKey { get; set; } = null!;
}

public class SmtpOptions
{
    public bool EnableSsl { get; set; } = true;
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
            return ValidateOptionsResult.Fail(SettingsTexts.FromAddressRequired);
        }

        if (options.Provider == EmailProviderType.SendGrid && string.IsNullOrWhiteSpace(options.SendGrid.ApiKey))
        {
            return ValidateOptionsResult.Fail(SettingsTexts.SendGridApiKeyRequired);
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail(SettingsTexts.TimeoutInvalid);
        }

        return ValidateOptionsResult.Success;
    }
}
