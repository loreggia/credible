using System.Security.Cryptography.X509Certificates;
using Credible.Server.Authentication;
using Credible.Server.Authentication.TokenCertificates;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;
using OpenIddict.Validation;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Authentication;

public class TokenCertificateStoreTest : DbContextTest
{
    private readonly TestTimeProvider _time = new();
    private readonly AuthenticationOptions _options = new();

    protected override bool UseAuditInterceptor => true;

    private TokenCertificateStore Store => ServiceProvider.GetRequiredService<TokenCertificateStore>();

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);

        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton<IOptions<AuthenticationOptions>>(_ => Options.Create(_options));
        services.AddSingleton<TokenCertificateChanges>();
        services.AddSingleton<TokenCertificateStore>();

        // OpenIddict as in the server, with the clock of the test
        services.AddSingleton<IConfigureOptions<OpenIddictServerOptions>, TokenCertificateServerOptions>();
        services.AddSingleton<
            IOptionsChangeTokenSource<OpenIddictServerOptions>,
            TokenCertificateChanges.ServerSource
        >();
        services.AddSingleton<
            IOptionsChangeTokenSource<OpenIddictValidationOptions>,
            TokenCertificateChanges.ValidationSource
        >();
        services
            .AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>())
            .AddServer(options =>
            {
                options.SetTokenEndpointUris("/connect/token").AllowClientCredentialsFlow();
                options.Configure(o => o.TimeProvider = _time);
            })
            .AddValidation(options => options.UseLocalServer());
    }

    [Test]
    public async Task FirstRefresh_GeneratesAValidCertificatePerUsage()
    {
        await Store.RefreshAsync();

        var signing = Store.GetCertificates(TokenCertificateUsage.Signing).Single();
        var encryption = Store.GetCertificates(TokenCertificateUsage.Encryption).Single();

        foreach (var certificate in new[] { signing, encryption })
        {
            await Assert.That(certificate.HasPrivateKey).IsTrue();
            await Assert.That(certificate.NotBefore.ToUniversalTime()).IsLessThanOrEqualTo(_time.Now.UtcDateTime);
            await Assert.That(certificate.NotAfter.ToUniversalTime()).IsGreaterThan(_time.Now.UtcDateTime.AddDays(364));
        }

        await Assert.That(KeyUsages(signing)).IsEqualTo(X509KeyUsageFlags.DigitalSignature);
        await Assert.That(KeyUsages(encryption)).IsEqualTo(X509KeyUsageFlags.KeyEncipherment);
        await Assert.That(await DbContext.TokenCertificates.CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task Refresh_KeepsTheStoredCertificates()
    {
        await Store.RefreshAsync();
        var thumbprint = Store.GetCertificates(TokenCertificateUsage.Signing).Single().Thumbprint;

        // e.g. another instance, or after a restart
        var otherInstance = ActivatorUtilities.CreateInstance<TokenCertificateStore>(ServiceProvider);
        await otherInstance.RefreshAsync();

        await Assert
            .That(otherInstance.GetCertificates(TokenCertificateUsage.Signing).Single().Thumbprint)
            .IsEqualTo(thumbprint);
        await Assert.That(await DbContext.TokenCertificates.CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task ConfiguredCertificates_AreNotGenerated()
    {
        _options.SigningCertificate.Path = "signing.pfx";

        await Store.RefreshAsync();

        await Assert.That(Store.GetCertificates(TokenCertificateUsage.Signing)).IsEmpty();
        await Assert.That(Store.GetCertificates(TokenCertificateUsage.Encryption)).HasSingleItem();
    }

    [Test]
    public async Task Rotation()
    {
        await Store.RefreshAsync();
        var first = Store.GetCertificates(TokenCertificateUsage.Signing).Single();
        await Assert.That(ServerSigningCertificates()).IsEquivalentTo([first.Thumbprint]);

        // shortly before the first one expires, the next one is generated, valid a day later
        _time.Now = new DateTimeOffset(first.NotAfter.ToUniversalTime(), TimeSpan.Zero) - TimeSpan.FromDays(29);
        await Store.RefreshAsync();

        var certificates = Store.GetCertificates(TokenCertificateUsage.Signing);
        await Assert.That(certificates).Count().IsEqualTo(2);
        var next = certificates.Single(c => c.Thumbprint != first.Thumbprint);
        await Assert.That(next.NotBefore.ToUniversalTime()).IsGreaterThan(_time.Now.UtcDateTime);

        // OpenIddict knows both, and still signs with the first one
        await Assert
            .That(ServerSigningCertificates())
            .IsEquivalentTo([first.Thumbprint, next.Thumbprint], CollectionOrdering.Matching);
        await Assert.That(ValidationSigningKeys()).Count().IsEqualTo(2);

        // once the next one is valid, OpenIddict signs with it
        _time.Now += TimeSpan.FromDays(1) + TimeSpan.FromMinutes(1);
        await Store.RefreshAsync();

        await Assert.That(Store.GetCertificates(TokenCertificateUsage.Signing)).Count().IsEqualTo(2);
        await Assert
            .That(ServerSigningCertificates())
            .IsEquivalentTo([next.Thumbprint, first.Thumbprint], CollectionOrdering.Matching);

        // the expired one is removed
        _time.Now = new DateTimeOffset(first.NotAfter.ToUniversalTime(), TimeSpan.Zero) + TimeSpan.FromMinutes(1);
        await Store.RefreshAsync();

        await Assert.That(ServerSigningCertificates()).IsEquivalentTo([next.Thumbprint]);
        await Assert
            .That(await DbContext.TokenCertificates.CountAsync(c => c.Usage == TokenCertificateUsage.Signing))
            .IsEqualTo(1);
    }

    [Test]
    public async Task Certificates_AreNotWrittenToTheAuditLog()
    {
        await Store.RefreshAsync();

        await Assert.That(await DbContext.TokenCertificates.CountAsync()).IsEqualTo(2);
        await Assert.That(await DbContext.Audit.CountAsync()).IsEqualTo(0);
    }

    [Test]
    public async Task Generation_IsUniquePerUsage()
    {
        DbContext.TokenCertificates.AddRange(
            new TokenCertificateEntity
            {
                Usage = TokenCertificateUsage.Signing,
                Generation = 1,
                Data = [1],
            },
            new TokenCertificateEntity
            {
                Usage = TokenCertificateUsage.Signing,
                Generation = 1,
                Data = [2],
            }
        );

        await Assert.ThrowsAsync<DbUpdateException>(() => DbContext.SaveChangesAsync());
    }

    private static X509KeyUsageFlags KeyUsages(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509KeyUsageExtension>().Single().KeyUsages;

    private List<string> ServerSigningCertificates() =>
        ServiceProvider
            .GetRequiredService<IOptionsMonitor<OpenIddictServerOptions>>()
            .CurrentValue.SigningCredentials.Select(c => ((X509SecurityKey)c.Key).Certificate.Thumbprint)
            .ToList();

    private List<SecurityKey> ValidationSigningKeys() =>
        ServiceProvider
            .GetRequiredService<IOptionsMonitor<OpenIddictValidationOptions>>()
            .CurrentValue.Configuration!.SigningKeys.ToList();
}

/// <summary>
/// The tests of <see cref="TokenCertificateStoreTest"/> with the certificates' private keys encrypted.
/// </summary>
[InheritsTests]
public class EncryptedTokenCertificateStoreTest : TokenCertificateStoreTest
{
    protected override string? EncryptionKey => TestEncryptionKey;

    [Test]
    public async Task GeneratedCertificates_AreStoredEncrypted()
    {
        var store = ServiceProvider.GetRequiredService<TokenCertificateStore>();
        await store.RefreshAsync();

        var thumbprint = store.GetCertificates(TokenCertificateUsage.Signing).Single().Thumbprint;
        var stored = await DbContext
            .TokenCertificates.AsNoTracking()
            .SingleAsync(c => c.Usage == TokenCertificateUsage.Signing);
        await Assert.That(stored.KeyId).IsNotNull();
        await Assert
            .That(() => X509CertificateLoader.LoadPkcs12(stored.Data, null))
            .Throws<System.Security.Cryptography.CryptographicException>();

        // another instance loads the same certificate
        var other = ActivatorUtilities.CreateInstance<TokenCertificateStore>(ServiceProvider);
        await other.RefreshAsync();
        await Assert
            .That(other.GetCertificates(TokenCertificateUsage.Signing).Single().Thumbprint)
            .IsEqualTo(thumbprint);
    }
}
