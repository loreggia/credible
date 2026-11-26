using Microsoft.Extensions.Options;

namespace Credible.Server.Authentication;

/// <summary>
/// Warns at startup, outside the Development environment, if the server signs or encrypts its tokens with a generated
/// development certificate.
/// </summary>
public partial class DevelopmentCertificateWarningStartupService : IHostedService
{
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DevelopmentCertificateWarningStartupService> _logger;
    private readonly IOptions<AuthenticationOptions> _options;

    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="environment">The environment; there's no warning in Development.</param>
    /// <param name="logger">The logger for the warning.</param>
    /// <param name="options">The configured certificates.</param>
    public DevelopmentCertificateWarningStartupService(
        IHostEnvironment environment,
        ILogger<DevelopmentCertificateWarningStartupService> logger,
        IOptions<AuthenticationOptions> options
    )
    {
        _environment = environment;
        _logger = logger;
        _options = options;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_environment.IsDevelopment())
        {
            return Task.CompletedTask;
        }

        if (!_options.Value.SigningCertificate.IsConfigured)
        {
            LogDevelopmentCertificate(_logger, "signing", "SigningCertificate");
        }

        if (!_options.Value.EncryptionCertificate.IsConfigured)
        {
            LogDevelopmentCertificate(_logger, "encryption", "EncryptionCertificate");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No {Purpose} certificate is configured, so a generated development certificate is used. Tokens "
            + "become invalid when it is lost (e.g. when a container is recreated) and aren't accepted by other "
            + "instances. Configure Credible:Authentication:{Setting}."
    )]
    private static partial void LogDevelopmentCertificate(ILogger logger, string purpose, string setting);
}
