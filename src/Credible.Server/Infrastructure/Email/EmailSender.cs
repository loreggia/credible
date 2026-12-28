using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Renders mails with the <see cref="EmailRenderer"/> and sends them with the provider of the current
/// <see cref="EmailOptions.Provider"/>, so changing it at runtime takes effect right away.
/// </summary>
public class EmailSender : IEmailSender
{
    private readonly IOptionsMonitor<EmailOptions> _options;
    private readonly EmailRenderer _renderer;
    private readonly IServiceProvider _services;

    public EmailSender(IOptionsMonitor<EmailOptions> options, EmailRenderer renderer, IServiceProvider services)
    {
        _options = options;
        _renderer = renderer;
        _services = services;
    }

    public async Task SendAsync(string email, string? language, Func<EmailMessage> createMessage)
    {
        IEmailProvider provider = _options.CurrentValue.Provider switch
        {
            EmailProviderType.Smtp => _services.GetRequiredService<SmtpEmailProvider>(),
            EmailProviderType.SendGrid => _services.GetRequiredService<SendGridEmailProvider>(),
            var type => throw new InvalidOperationException($"Invalid email provider {type}."),
        };

        var rendered = await _renderer.RenderAsync(language, createMessage);
        await provider.SendAsync(email, rendered);
    }
}
