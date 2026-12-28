using System.Globalization;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Settings;
using Credible.Server.Infrastructure.Configuration;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Infrastructure.Localization;
using Credible.Shared;
using Credible.Shared.Models.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Tests.Features.Settings;

public class RuntimeSettingsTest : FeatureTest<UpdateRuntimeSettings.Handler>
{
    private const string AllowRegistration = "Credible:Authentication:AllowRegistration";
    private const string ApiKey = "Credible:Email:SendGrid:ApiKey";
    private const string BlockExpired = "Credible:Secrets:BlockExpired";
    private const string DefaultLanguage = "Credible:Localization:DefaultLanguage";
    private const string ExpiryWarningDays = "Credible:Secrets:ExpiryWarningDays";
    private const string FromAddress = "Credible:Email:FromAddress";
    private const string FromName = "Credible:Email:FromName";
    private const string MaxFileSize = "Credible:Secrets:MaxFileSize";
    private const string MaxVersions = "Credible:Secrets:MaxVersions";
    private const string Provider = "Credible:Email:Provider";

    private readonly DatabaseConfigurationProvider _provider = new();

    protected override bool UseAdminByDefault => true;

    protected override bool UseAuditInterceptor => true;

    private IConfigurationRoot Configuration =>
        (IConfigurationRoot)ServiceProvider.GetRequiredService<IConfiguration>();

