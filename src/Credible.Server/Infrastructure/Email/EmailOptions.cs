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
    [EmailAddress]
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
