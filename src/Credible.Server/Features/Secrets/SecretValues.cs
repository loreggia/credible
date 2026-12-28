using System.Globalization;
using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Sets the default value and the per-environment overrides of a secret, for creating and updating it. A value
/// secret's values are text; a file secret's values are files uploaded as multipart parts (see
/// <see cref="SecretFileParts"/>), and a file that isn't uploaded again is kept. Every value that's set is kept as a
/// new version (see <see cref="SecretValueVersionEntity"/>). The values are encrypted with
/// <see cref="ISecretProtector"/>; a version holds the same encrypted value as the value it was taken from.
/// </summary>
internal static class SecretValues
{
    private const string DefaultContentType = "application/octet-stream";

    /// <summary>
    /// Adds the rules for the overrides of a create or update request.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="validator">The validator to add the rules to.</param>
    /// <param name="overrides">Selects the overrides.</param>
    public static void AddRules<T>(
        AbstractValidator<T> validator,
        Expression<Func<T, IEnumerable<SecretValueOverride>?>> overrides
    )
    {
        validator.RuleForEach(overrides).ChildRules(o => o.RuleFor(x => x.EnvironmentUid).NotEqual(Guid.Empty));
        validator
            .RuleFor(overrides)
            .Must(o => o == null || o.Select(x => x.EnvironmentUid).Distinct().Count() == o.Count())
            .WithMessage(_ => SecretsTexts.DuplicateOverride);
    }

    /// <summary>
    /// Sets the values of a secret from a create or update request.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="protector">Encrypts the values.</param>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="value">The default value of a value secret.</param>
    /// <param name="expiresAt">When the default value expires, or null if it doesn't.</param>
    /// <param name="overrides">The overrides, with their expiry; null keeps them as they are.</param>
    /// <param name="files">The uploaded files of a file secret.</param>
    /// <param name="maxFileSize">The largest file allowed, in bytes.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">Bad request: the values don't fit the secret's kind, an environment doesn't
    /// exist, or a file is missing or too large.</exception>
    public static async Task SetAsync(
        ApplicationDbContext dbContext,
        ISecretProtector protector,
        SecretEntity secret,
        string? value,
        DateTimeOffset? expiresAt,
        IEnumerable<SecretValueOverride>? overrides,
        IFormFileCollection? files,
        long maxFileSize,
        CancellationToken cancellationToken
    )
    {
        var wanted = overrides?.ToList();
        var environments = await LoadEnvironmentsAsync(dbContext, wanted, cancellationToken);
        var changed = new List<SecretValueEntity>();

        // environments have positive ids, so 0 stands for the default value
        var expiries = new Dictionary<long, DateTimeOffset?> { [0] = ToStored(expiresAt) };
        foreach (var o in wanted ?? [])
        {
            expiries[environments[o.EnvironmentUid].Id] = ToStored(o.ExpiresAt);
        }

        if (secret.Kind == SecretKind.Value)
        {
            if (files is { Count: > 0 })
            {
                throw ApiException.BadRequest(SecretsTexts.FilesNotAllowed);
            }

            if (wanted?.Any(o => o.Value == null) == true)
            {
                throw ApiException.BadRequest(SecretsTexts.OverrideValueRequired);
            }

            await SetTextAsync(protector, secret, null, value, changed, cancellationToken);
            if (wanted != null)
            {
                RemoveOthers(secret, wanted, environments);
                foreach (var o in wanted)
                {
                    await SetTextAsync(
                        protector,
                        secret,
                        environments[o.EnvironmentUid],
                        o.Value,
                        changed,
                        cancellationToken
                    );
                }
            }

            await SetExpiriesAsync(dbContext, secret, expiries, changed, cancellationToken);
            await AddVersionsAsync(dbContext, secret, changed, cancellationToken);
            return;
        }

        if (value != null || wanted?.Any(o => o.Value != null) == true)
        {
            throw ApiException.BadRequest(SecretsTexts.ValuesAreFiles);
        }

        var uploads = await ReadUploadsAsync(files, maxFileSize, cancellationToken);
        var known = (wanted ?? []).Select(o => SecretFileParts.ForEnvironment(o.EnvironmentUid)).ToHashSet();
        if (uploads.Keys.FirstOrDefault(k => k != SecretFileParts.Default && !known.Contains(k)) is { } unknown)
        {
            throw ApiException.BadRequest(
                string.Format(CultureInfo.CurrentCulture, SecretsTexts.FileUnknownOverride, uploads[unknown].FileName)
            );
        }

        if (uploads.TryGetValue(SecretFileParts.Default, out var defaultFile))
        {
            SetFile(protector, secret, null, defaultFile, changed);
        }

        if (wanted != null)
        {
            RemoveOthers(secret, wanted, environments);
            foreach (var o in wanted)
            {
                var environment = environments[o.EnvironmentUid];
                if (uploads.TryGetValue(SecretFileParts.ForEnvironment(o.EnvironmentUid), out var file))
                {
                    SetFile(protector, secret, environment, file, changed);
                }
                else if (secret.Values.All(v => v.EnvironmentId != environment.Id))
                {
                    throw ApiException.BadRequest(
                        string.Format(CultureInfo.CurrentCulture, SecretsTexts.OverrideFileRequired, environment.Name)
                    );
                }
            }
        }

        if (secret.Values.Count == 0)
        {
            throw ApiException.BadRequest(SecretsTexts.FileRequired);
        }

        await SetExpiriesAsync(dbContext, secret, expiries, changed, cancellationToken);
        await AddVersionsAsync(dbContext, secret, changed, cancellationToken);
    }

