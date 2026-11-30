using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.Authentication.TokenCertificates;

/// <summary>
/// Generates the token certificates that aren't configured, stores them in the database and rotates them: some time
/// before the active certificate expires, the next one is generated. It becomes valid a day later, so that all
/// instances have loaded it before it's used, and the old one stays until it expires, for the tokens issued with it.
/// The certificates' private keys are encrypted with <see cref="ISecretProtector"/>.
/// </summary>
public sealed partial class TokenCertificateStore
{
    /// <summary>
    /// How long a generated certificate is valid.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    /// <summary>
    /// How long before the active certificate expires the next one is generated. Longer than the lifetime of the
    /// issued tokens (refresh tokens: 14 days), so that they don't outlive the certificate they were issued with.
    /// </summary>
    public static readonly TimeSpan RenewBefore = TimeSpan.FromDays(30);

    /// <summary>
    /// How long after its generation the next certificate becomes valid. Longer than the refresh interval
    /// (<see cref="TokenCertificateRefreshJob"/>), so that all instances know it before it's used.
    /// </summary>
    public static readonly TimeSpan ActivationDelay = TimeSpan.FromDays(1);

    // the first certificate is valid a bit earlier, for clock differences between instances
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    private readonly TokenCertificateChanges _changes;
    private readonly ILogger<TokenCertificateStore> _logger;
    private readonly ISecretProtector _protector;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly TimeProvider _timeProvider;
    private readonly TokenCertificateUsage[] _usages;
    private Dictionary<TokenCertificateUsage, IReadOnlyList<X509Certificate2>> _certificates = [];
    private string? _state;

    /// <summary>
    /// Creates the store.
    /// </summary>
    /// <param name="scopeFactory">For the database context.</param>
    /// <param name="options">The configured certificates; only the others are generated.</param>
    /// <param name="changes">Signals OpenIddict when the certificates change.</param>
    /// <param name="protector">Encrypts the generated certificates.</param>
    /// <param name="timeProvider">The current time.</param>
    /// <param name="logger">The logger.</param>
    public TokenCertificateStore(
        IServiceScopeFactory scopeFactory,
        IOptions<AuthenticationOptions> options,
        TokenCertificateChanges changes,
        ISecretProtector protector,
        TimeProvider timeProvider,
        ILogger<TokenCertificateStore> logger
    )
    {
        _scopeFactory = scopeFactory;
        _changes = changes;
        _protector = protector;
        _timeProvider = timeProvider;
        _logger = logger;

        var usages = new List<TokenCertificateUsage>();
        if (!options.Value.SigningCertificate.IsConfigured)
        {
            usages.Add(TokenCertificateUsage.Signing);
        }

        if (!options.Value.EncryptionCertificate.IsConfigured)
        {
            usages.Add(TokenCertificateUsage.Encryption);
        }

        _usages = [.. usages];
    }

    /// <summary>
    /// The loaded certificates for <paramref name="usage"/>, including the next one and the previous one, if any.
    /// Empty if the certificate is configured.
    /// </summary>
    /// <param name="usage">What the certificates are used for.</param>
    public IReadOnlyList<X509Certificate2> GetCertificates(TokenCertificateUsage usage) =>
        _certificates.GetValueOrDefault(usage) ?? [];

    /// <summary>
    /// Generates the missing or next certificates, removes the expired ones and loads the rest. Signals OpenIddict if
    /// that changes the certificates or which of them are valid.
    /// </summary>
    /// <param name="cancellationToken">Cancels the refresh.</param>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (_usages.Length == 0)
        {
            return;
        }

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            var now = _timeProvider.GetUtcNow();
            var certificates = new Dictionary<TokenCertificateUsage, IReadOnlyList<X509Certificate2>>();

            foreach (var usage in _usages)
            {
                var entities = await UpdateAsync(usage, now, cancellationToken);
                var loaded = new List<X509Certificate2>();
                foreach (var entity in entities)
                {
                    loaded.Add(await LoadAsync(entity, cancellationToken));
                }

                certificates[usage] = loaded;
            }

