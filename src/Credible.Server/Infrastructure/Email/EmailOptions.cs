namespace Credible.Server.Infrastructure.Email
{
    public enum EmailProviderType
    {
        Smtp,
        SendGrid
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

        [Required]
        public string FromAddress { get; set; } = null!;

        public string? FromName { get; set; }

        [Required]
        public EmailProviderType Provider { get; set; }

        public SendGridOptions SendGrid { get; set; }

        public SmtpOptions Smtp { get; set; }
    }

    public class SendGridOptions
    {
        [Required]
        public string ApiKey { get; set; } = null!;
    }

    public class SmtpOptions
    {
        public SmtpOptions()
        {
            Port = 25;
        }

        [Required]
        public string Host { get; set; } = null!;

        public string? Password { get; set; }

        public int Port { get; set; }

        public string? Username { get; set; }
    }
}