    /// <summary>
    /// Sets one value of a secret, the default value or one override, and leaves the others as they are. A value is a
    /// new version if it changed or the current one is revoked, so setting a value is how a revoked one is replaced.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="protector">Encrypts the value.</param>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="environment">The environment of the override, or null for the default value.</param>
    /// <param name="value">The value of a value secret.</param>
    /// <param name="files">The uploaded file of a file secret: one file, in any part.</param>
    /// <param name="expiresAt">When the value expires, or null if it doesn't.</param>
    /// <param name="maxFileSize">The largest file allowed, in bytes.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The value, with its version.</returns>
    /// <exception cref="ApiException">Bad request: the value or the file is missing, or the file is too large.
    /// Conflict: the value doesn't fit the secret's kind.</exception>
    public static async Task<SecretValueEntity> SetOneAsync(
        ApplicationDbContext dbContext,
        ISecretProtector protector,
        SecretEntity secret,
        EnvironmentEntity? environment,
        string? value,
        IFormFileCollection? files,
        DateTimeOffset? expiresAt,
        long maxFileSize,
        CancellationToken cancellationToken
    )
    {
        var changed = new List<SecretValueEntity>();
        if (secret.Kind == SecretKind.Value)
        {
            if (files is { Count: > 0 })
            {
                throw ApiException.Conflict(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.ValueNotAFile, secret.Name)
                );
            }

            if (value == null)
            {
                throw ApiException.BadRequest(SecretsTexts.ValueRequired);
            }

            await SetTextAsync(protector, secret, environment, value, changed, cancellationToken, force: true);
        }
        else
        {
            if (value != null)
            {
                throw ApiException.Conflict(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.FileNotAValue, secret.Name)
                );
            }

            var uploads = await ReadUploadsAsync(files, maxFileSize, cancellationToken);
            if (uploads.Count != 1)
            {
                throw ApiException.BadRequest(SecretsTexts.OneFileRequired);
            }

