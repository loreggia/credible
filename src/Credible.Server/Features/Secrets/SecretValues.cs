using System.Linq.Expressions;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Sets the default value and the per-environment overrides of a secret, for creating and updating it. A value
/// secret's values are text; a file secret's values are files uploaded as multipart parts (see
/// <see cref="SecretFileParts"/>), and a file that isn't uploaded again is kept.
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
            .WithMessage("Each environment can only be overridden once.");
    }

    /// <summary>
    /// Sets the values of a secret from a create or update request.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="secret">The secret, with its values loaded.</param>
    /// <param name="value">The default value of a value secret.</param>
    /// <param name="overrides">The overrides; null keeps them as they are.</param>
    /// <param name="files">The uploaded files of a file secret.</param>
    /// <param name="maxFileSize">The largest file allowed, in bytes.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">Bad request: the values don't fit the secret's kind, an environment doesn't
    /// exist, or a file is missing or too large.</exception>
    public static async Task SetAsync(
        ApplicationDbContext dbContext,
        SecretEntity secret,
        string? value,
        IEnumerable<SecretValueOverride>? overrides,
        IFormFileCollection? files,
        long maxFileSize,
        CancellationToken cancellationToken
    )
    {
        var wanted = overrides?.ToList();
        var environments = await LoadEnvironmentsAsync(dbContext, wanted, cancellationToken);

        if (secret.Kind == SecretKind.Value)
        {
            if (files is { Count: > 0 })
            {
                throw ApiException.BadRequest("Only file secrets take files.");
            }

            if (wanted?.Any(o => o.Value == null) == true)
            {
                throw ApiException.BadRequest("An override needs a value; remove it instead.");
            }

            SetText(secret, null, value);
            if (wanted != null)
            {
                RemoveOthers(secret, wanted, environments);
                foreach (var o in wanted)
                {
                    SetText(secret, environments[o.EnvironmentUid], o.Value);
                }
            }

            return;
        }

        if (value != null || wanted?.Any(o => o.Value != null) == true)
        {
            throw ApiException.BadRequest("The values of a file secret are files; upload them instead.");
        }

        var uploads = await ReadUploadsAsync(files, maxFileSize, cancellationToken);
        var known = (wanted ?? []).Select(o => SecretFileParts.ForEnvironment(o.EnvironmentUid)).ToHashSet();
        if (uploads.Keys.FirstOrDefault(k => k != SecretFileParts.Default && !known.Contains(k)) is { } unknown)
        {
            throw ApiException.BadRequest(
                $"The file '{uploads[unknown].FileName}' isn't for an override of the secret."
            );
        }

        if (uploads.TryGetValue(SecretFileParts.Default, out var defaultFile))
        {
            SetFile(secret, null, defaultFile);
        }

        if (wanted != null)
        {
            RemoveOthers(secret, wanted, environments);
            foreach (var o in wanted)
            {
                var environment = environments[o.EnvironmentUid];
                if (uploads.TryGetValue(SecretFileParts.ForEnvironment(o.EnvironmentUid), out var file))
                {
                    SetFile(secret, environment, file);
                }
                else if (secret.Values.All(v => v.EnvironmentId != environment.Id))
                {
                    throw ApiException.BadRequest($"The override for {environment.Name} needs a file.");
                }
            }
        }

        if (secret.Values.Count == 0)
        {
            throw ApiException.BadRequest("A file secret needs a file.");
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
            throw ApiException.BadRequest("Unknown environment.");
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
                    $"The file '{file.FileName}' is larger than the maximum of {maxFileSize} bytes."
                );
            }

            if (!uploads.TryAdd(file.Name, default!))
            {
                throw ApiException.BadRequest($"More than one file was uploaded for '{file.Name}'.");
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

    private static void SetFile(SecretEntity secret, EnvironmentEntity? environment, Upload file)
    {
        var entity = Find(secret, environment) ?? Add(secret, environment);
        entity.Content = file.Content;
        entity.FileName = file.FileName;
        entity.ContentType = file.ContentType;
        entity.Value = null;
    }

    /// <summary>
    /// Adds, changes or removes (for null) a text value.
    /// </summary>
    private static void SetText(SecretEntity secret, EnvironmentEntity? environment, string? value)
    {
        var existing = Find(secret, environment);
        if (value == null)
        {
            if (existing != null)
            {
                secret.Values.Remove(existing);
            }
        }
        else if (existing == null)
        {
            Add(secret, environment).Value = value;
        }
        else if (existing.Value != value)
        {
            existing.Value = value;
        }
    }

    private static SecretValueEntity? Find(SecretEntity secret, EnvironmentEntity? environment) =>
        secret.Values.FirstOrDefault(v => v.EnvironmentId == environment?.Id);

    private static SecretValueEntity Add(SecretEntity secret, EnvironmentEntity? environment)
    {
        var entity = new SecretValueEntity { Environment = environment, EnvironmentId = environment?.Id };
        secret.Values.Add(entity);
        return entity;
    }

    private sealed record Upload(string FileName, string ContentType, byte[] Content);
}
