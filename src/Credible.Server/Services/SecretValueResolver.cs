using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Services;

public sealed class SecretValueResolver : ISecretValueResolver
{
    private readonly ApplicationDbContext _dbContext;

    public SecretValueResolver(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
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
            ?? throw ApiException.NotFound($"The environment {name} does not exist.");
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
                v.Value,
                v.FileName,
                v.ContentType,
                v.Version,
                v.RevokedAt,
                v.RevokedBy,
                v.RevocationReason,
                v.ExpiresAt,
                Size = v.Content == null ? (long?)null : v.Content.Length,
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
            value.Value,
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
                v.FileName,
                v.ContentType,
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
                file.Content!,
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
