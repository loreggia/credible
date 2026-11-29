using Credible.Server.Features.Settings;
using Credible.Server.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;

namespace Credible.Server.Tests.Infrastructure;

public class DatabaseConfigurationProviderTest
{
    [Test]
    public async Task AddRuntimeSettings_GoesAfterTheFiles_AndBeforeTheEnvironment()
    {
        var builder = new ConfigurationBuilder()
            .AddEnvironmentVariables("DOTNET_")
            .AddJsonFile("appsettings.test.json", optional: true)
            .AddEnvironmentVariables()
            .AddCommandLine([]);

        var provider = builder.AddRuntimeSettings();

        await Assert.That(builder.Sources[2]).IsTypeOf<DatabaseConfigurationSource>();
        await Assert.That(((DatabaseConfigurationSource)builder.Sources[2]).Provider).IsSameReferenceAs(provider);
    }

    [Test]
    public async Task DatabaseValues_WinOverTheFiles_ButNotOverTheEnvironment()
    {
        var builder = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Credible:A"] = "file", ["Credible:B"] = "file" }
        );
        var provider = builder.AddRuntimeSettings();
        builder.Add(new MemoryConfigurationSource { InitialData = [new("Credible:B", "environment")] });
        var configuration = builder.Build();

        provider.Set([new("Credible:A", "database"), new("Credible:B", "database")]);

        await Assert.That(configuration["Credible:A"]).IsEqualTo("database");
        await Assert.That(configuration["Credible:B"]).IsEqualTo("environment");
    }

    [Test]
    public async Task Set_SignalsAReload_OnlyWhenTheValuesChange()
    {
        var builder = new ConfigurationBuilder();
        var provider = builder.AddRuntimeSettings();
        var configuration = builder.Build();
        var reloads = 0;
        Microsoft.Extensions.Primitives.ChangeToken.OnChange(configuration.GetReloadToken, () => reloads++);

        await Assert.That(provider.Set([new("Credible:A", "1")])).IsTrue();
        await Assert.That(provider.Set([new("credible:a", "1")])).IsFalse();
        await Assert.That(provider.Set([])).IsTrue();

        await Assert.That(reloads).IsEqualTo(2);
        await Assert.That(configuration["Credible:A"]).IsNull();
    }

    [Test]
    [Arguments("Credible:Database:Provider")]
    [Arguments("credible:database")]
    [Arguments("ConnectionStrings:Database")]
    [Arguments("ConnectionStrings:Smtp")]
    public async Task ConnectionSettings_AreNeverReadFromTheDatabase(string key)
    {
        var builder = new ConfigurationBuilder();
        var provider = builder.AddRuntimeSettings();
        var configuration = builder.Build();

        provider.Set([new(key, "from the database")]);

        await Assert.That(DatabaseConfigurationProvider.IsIgnored(key)).IsTrue();
        await Assert.That(configuration[key]).IsNull();
    }

    [Test]
    public async Task OtherKeys_StartingLikeIgnoredOnes_AreRead()
    {
        await Assert.That(DatabaseConfigurationProvider.IsIgnored("Credible:DatabaseBackup")).IsFalse();
        await Assert.That(DatabaseConfigurationProvider.IsIgnored("Credible:Email:FromAddress")).IsFalse();
    }

    [Test]
    public async Task Catalog_HasValidDefaults_AndNoConnectionSettings()
    {
        foreach (var definition in RuntimeSettingCatalog.All)
        {
            await Assert.That(DatabaseConfigurationProvider.IsIgnored(definition.Key)).IsFalse();

            // the built-in default is a valid value of the type
            if (definition.GetDefault() is { } value)
            {
                await Assert.That(definition.TryNormalize(value, out var normalized, out _)).IsTrue();
                await Assert.That(normalized).IsEqualTo(value);
            }
        }

        await Assert
            .That(RuntimeSettingCatalog.All.Select(d => d.Key).Distinct().Count())
            .IsEqualTo(RuntimeSettingCatalog.All.Count);
    }
}
