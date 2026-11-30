using Credible.Server.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Encryption;

/// <summary>
/// Brings the stored data under the current KEK on startup, after <see cref="DataKeyRing.InitializeAsync"/> has wrapped
/// the data keys with it:
/// <list type="bullet">
/// <item>Encrypts the values stored before a KEK was configured, so an instance that started without one can be
/// secured later. The rows are read in batches; each is updated only if it's still unencrypted, so a value written
/// meanwhile by another instance isn't overwritten. The updates bypass the audit log and don't change who modified the
/// rows last.</item>
/// <item>Wraps the data protection keys of the previous KEK with the current one, and tells when the previous KEK
/// isn't used anymore.</item>
/// <item>Deletes the data protection keys that are unencrypted (their format is internal to ASP.NET Core), wrapped by
/// a KEK that isn't configured anymore or invalid; revocations are kept. New keys are created, so users have to sign in again, and the links in password
/// reset and confirmation mails sent before stop working.</item>
/// </list>
/// </summary>
public sealed partial class ExistingDataEncryptor
{
    /// <summary>
    /// How many rows are read at a time.
    /// </summary>
    public const int BatchSize = 100;

    private readonly ApplicationDbContext _dbContext;
    private readonly KeyEncryptionKeys _keks;
    private readonly ILogger<ExistingDataEncryptor> _logger;
    private readonly ISecretProtector _protector;

    public ExistingDataEncryptor(
        ApplicationDbContext dbContext,
        ISecretProtector protector,
        KeyEncryptionKeys keks,
        ILogger<ExistingDataEncryptor> logger
    )
    {
        _dbContext = dbContext;
        _protector = protector;
        _keks = keks;
        _logger = logger;
    }

    /// <summary>
    /// Encrypts the unencrypted rows and updates the data protection keys; nothing if encryption isn't configured.
    /// </summary>
    /// <param name="cancellationToken">Stops between rows; the rest is encrypted the next time.</param>
    /// <returns>The number of rows encrypted.</returns>
    public async Task<int> EncryptAsync(CancellationToken cancellationToken = default)
    {
        if (!_protector.IsEnabled)
        {
            return 0;
        }

        var count =
            await EncryptSecretValuesAsync(cancellationToken)
            + await EncryptSecretVersionsAsync(cancellationToken)
            + await EncryptSettingsAsync(cancellationToken)
            + await EncryptTokenCertificatesAsync(cancellationToken);
        if (count > 0)
        {
            LogEncrypted(_logger, count);
        }

        await DeleteUnencryptedDataProtectionKeysAsync(cancellationToken);
        await RewrapDataProtectionKeysAsync(cancellationToken);
        await CheckPreviousKekAsync(cancellationToken);
        return count;
    }

    private async Task RewrapDataProtectionKeysAsync(CancellationToken cancellationToken)
    {
        var current = _keks.Current!.Id;

        // only a few rows: a key is added every 90 days
        var keys = await _dbContext
            .DataProtectionKeys.AsNoTracking()
            .Where(k => k.Xml != null && !k.Xml.Contains(current))
            .Select(k => new { k.Id, k.Xml })
            .ToListAsync(cancellationToken);

        var rewrapped = 0;
        var deleted = 0;
        foreach (var key in keys)
        {
            var (result, xml) = KeyRingXmlEncryptor.Rewrap(key.Xml!, _keks);
            // unless another instance changed the key meanwhile
            var row = _dbContext.DataProtectionKeys.Where(k => k.Id == key.Id && k.Xml == key.Xml);
            switch (result)
            {
                case RewrapResult.Rewrapped:
                    rewrapped += await row.ExecuteUpdateAsync(s => s.SetProperty(k => k.Xml, xml), cancellationToken);
                    break;
                case RewrapResult.Unreadable:
                    deleted += await row.ExecuteDeleteAsync(cancellationToken);
                    break;
            }
        }

        if (rewrapped > 0)
        {
            LogDataProtectionKeysRewrapped(_logger, rewrapped, current);
        }

        if (deleted > 0)
        {
            LogUnreadableDataProtectionKeysDeleted(_logger, deleted);
        }
    }

    private async Task CheckPreviousKekAsync(CancellationToken cancellationToken)
    {
        if (_keks.Previous is not { } previous)
        {
            return;
        }

        var inUse =
            await _dbContext.DataKeys.AnyAsync(k => k.KekId == previous.Id, cancellationToken)
            || await _dbContext.DataProtectionKeys.AnyAsync(
                k => k.Xml != null && k.Xml.Contains(previous.Id),
                cancellationToken
            );
        if (inUse)
        {
            // e.g. an instance with the old configuration added a key meanwhile
            LogPreviousKekStillUsed(_logger, previous.Id, _keks.PreviousSetting!);
        }
        else
        {
            LogPreviousKekUnused(_logger, previous.Id, _keks.PreviousSetting!);
        }
    }

