using System.Security.Cryptography;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.Encryption;

/// <summary>
/// The data keys (<see cref="DataKeyEntity"/>), unwrapped once and kept in memory. <see cref="InitializeAsync"/> runs
/// on startup: it refuses to start if the database holds encrypted data that the configured KEKs can't unwrap, wraps
/// the data keys of the previous KEK with the current one, and generates the first data key.
/// </summary>
public sealed partial class DataKeyRing
{
    private const int KeySize = 32;

    private readonly KeyEncryptionKeys _keks;
    private readonly ILogger<DataKeyRing> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly TimeProvider _timeProvider;
    private DataKey? _current;
    private Dictionary<long, byte[]> _keys = [];

    /// <summary>
    /// Creates the key ring.
    /// </summary>
    /// <param name="keks">The configured KEKs.</param>
    /// <param name="scopeFactory">For the database context.</param>
    /// <param name="timeProvider">The current time.</param>
    /// <param name="logger">The logger.</param>
    public DataKeyRing(
        KeyEncryptionKeys keks,
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<DataKeyRing> logger
    )
    {
        _keks = keks;
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Whether a KEK is configured, so the values are encrypted.
    /// </summary>
    public bool IsConfigured => _keks.Current != null;

    /// <summary>
    /// The data key that encrypts new values: the newest one when the ring was initialized. Null if encryption isn't
    /// configured or <see cref="InitializeAsync"/> hasn't run yet.
    /// </summary>
    // a reference, so the id and the key are always read together
    public DataKey? Current => Volatile.Read(ref _current);

    /// <summary>
    /// Gets a data key. A key that isn't loaded, e.g. because another instance generated it, is read from the database
    /// on its own; <see cref="Current"/> doesn't change.
    /// </summary>
    /// <param name="id">The key's id.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">There's no such key, it's wrapped by a KEK that isn't configured
    /// (e.g. on an instance with an old configuration during a rotation), or encryption isn't configured.</exception>
    public async ValueTask<byte[]> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _keys).TryGetValue(id, out var key))
        {
            return key;
        }

        if (_keks.Current == null)
        {
            throw new InvalidOperationException($"The data is encrypted with data key {id}, but no KEK is configured.");
        }

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            if (_keys.TryGetValue(id, out key))
            {
                return key;
            }

            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var entity = await dbContext.DataKeys.AsNoTracking().FirstOrDefaultAsync(k => k.Id == id, cancellationToken)
                ?? throw new InvalidOperationException($"The data key {id} doesn't exist.");
            var kek = _keks.Find(entity.KekId)
                ?? throw new InvalidOperationException(
                    $"The data key {id} is wrapped by a key-encryption key that isn't configured here."
                );

            key = kek.Unwrap(entity.WrappedKey);
            // copied, so readers without the lock never see a dictionary being changed
            Volatile.Write(ref _keys, new Dictionary<long, byte[]>(_keys) { [id] = key });
            return key;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// Loads the data keys, generating the first one if there's none.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="OptionsValidationException">The database holds data keys, but no KEK is configured that
    /// unwraps them.</exception>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_keks.Current == null)
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (await dbContext.DataKeys.AnyAsync(cancellationToken))
            {
                throw Invalid(
                    "The database holds encrypted data, but no key-encryption key is configured. Configure the "
                        + "certificate or key it was encrypted with."
                );
            }

            LogNotEncrypted(_logger, EncryptionOptions.Section);
            return;
        }

        await LoadAsync(cancellationToken);
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var current = _keks.Current!;

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var entities = await dbContext.DataKeys.ToListAsync(cancellationToken);
            if (entities.Count == 0)
            {
                var key = RandomNumberGenerator.GetBytes(KeySize);
                dbContext.DataKeys.Add(
                    new DataKeyEntity
                    {
                        KekId = current.Id,
                        WrappedKey = current.Wrap(key),
                        Created = _timeProvider.GetUtcNow(),
                    }
                );
                await dbContext.SaveChangesAsync(cancellationToken);

                // another instance may have generated one at the same time: both are used, the newest for new values
                entities = await dbContext.DataKeys.ToListAsync(cancellationToken);
                LogGenerated(_logger);
            }

            var keys = new Dictionary<long, byte[]>();
            var rewrapped = 0;
            foreach (var entity in entities)
            {
                var kek = _keks.Find(entity.KekId)
                    ?? throw Invalid(
                        $"The data key {entity.Id} is wrapped with the key-encryption key '{entity.KekId}', which isn't "
                            + "configured. Configure it as the current or the previous KEK."
                    );

                try
                {
                    keys[entity.Id] = kek.Unwrap(entity.WrappedKey);
                }
                catch (CryptographicException ex)
                {
                    throw Invalid($"The data key {entity.Id} can't be unwrapped with '{entity.KekId}': {ex.Message}");
                }

                if (kek != current)
                {
                    entity.KekId = current.Id;
                    entity.WrappedKey = current.Wrap(keys[entity.Id]);
                    rewrapped++;
                }
            }

            if (rewrapped > 0)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                LogRewrapped(_logger, rewrapped, current.Id);
            }

            Volatile.Write(ref _keys, keys);
            var newest = keys.MaxBy(k => k.Key);
            Volatile.Write(ref _current, new DataKey(newest.Key, newest.Value));
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// An unwrapped data key.
    /// </summary>
    /// <param name="Id">The key's id, stored with the values it encrypts.</param>
    /// <param name="Key">The 256-bit key.</param>
    public sealed record DataKey(long Id, byte[] Key);

    private static OptionsValidationException Invalid(string message) =>
        new(EncryptionOptions.Section, typeof(EncryptionOptions), [$"{EncryptionOptions.Section}: {message}"]);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No key-encryption key is configured ({Section}): the secrets are stored unencrypted, readable by "
            + "anyone with access to the database."
    )]
    private static partial void LogNotEncrypted(ILogger logger, string section);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generated a data key for encrypting the sensitive data.")]
    private static partial void LogGenerated(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Wrapped {Count} data keys with the key-encryption key {Id}."
    )]
    private static partial void LogRewrapped(ILogger logger, int count, string id);
}
