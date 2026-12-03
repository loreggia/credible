using Credible.Server.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Tests.Infrastructure.Email;

public class EmailOptionsDefaultsTest
{
    [Test]
    [Arguments("https://credible.example.com", "credible@credible.example.com")]
    [Arguments("https://credible.example.com:5000/", "credible@credible.example.com")]
    [Arguments("https://localhost:5000", "credible@localhost")]
    [Arguments("https://bücher.example", "credible@xn--bcher-kva.example")]
    [Arguments("", null)]
    [Arguments(null, null)]
    [Arguments("credible.example.com", null)]
    public async Task GetDefaultFromAddress_UsesTheHostOfTheAuthority(string? authority, string? expected)
    {
        await Assert.That(EmailOptionsDefaults.GetDefaultFromAddress(authority)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" ")]
    public async Task FromAddress_IsDerivedFromTheAuthority_IfNotSet(string? fromAddress)
    {
        var options = Create(("Credible:Authentication:Authority", "https://credible.example.com"), Email(fromAddress));

        await Assert.That(options.Value.FromAddress).IsEqualTo("credible@credible.example.com");
    }

    [Test]
    public async Task FromAddress_IsKept_IfSet()
    {
        var options = Create(
            ("Credible:Authentication:Authority", "https://credible.example.com"),
            Email("mail@example.com")
        );

        await Assert.That(options.Value.FromAddress).IsEqualTo("mail@example.com");
    }

    [Test]
    public async Task FromAddress_IsRequired_IfTheAuthorityIsNoUrl()
    {
        var options = Create(("Credible:Authentication:Authority", "credible"), Email(null));

        var ex = await Assert.ThrowsAsync<OptionsValidationException>(() => Task.FromResult(options.Value));

        await Assert.That(ex!.Failures).Contains(f => f.Contains("from address"));
    }

    private static (string, string?) Email(string? fromAddress) => ("Credible:Email:FromAddress", fromAddress);

    private static IOptions<EmailOptions> Create(params (string Key, string? Value)[] values)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddOptions<AuthenticationOptions>().BindConfiguration(AuthenticationOptions.Section);
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.Section).ValidateDataAnnotations();
        services.AddSingleton<IPostConfigureOptions<EmailOptions>, EmailOptionsDefaults>();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        return services.BuildServiceProvider().GetRequiredService<IOptions<EmailOptions>>();
    }
}