    private GetRuntimeSettings.Handler GetHandler => ServiceProvider.GetRequiredService<GetRuntimeSettings.Handler>();

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);

        // files < database < environment, as in the server
        var builder = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Credible:Authentication:Authority"] = "https://localhost",
                ["Credible:Email:FromAddress"] = "file@example.com",
                [MaxVersions] = "10",
            }
        );
        builder.Sources.Add(new ProviderSource(_provider));
        builder.AddInMemoryCollection(new Dictionary<string, string?> { [BlockExpired] = "true" });
        var configuration = builder.Build();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(_provider);
        services.AddScoped<RuntimeSettingsLoader>();

        services
            .AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .ValidateDataAnnotations();
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.Section).ValidateDataAnnotations();
        services.AddSingleton<IPostConfigureOptions<EmailOptions>, EmailOptionsDefaults>();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        services.AddCredibleLocalization();
        services.AddOptions<SecretsOptions>().BindConfiguration(SecretsOptions.Section).ValidateDataAnnotations();
    }

    [Test]
    public async Task Get_ShowsEachSettingWithItsSource()
    {
        var response = await GetHandler.HandleAsync();

        await Assert
            .That(response.Settings.Select(s => s.Key))
            .IsEquivalentTo(RuntimeSettingCatalog.All.Select(d => d.Key));

        var allowRegistration = Find(response, AllowRegistration);
        await Assert.That(allowRegistration.Source).IsEqualTo(RuntimeSettingSource.Default);
        await Assert.That(allowRegistration.Value).IsEqualTo("false");

        var fromAddress = Find(response, FromAddress);
        await Assert.That(fromAddress.Source).IsEqualTo(RuntimeSettingSource.File);
        await Assert.That(fromAddress.Value).IsEqualTo("file@example.com");

        var blockExpired = Find(response, BlockExpired);
        await Assert.That(blockExpired.Source).IsEqualTo(RuntimeSettingSource.Environment);
        await Assert.That(blockExpired.IsLocked).IsTrue();

        await Assert.That(Find(response, Provider).Choices).IsEquivalentTo(["Smtp", "SendGrid"]);
        await Assert.That(Find(response, "Credible:Email:Timeout").Value).IsEqualTo("00:00:10");

        var maxFileSize = Find(response, MaxFileSize);
        await Assert.That(maxFileSize.Type).IsEqualTo(RuntimeSettingType.ByteSize);
        await Assert.That(maxFileSize.Value).IsEqualTo("5242880");

        // the provider's own settings apply only to it
        await Assert.That(Find(response, FromAddress).AppliesWhen).IsNull();
        await Assert
            .That(Find(response, ApiKey).AppliesWhen)
            .IsEqualTo(new RuntimeSettingCondition(Provider, "SendGrid"));
        await Assert
            .That(Find(response, "Credible:Email:Smtp:EnableSsl").AppliesWhen)
            .IsEqualTo(new RuntimeSettingCondition(Provider, "Smtp"));
    }

    [Test]
    public async Task Get_And_Update_AreForAdministratorsOnly()
    {
        UseNormalUser();

        await Assert
            .ThrowsAsync<ApiException>(() => GetHandler.HandleAsync())
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(Request((AllowRegistration, "true"))))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Update_SavesTheValue_AndTheOptionsSeeItRightAway()
    {
        var monitor = ServiceProvider.GetRequiredService<IOptionsMonitor<AuthenticationOptions>>();
        await Assert.That(monitor.CurrentValue.AllowRegistration).IsFalse();

        var response = await Handler.HandleAsync(Request((AllowRegistration, "True"), (FromAddress, "db@example.com")));

        await Assert.That(monitor.CurrentValue.AllowRegistration).IsTrue();
        await Assert.That(Configuration[FromAddress]).IsEqualTo("db@example.com");

        var fromAddress = Find(response, FromAddress);
        await Assert.That(fromAddress.Source).IsEqualTo(RuntimeSettingSource.Database);
        await Assert.That(fromAddress.DefaultValue).IsEqualTo("file@example.com");

        var row = await DbContext.Settings.AsNoTracking().SingleAsync(s => s.Key == AllowRegistration);
        await Assert.That(row.Value).IsEqualTo("true");
    }

    [Test]
    public async Task Update_OfAValuePinnedByTheEnvironment_IsRefused()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(Request((BlockExpired, "false"))));

        await Assert.That(ex!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await DbContext.Settings.AnyAsync()).IsFalse();
    }

    [Test]
    [Arguments("Credible:Database:Provider")]
    [Arguments("ConnectionStrings:Database")]
    [Arguments("Credible:Authentication:Authority")]
    public async Task Update_OfASettingNotInTheCatalog_IsRefused(string key)
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(Request((key, "x"))));
    }

    [Test]
    public async Task Get_IsInTheLanguageOfTheRequest()
    {
        await GetHandler.HandleAsync();
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

        var setting = Find(await GetHandler.HandleAsync(), FromName);

        await Assert
            .That((setting.Group, setting.Name, setting.Description))
            .IsEqualTo(("E-Mail", "Absendername", "Der Name, unter dem E-Mails gesendet werden."));
    }

    [Test]
    [Arguments(ExpiryWarningDays, "5000", "Die Ablaufwarnung muss zwischen 0 und 3650 Tagen liegen.")]
    [Arguments(FromAddress, "not an address", "Die Absenderadresse ist keine gültige E-Mail-Adresse.")]
    [Arguments("Credible:Email:Timeout", "00:00:00", "Das Zeitlimit für E-Mails muss größer als 0 sein.")]
    [Arguments(ExpiryWarningDays, "soon", "„Ablaufwarnung (Tage)“ muss eine ganze Zahl sein.")]
    [Arguments(
        MaxVersions,
        "3000000000",
        "Die Zahl für „Aufzubewahrende Versionen“ liegt außerhalb des zulässigen Bereichs."
    )]
    [Arguments(Provider, "Pigeon", "„Anbieter“ muss einer dieser Werte sein: Smtp, SendGrid.")]
    public async Task Update_WithAnInvalidValue_SaysWhyInTheLanguageOfTheRequest(
        string key,
        string value,
        string expected
    )
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(Request((key, value))));

        await Assert.That(ex!.Errors).IsEquivalentTo([expected]);
    }

    [Test]
    [Arguments(ExpiryWarningDays, "5000")]
    [Arguments(ExpiryWarningDays, "soon")]
    [Arguments(DefaultLanguage, "eo")]
    [Arguments(ExpiryWarningDays, "3000000000")]
    [Arguments(AllowRegistration, "maybe")]
    [Arguments(Provider, "Pigeon")]
    [Arguments(FromAddress, "not an address")]
    [Arguments("Credible:Email:Timeout", "00:00:00")]
    [Arguments(MaxFileSize, "-1")]
    [Arguments(MaxFileSize, "5 MB")]
    public async Task Update_WithAnInvalidValue_IsRefused_AndNothingIsSaved(string key, string value)
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(Request((MaxVersions, "3"), (key, value)))
        );

        await Assert.That(ex!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(ex.Errors).IsNotEmpty();
        await Assert.That(await DbContext.Settings.AnyAsync()).IsFalse();
        await Assert.That(Configuration[MaxVersions]).IsEqualTo("10");
    }

    [Test]
    public async Task Update_WithAnEmptyFromAddress_DerivesItFromTheAuthority()
    {
        await Handler.HandleAsync(Request((FromAddress, "")));

        await Assert.That(Configuration[FromAddress]).IsEqualTo("");
        await Assert
            .That(ServiceProvider.GetRequiredService<IOptionsMonitor<EmailOptions>>().CurrentValue.FromAddress)
            .IsEqualTo("credible@localhost");
    }

    [Test]
    public async Task Update_OfTheDefaultLanguage_AppliesToTheNextMail()
    {
        var response = await Handler.HandleAsync(Request((DefaultLanguage, "de")));

        await Assert.That(Find(response, DefaultLanguage).Choices).IsEquivalentTo(Languages.Supported);
        var rendered = await ServiceProvider
            .GetRequiredService<EmailRenderer>()
            .RenderAsync(null, () => new EmailMessage("Subject", "Heading"));
        await Assert.That(rendered.Text).Contains("Gesendet von Credible");
    }

    [Test]
    public async Task Update_ValidatesTheChangesTogether()
    {
        // SendGrid needs an API key
        await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(Request((Provider, "SendGrid"))));

        await Handler.HandleAsync(Request((Provider, "SendGrid"), (ApiKey, "SG.key")));

        await Assert.That(Configuration[Provider]).IsEqualTo("SendGrid");
    }

    [Test]
    public async Task SensitiveValue_IsNotReturned_AndLeftOutOfTheAudit()
    {
        var response = await Handler.HandleAsync(Request((ApiKey, "SG.secret-key")));

        var setting = Find(response, ApiKey);
        await Assert.That(setting.Value).IsNull();
        await Assert.That(setting.DefaultValue).IsNull();
        await Assert.That(setting.HasValue).IsTrue();
        await Assert.That(setting.Source).IsEqualTo(RuntimeSettingSource.Database);

        var row = await DbContext.Settings.AsNoTracking().SingleAsync(s => s.Key == ApiKey);
        await Assert.That(row.Value).IsNull();
        var protector = ServiceProvider.GetRequiredService<ISecretProtector>();
        var stored = await protector.UnprotectTextAsync(
            row.KeyId,
            row.SensitiveValue,
            ProtectionPurposes.Setting(ApiKey)
        );
        await Assert.That(stored).IsEqualTo("SG.secret-key");
        // stored encrypted if a key is configured
        await Assert.That(row.KeyId != null).IsEqualTo(EncryptionKey != null);
        await Assert.That(row.SensitiveValue!.Contains("secret-key")).IsEqualTo(EncryptionKey == null);
        await Assert.That(Configuration[ApiKey]).IsEqualTo("SG.secret-key");

        var audit = string.Join(" ", await DbContext.Audit.Select(a => a.OldValues + a.NewValues).ToListAsync());
        await Assert.That(audit).DoesNotContain("secret-key");
    }

    [Test]
    public async Task Reset_RemovesTheDatabaseValue_AndFallsBackToTheFile()
    {
        await Handler.HandleAsync(Request((MaxVersions, "3"), (FromName, "Credible")));
        await Assert.That(Configuration[MaxVersions]).IsEqualTo("3");

        var response = await Handler.HandleAsync(Request((MaxVersions, null), (FromName, null)));

        await Assert.That(Configuration[MaxVersions]).IsEqualTo("10");
        await Assert.That(Configuration[FromName]).IsNull();
        await Assert.That(Find(response, MaxVersions).Source).IsEqualTo(RuntimeSettingSource.File);
        await Assert.That(Find(response, FromName).Source).IsEqualTo(RuntimeSettingSource.Default);
        await Assert.That(await DbContext.Settings.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task Update_IsAudited()
    {
        await Handler.HandleAsync(Request((FromName, "Credible")));

        var entry = await DbContext.Audit.SingleAsync(a => a.Table == "Setting");
        await Assert.That(entry.NewValues).Contains("Credible");
    }

    [Test]
    public async Task Loader_IgnoresRowsOfOtherKeys()
    {
        DbContext.Settings.AddRange(
            new SettingEntity { Key = "Credible:Database:Provider", Value = "SqlServer" },
            new SettingEntity { Key = "ConnectionStrings:Database", Value = "Data Source=elsewhere" },
            new SettingEntity { Key = "Credible:Authentication:Authority", Value = "https://evil.example.com" },
            new SettingEntity { Key = MaxVersions, Value = "7" }
        );
        await DbContext.SaveChangesAsync();

        var changed = await ServiceProvider.GetRequiredService<RuntimeSettingsLoader>().LoadAsync();

        await Assert.That(changed).IsTrue();
        await Assert.That(Configuration[MaxVersions]).IsEqualTo("7");
        await Assert.That(Configuration["Credible:Database:Provider"]).IsNull();
        await Assert.That(Configuration["ConnectionStrings:Database"]).IsNull();
        await Assert.That(Configuration["Credible:Authentication:Authority"]).IsEqualTo("https://localhost");
    }

    [Test]
    public async Task Loader_PicksUpChangesMadeByAnotherInstance()
    {
        var loader = ServiceProvider.GetRequiredService<RuntimeSettingsLoader>();
        await Assert.That(await loader.LoadAsync()).IsFalse();

        DbContext.Settings.Add(new SettingEntity { Key = AllowRegistration, Value = "true" });
        await DbContext.SaveChangesAsync();

        await Assert.That(await loader.LoadAsync()).IsTrue();
        await Assert
            .That(
                ServiceProvider
                    .GetRequiredService<IOptionsMonitor<AuthenticationOptions>>()
                    .CurrentValue.AllowRegistration
            )
            .IsTrue();
        await Assert.That(await loader.LoadAsync()).IsFalse();
    }

    private static RuntimeSetting Find(RuntimeSettingsResponse response, string key) =>
        response.Settings.Single(s => s.Key == key);

    private static UpdateRuntimeSettingsRequest Request(params (string Key, string? Value)[] changes) =>
        new(changes.Select(c => new RuntimeSettingChange(c.Key, c.Value)).ToList());

    private sealed class ProviderSource(DatabaseConfigurationProvider provider) : IConfigurationSource
    {
        public IConfigurationProvider Build(IConfigurationBuilder builder) => provider;
    }
}

/// <summary>
/// The tests of <see cref="RuntimeSettingsTest"/> with the sensitive values encrypted.
/// </summary>
[InheritsTests]
public class EncryptedRuntimeSettingsTest : RuntimeSettingsTest
{
    protected override string? EncryptionKey => TestEncryptionKey;
}