            // the certificates and which of them are valid now (OpenIddict sorts them by that when it builds its options)
            var state = string.Join(
                ";",
                certificates.SelectMany(c =>
                    c.Value.Select(certificate =>
                        $"{c.Key}:{certificate.Thumbprint}:{certificate.NotBefore.ToUniversalTime() <= now.UtcDateTime}"
                    )
                )
            );

            if (state == _state)
            {
                return;
            }

            // the previous certificates aren't disposed: requests in progress may still use them
            _certificates = certificates;
            var isFirstLoad = _state == null;
            _state = state;

            if (!isFirstLoad)
            {
                LogCertificatesChanged(_logger);
                _changes.Notify();
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<X509Certificate2> LoadAsync(TokenCertificateEntity entity, CancellationToken cancellationToken)
    {
        var data = await _protector.UnprotectAsync(
            entity.KeyId,
            entity.Data,
            ProtectionPurposes.TokenCertificate,
            cancellationToken
        );
        return X509CertificateLoader.LoadPkcs12(data, null, CertificateLoader.KeyStorageFlags);
    }

    private async Task<List<TokenCertificateEntity>> UpdateAsync(
        TokenCertificateUsage usage,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // only a few rows: the dates are compared in memory
        var entities = await dbContext.TokenCertificates.Where(c => c.Usage == usage).ToListAsync(cancellationToken);

        var expired = entities.Where(c => c.NotAfter <= now).ToList();
        var current = entities.Except(expired).ToList();
        var latest = current.MaxBy(c => c.NotAfter);

        TokenCertificateEntity? next = null;
        if (latest == null)
        {
            next = Generate(usage, now - ClockSkew);
        }
        else if (latest.NotAfter - now <= RenewBefore)
        {
            next = Generate(usage, now + ActivationDelay);
        }

        if (expired.Count == 0 && next == null)
        {
            return current;
        }

        dbContext.TokenCertificates.RemoveRange(expired);
        if (next != null)
        {
            next.Generation = entities.Count == 0 ? 1 : entities.Max(c => c.Generation) + 1;
            dbContext.TokenCertificates.Add(next);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // another instance generated the certificate (or removed the expired ones) at the same time: use theirs
            dbContext.ChangeTracker.Clear();
            var reloaded = await dbContext
                .TokenCertificates.Where(c => c.Usage == usage)
                .ToListAsync(cancellationToken);
            return reloaded.Where(c => c.NotAfter > now).ToList();
        }

        if (next != null)
        {
            LogCertificateGenerated(_logger, usage, next.Generation, next.NotBefore, next.NotAfter);
            current.Add(next);
        }

        return current;
    }

    private TokenCertificateEntity Generate(TokenCertificateUsage usage, DateTimeOffset notBefore)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            $"CN=Credible Token {usage}",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                usage == TokenCertificateUsage.Signing
                    ? X509KeyUsageFlags.DigitalSignature
                    : X509KeyUsageFlags.KeyEncipherment,
                critical: true
            )
        );

        using var certificate = request.CreateSelfSigned(notBefore, notBefore + Lifetime);

        var (keyId, data) = _protector.Protect(
            certificate.Export(X509ContentType.Pkcs12),
            ProtectionPurposes.TokenCertificate
        );
        return new TokenCertificateEntity
        {
            Usage = usage,
            KeyId = keyId,
            Data = data,
            // the certificate's own dates, which have no fractions of seconds
            NotBefore = new DateTimeOffset(certificate.NotBefore.ToUniversalTime(), TimeSpan.Zero),
            NotAfter = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero),
        };
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Generated token {Usage} certificate {Generation}, valid from {NotBefore} to {NotAfter}."
    )]
    private static partial void LogCertificateGenerated(
        ILogger logger,
        TokenCertificateUsage usage,
        int generation,
        DateTimeOffset notBefore,
        DateTimeOffset notAfter
    );

    [LoggerMessage(Level = LogLevel.Information, Message = "The token certificates changed, reloading them.")]
    private static partial void LogCertificatesChanged(ILogger logger);
}
