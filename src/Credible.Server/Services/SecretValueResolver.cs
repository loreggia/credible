using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Services;

public sealed class SecretValueResolver : ISecretValueResolver
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ISecretProtector _protector;

    public SecretValueResolver(ApplicationDbContext dbContext, ISecretProtector protector)
    {
        _dbContext = dbContext;
        _protector = protector;
    }

    public async Task<EnvironmentEntity?> FindEnvironmentAsync(
        string? name,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var normalized = EnvironmentEntity.Normalize(name);
        return await _dbContext
            .Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.NormalizedName == normalized, cancellationToken)
            ?? throw ApiException.NotFound(
                string.Format(CultureInfo.CurrentCulture, EnvironmentsTexts.NamedNotFound, name)
            );
    }

    public async Task<ResolvedSecretValue> ResolveAsync(
        long secretId,
        long? environmentId,
        CancellationToken cancellationToken = default
    )
    {
        var values = await Candidates(secretId, environmentId)
            .Select(v => new
            {
                v.EnvironmentId,
                SecretUid = v.Secret.Uid,
                EnvironmentUid = v.Environment == null ? (Guid?)null : v.Environment.Uid,
                v.KeyId,
                v.Value,
                v.FileName,
                v.ContentType,
                v.Version,
                v.RevokedAt,
                v.RevokedBy,
                v.RevocationReason,
                v.ExpiresAt,
                v.Size,
            })
            .ToListAsync(cancellationToken);

        var value = Pick(values, v => v.EnvironmentId, environmentId);
        if (value == null)
        {
            return new ResolvedSecretValue(null, SecretValueSource.None);
        }

        var file =
            value.FileName != null
                ? new SecretFileInfo(value.FileName, value.ContentType ?? "application/octet-stream", value.Size ?? 0)
                : null;
        return new ResolvedSecretValue(
            await _protector.UnprotectTextAsync(
                value.KeyId,
                value.Value,
                ProtectionPurposes.SecretValue(value.SecretUid, value.EnvironmentUid),
                cancellationToken
            ),
            Source(value.EnvironmentId),
            file,
            value.Version,
            SecretRevocations.Of(value.RevokedAt, value.RevokedBy, value.RevocationReason),
            value.ExpiresAt
        );
    }

    public async Task<ResolvedSecretFile?> ResolveFileAsync(
        long secretId,
        long? environmentId,
        CancellationToken cancellationToken = default
    )
    {
        var values = await Candidates(secretId, environmentId)
            .Where(v => v.Content != null)
            .Select(v => new
            {
                v.EnvironmentId,
                SecretUid = v.Secret.Uid,
                EnvironmentUid = v.Environment == null ? (Guid?)null : v.Environment.Uid,
                v.FileName,
                v.ContentType,
                v.KeyId,
                v.Content,
                v.RevokedAt,
                v.ExpiresAt,
            })
            .ToListAsync(cancellationToken);

        var file = Pick(values, v => v.EnvironmentId, environmentId);
        return file == null
            ? null
            : new ResolvedSecretFile(
                file.FileName ?? "file",
                file.ContentType ?? "application/octet-stream",
                await _protector.UnprotectAsync(
                    file.KeyId,
                    file.Content!,
                    ProtectionPurposes.SecretFile(file.SecretUid, file.EnvironmentUid),
                    cancellationToken
                ),
                file.RevokedAt != null,
                file.ExpiresAt
            );
    }

    /// <summary>
    /// The override for the environment (if one is asked for) and the default value.
    /// </summary>
    private IQueryable<SecretValueEntity> Candidates(long secretId, long? environmentId) =>
        _dbContext.SecretValues.Where(v =>
            v.SecretId == secretId && (v.EnvironmentId == null || v.EnvironmentId == environmentId)
        );

    /// <summary>
    /// The override for the environment if there is one, else the default.
    /// </summary>
    private static T? Pick<T>(List<T> values, Func<T, long?> environmentOf, long? environmentId)
        where T : class =>
        (environmentId != null ? values.FirstOrDefault(v => environmentOf(v) == environmentId) : null)
        ?? values.FirstOrDefault(v => environmentOf(v) == null);

    private static SecretValueSource Source(long? environmentId) =>
        environmentId == null ? SecretValueSource.Default : SecretValueSource.Override;
}
