using System.Collections.Concurrent;
using Credible.Server.Encryption;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Encryption;

/// <summary>
/// Rotating the KEK: the current one is <see cref="DbContextTest.TestEncryptionKey"/>, the previous one
/// <see cref="PreviousKey"/>.
/// </summary>
public class KekRotationTest : DbContextTest
{
    private const string PreviousKey = "HxwdHhscGRgXFhUUExIREA8ODQwLCgkIBwYFBAMCAQA=";
    private const string UnknownKey = "ICAgICAgICAgICAgICAgICAgICAgICAgICAgICAgICA=";

    private readonly LogCapture _logs = new();

    protected override string? EncryptionKey => TestEncryptionKey;

    private ExistingDataEncryptor Encryptor => ServiceProvider.GetRequiredService<ExistingDataEncryptor>();

    private KeyEncryptionKeys Keks => ServiceProvider.GetRequiredService<KeyEncryptionKeys>();

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.Configure<EncryptionOptions>(o => o.PreviousKey = PreviousKey);
        services.AddSingleton<ILoggerProvider>(_logs);
    }

    [Test]
    public async Task Encrypt_RewrapsTheDataProtectionKeysOfThePreviousKek()
    {
        Stored(PreviousKey, "previous");
        var current = Stored(TestEncryptionKey, "current");
        Stored(UnknownKey, "unknown");
        await DbContext.SaveChangesAsync();

        await Encryptor.EncryptAsync();

        DbContext.ChangeTracker.Clear();
        var keys = await DbContext.DataProtectionKeys.ToDictionaryAsync(k => k.FriendlyName!, k => k.Xml!);
        await Assert.That(keys.Keys).IsEquivalentTo(["previous", "current"]);
        await Assert.That(keys["previous"]).Contains(Keks.Current!.Id).And.DoesNotContain(Keks.Previous!.Id);
        await Assert.That(keys["current"]).IsEqualTo(current.Xml);

        // readable without the previous KEK
        var withoutPrevious = new KeyEncryptionKeys(Options.Create(new EncryptionOptions { Key = TestEncryptionKey }));
        await Assert
            .That(KeyRingXmlEncryptor.Rewrap(keys["previous"], withoutPrevious).Result)
            .IsEqualTo(RewrapResult.Unchanged);

        await Assert.That(_logs.Messages).Contains(m => m.Contains("isn't used anymore") && m.Contains("PreviousKey"));
    }

    [Test]
    public async Task Encrypt_WhileThePreviousKekIsStillUsed_SaysSo()
    {
        // e.g. an instance with the old configuration adds a data key after this one rewrapped them
        var previousKek = SymmetricKeyEncryptionKey.Parse(PreviousKey)!;
        DbContext.DataKeys.Add(
            new Credible.Server.DataAccess.Entities.DataKeyEntity
            {
                KekId = previousKek.Id,
                WrappedKey = previousKek.Wrap(new byte[32]),
                Created = DateTimeOffset.UtcNow,
            }
        );
        await DbContext.SaveChangesAsync();

        await Encryptor.EncryptAsync();

        await Assert.That(_logs.Messages).Contains(m => m.Contains("is still used"));
    }

    private DataProtectionKey Stored(string kek, string name)
    {
        var keks = new KeyEncryptionKeys(Options.Create(new EncryptionOptions { Key = kek }));
        var info = new KeyRingXmlEncryptor(keks.Current!).Encrypt(new System.Xml.Linq.XElement("masterKey", name));
        var key = new DataProtectionKey { FriendlyName = name, Xml = KeyRingXmlEncryptorTest.Stored(info) };
        DbContext.DataProtectionKeys.Add(key);
        return key;
    }

    private sealed class LogCapture : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Enqueue(formatter(state, exception));

        public void Dispose() { }
    }
}