    private async Task DeleteUnencryptedDataProtectionKeysAsync(CancellationToken cancellationToken)
    {
        // an encrypted key holds its secret in an <encryptedSecret> element; the <revocation> elements hold no secret
        // and are kept, so revoked keys stay revoked
        var deleted = await _dbContext
            .DataProtectionKeys.Where(k =>
                k.Xml != null && k.Xml.StartsWith("<key") && !k.Xml.Contains("encryptedSecret")
            )
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            LogDataProtectionKeysDeleted(_logger, deleted);
        }
    }

    private async Task<int> EncryptSecretValuesAsync(CancellationToken cancellationToken)
    {
        var count = 0;
        long lastId = 0;
        while (true)
        {
            var batch = await _dbContext
                .SecretValues.AsNoTracking()
                .Where(v => v.Id > lastId && v.KeyId == null && (v.Value != null || v.Content != null))
                .OrderBy(v => v.Id)
                .Select(v => new Row(
                    v.Id,
                    v.Secret.Uid,
                    v.Environment == null ? null : v.Environment.Uid,
                    v.Value,
                    v.Content
                ))
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                return count;
            }

            foreach (var row in batch)
            {
                var (keyId, value, content) = Protect(row);
                count += await _dbContext
                    .SecretValues.Where(v => v.Id == row.Id && v.KeyId == null)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(v => v.KeyId, keyId)
                                .SetProperty(v => v.Value, value)
                                .SetProperty(v => v.Content, content),
                        cancellationToken
                    );
            }

            lastId = batch[^1].Id;
        }
    }

    private async Task<int> EncryptSecretVersionsAsync(CancellationToken cancellationToken)
    {
        var count = 0;
        long lastId = 0;
        while (true)
        {
            var batch = await _dbContext
                .SecretValueVersions.AsNoTracking()
                .Where(v => v.Id > lastId && v.KeyId == null && (v.Value != null || v.Content != null))
                .OrderBy(v => v.Id)
                .Select(v => new Row(
                    v.Id,
                    v.Secret.Uid,
                    v.Environment == null ? null : v.Environment.Uid,
                    v.Value,
                    v.Content
                ))
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                return count;
            }

            foreach (var row in batch)
            {
                var (keyId, value, content) = Protect(row);
                count += await _dbContext
                    .SecretValueVersions.Where(v => v.Id == row.Id && v.KeyId == null)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(v => v.KeyId, keyId)
                                .SetProperty(v => v.Value, value)
                                .SetProperty(v => v.Content, content),
                        cancellationToken
                    );
            }

            lastId = batch[^1].Id;
        }
    }

    private async Task<int> EncryptSettingsAsync(CancellationToken cancellationToken)
    {
        // only a few rows
        var rows = await _dbContext
            .Settings.AsNoTracking()
            .Where(s => s.KeyId == null && s.SensitiveValue != null)
            .Select(s => new
            {
                s.Id,
                s.Key,
                s.SensitiveValue,
            })
            .ToListAsync(cancellationToken);

        var count = 0;
        foreach (var row in rows)
        {
            var (keyId, value) = _protector.ProtectText(row.SensitiveValue!, ProtectionPurposes.Setting(row.Key));
            count += await _dbContext
                .Settings.Where(s => s.Id == row.Id && s.KeyId == null)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(x => x.KeyId, keyId).SetProperty(x => x.SensitiveValue, value),
                    cancellationToken
                );
        }

        return count;
    }

    private async Task<int> EncryptTokenCertificatesAsync(CancellationToken cancellationToken)
    {
        // only a few rows
        var rows = await _dbContext
            .TokenCertificates.AsNoTracking()
            .Where(c => c.KeyId == null)
            .Select(c => new { c.Id, c.Data })
            .ToListAsync(cancellationToken);

        var count = 0;
        foreach (var row in rows)
        {
            var (keyId, data) = _protector.Protect(row.Data, ProtectionPurposes.TokenCertificate);
            count += await _dbContext
                .TokenCertificates.Where(c => c.Id == row.Id && c.KeyId == null)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(x => x.KeyId, keyId).SetProperty(x => x.Data, data),
                    cancellationToken
                );
        }

        return count;
    }

    private (long? KeyId, string? Value, byte[]? Content) Protect(Row row)
    {
        long? keyId = null;
        string? value = null;
        byte[]? content = null;
        if (row.Value != null)
        {
            (keyId, value) = _protector.ProtectText(
                row.Value,
                ProtectionPurposes.SecretValue(row.SecretUid, row.EnvironmentUid)
            );
        }

        if (row.Content != null)
        {
            (keyId, content) = _protector.Protect(
                row.Content,
                ProtectionPurposes.SecretFile(row.SecretUid, row.EnvironmentUid)
            );
        }

        return (keyId, value, content);
    }

    private sealed record Row(long Id, Guid SecretUid, Guid? EnvironmentUid, string? Value, byte[]? Content);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Encrypted {Count} rows stored before encryption was configured."
    )]
    private static partial void LogEncrypted(ILogger logger, int count);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Deleted {Count} unencrypted data protection keys: users have to sign in again, and the links in "
            + "password reset and confirmation mails sent before don't work anymore."
    )]
    private static partial void LogDataProtectionKeysDeleted(ILogger logger, int count);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Wrapped {Count} data protection keys with the key-encryption key {Id}."
    )]
    private static partial void LogDataProtectionKeysRewrapped(ILogger logger, int count, string id);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Deleted {Count} data protection keys that can't be read (wrapped by a key-encryption key that isn't "
            + "configured anymore, or invalid): users have to sign in again, and the links in password reset and confirmation mails sent before don't "
            + "work anymore."
    )]
    private static partial void LogUnreadableDataProtectionKeysDeleted(ILogger logger, int count);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The previous key-encryption key {Id} isn't used anymore: remove {Setting} once all instances run "
            + "with the current one."
    )]
    private static partial void LogPreviousKekUnused(ILogger logger, string id, string setting);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The previous key-encryption key {Id} is still used, e.g. by an instance with the old configuration: "
            + "keep {Setting} and restart again once all instances run with the current one."
    )]
    private static partial void LogPreviousKekStillUsed(ILogger logger, string id, string setting);
}