            SetFile(protector, secret, environment, uploads.Values.Single(), changed);
        }

        await SetExpiriesAsync(
            dbContext,
            secret,
            new Dictionary<long, DateTimeOffset?> { [environment?.Id ?? 0] = ToStored(expiresAt) },
            changed,
            cancellationToken
        );
        await AddVersionsAsync(dbContext, secret, changed, cancellationToken);
        return Find(secret, environment)!;
    }

    /// <summary>
    /// Makes a version the current value again, as a new version. A version of an override that was removed adds the
    /// override again.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="version">The version to restore.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task RestoreAsync(
        ApplicationDbContext dbContext,
        SecretEntity secret,
        SecretValueVersionEntity version,
        CancellationToken cancellationToken
    )
    {
        var value = secret.Values.FirstOrDefault(v => v.EnvironmentId == version.EnvironmentId)
            ?? Add(secret, version.Environment, version.EnvironmentId);
        value.Value = version.Value;
        value.Content = version.Content;
        value.KeyId = version.KeyId;
        value.Size = version.Size;
        value.FileName = version.FileName;
        value.ContentType = version.ContentType;
        value.ExpiresAt = version.ExpiresAt;
        value.ExpiryNotice = SecretExpiryNotice.None;

        await AddVersionsAsync(dbContext, secret, [value], cancellationToken);
    }

    /// <summary>
    /// Sets when the values expire. A value whose content didn't change keeps its version, whose expiry is changed
    /// with it; a changed value's new version gets the expiry.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="expiries">The expiry per environment id, 0 for the default value; values that aren't listed keep
    /// theirs.</param>
    /// <param name="changed">The values whose content changed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    private static async Task SetExpiriesAsync(
        ApplicationDbContext dbContext,
        SecretEntity secret,
        Dictionary<long, DateTimeOffset?> expiries,
        List<SecretValueEntity> changed,
        CancellationToken cancellationToken
    )
    {
        foreach (var value in secret.Values)
        {
            if (!expiries.TryGetValue(value.EnvironmentId ?? 0, out var expiresAt) || value.ExpiresAt == expiresAt)
            {
                continue;
            }

            value.ExpiresAt = expiresAt;
            value.ExpiryNotice = SecretExpiryNotice.None;

            if (!changed.Contains(value) && value.Id != 0)
            {
                var current = await dbContext.SecretValueVersions.FirstOrDefaultAsync(
                    v =>
                        v.SecretId == secret.Id && v.EnvironmentId == value.EnvironmentId && v.Version == value.Version,
                    cancellationToken
                );
                if (current != null)
                {
                    current.ExpiresAt = expiresAt;
                }
            }
        }
    }

    /// <summary>
    /// Adds a version for each value that was set, numbered after the newest version of its secret and environment
    /// (also of an override that was removed and added again).
    /// </summary>
    private static async Task AddVersionsAsync(
        ApplicationDbContext dbContext,
        SecretEntity secret,
        List<SecretValueEntity> changed,
        CancellationToken cancellationToken
    )
    {
        if (changed.Count == 0)
        {
            return;
        }

        // environments have positive ids, so 0 stands for the default value
        var newest =
            secret.Id == 0
                ? new Dictionary<long, int>()
                : await dbContext
                    .SecretValueVersions.Where(v => v.SecretId == secret.Id)
                    .GroupBy(v => v.EnvironmentId ?? 0)
                    .Select(g => new { g.Key, Version = g.Max(v => v.Version) })
                    .ToDictionaryAsync(x => x.Key, x => x.Version, cancellationToken);

        foreach (var value in changed)
        {
            // a new value replaces a revoked one
            SecretRevocations.Clear(value);
            value.Version = Math.Max(newest.GetValueOrDefault(value.EnvironmentId ?? 0), value.Version) + 1;
            secret.Versions.Add(
                new SecretValueVersionEntity
                {
                    Environment = value.Environment,
                    EnvironmentId = value.EnvironmentId,
                    Version = value.Version,
                    Value = value.Value,
                    Content = value.Content,
                    KeyId = value.KeyId,
                    Size = value.Size,
                    FileName = value.FileName,
                    ContentType = value.ContentType,
                    ExpiresAt = value.ExpiresAt,
                }
            );
        }
    }

    private static async Task<Dictionary<Guid, EnvironmentEntity>> LoadEnvironmentsAsync(
        ApplicationDbContext dbContext,
        List<SecretValueOverride>? overrides,
        CancellationToken cancellationToken
    )
    {
        if (overrides is not { Count: > 0 })
        {
            return [];
        }

        var uids = overrides.Select(o => o.EnvironmentUid).ToList();
        var environments = await dbContext
            .Environments.Where(e => uids.Contains(e.Uid))
            .ToDictionaryAsync(e => e.Uid, cancellationToken);

        if (environments.Count != uids.Count)
        {
            throw ApiException.BadRequest(EnvironmentsTexts.Unknown);
        }

        return environments;
    }

    private static async Task<Dictionary<string, Upload>> ReadUploadsAsync(
        IFormFileCollection? files,
        long maxFileSize,
        CancellationToken cancellationToken
    )
    {
        var uploads = new Dictionary<string, Upload>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files ?? (IEnumerable<IFormFile>)[])
        {
            if (file.Length > maxFileSize)
            {
                throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.FileTooLarge, file.FileName, maxFileSize)
                );
            }

            if (!uploads.TryAdd(file.Name, default!))
            {
                throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.DuplicateFile, file.Name)
                );
            }

            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, cancellationToken);

            // the name is only a hint from the client: keep the file name without a path
            var fileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
            uploads[file.Name] = new Upload(
                string.IsNullOrWhiteSpace(fileName) ? "file" : fileName[..Math.Min(fileName.Length, 255)],
                string.IsNullOrWhiteSpace(file.ContentType) ? DefaultContentType : file.ContentType,
                ms.ToArray()
            );
        }

        return uploads;
    }

    /// <summary>
    /// Removes the overrides of the environments that aren't wanted anymore.
    /// </summary>
    private static void RemoveOthers(
        SecretEntity secret,
        List<SecretValueOverride> wanted,
        Dictionary<Guid, EnvironmentEntity> environments
    )
    {
        var wantedIds = wanted.Select(o => environments[o.EnvironmentUid].Id).ToHashSet();
        secret.Values.RemoveAll(v => v.EnvironmentId is { } id && !wantedIds.Contains(id));
    }

    private static void SetFile(
        ISecretProtector protector,
        SecretEntity secret,
        EnvironmentEntity? environment,
        Upload file,
        List<SecretValueEntity> changed
    )
    {
        var entity = Find(secret, environment) ?? Add(secret, environment, environment?.Id);
        (entity.KeyId, entity.Content) = protector.Protect(
            file.Content,
            ProtectionPurposes.SecretFile(secret.Uid, environment?.Uid)
        );
        entity.Size = file.Content.LongLength;
        entity.FileName = file.FileName;
        entity.ContentType = file.ContentType;
        entity.Value = null;
        changed.Add(entity);
    }

    /// <summary>
    /// Adds, changes or removes (for null) a text value. An unchanged value isn't a new version, unless it's revoked
    /// and <paramref name="force"/> is set.
    /// </summary>
    private static async Task SetTextAsync(
        ISecretProtector protector,
        SecretEntity secret,
        EnvironmentEntity? environment,
        string? value,
        List<SecretValueEntity> changed,
        CancellationToken cancellationToken,
        bool force = false
    )
    {
        var existing = Find(secret, environment);
        if (value == null)
        {
            if (existing != null)
            {
                secret.Values.Remove(existing);
            }

            return;
        }

        if (
            existing != null
            && !(force && existing.RevokedAt != null)
            && await protector.UnprotectTextAsync(
                existing.KeyId,
                existing.Value,
                ProtectionPurposes.SecretValue(secret.Uid, environment?.Uid),
                cancellationToken
            ) == value
        )
        {
            return;
        }

        var entity = existing ?? Add(secret, environment, environment?.Id);
        (entity.KeyId, entity.Value) = protector.ProtectText(
            value,
            ProtectionPurposes.SecretValue(secret.Uid, environment?.Uid)
        );
        changed.Add(entity);
    }

    /// <summary>
    /// An expiry as it's stored: in UTC, to the second (SQLite keeps no finer precision), so an unchanged expiry
    /// that's sent again isn't a change.
    /// </summary>
    private static DateTimeOffset? ToStored(DateTimeOffset? expiresAt) =>
        expiresAt is { } at
            ? new DateTimeOffset(at.UtcTicks - at.UtcTicks % TimeSpan.TicksPerSecond, TimeSpan.Zero)
            : null;

    private static SecretValueEntity? Find(SecretEntity secret, EnvironmentEntity? environment) =>
        secret.Values.FirstOrDefault(v => v.EnvironmentId == environment?.Id);

    private static SecretValueEntity Add(SecretEntity secret, EnvironmentEntity? environment, long? environmentId)
    {
        var entity = new SecretValueEntity { Environment = environment, EnvironmentId = environmentId };
        secret.Values.Add(entity);
        return entity;
    }

    private sealed record Upload(string FileName, string ContentType, byte[] Content);
}
