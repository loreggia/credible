using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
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
        var values = await _dbContext
            .SecretValues.Where(v =>
                v.SecretId == secretId && (v.EnvironmentId == null || v.EnvironmentId == environmentId)
            )
            .Select(v => new { v.EnvironmentId, v.Value })
            .ToListAsync(cancellationToken);

        if (environmentId != null && values.FirstOrDefault(v => v.EnvironmentId == environmentId) is { } overridden)
        {
            return new ResolvedSecretValue(overridden.Value, SecretValueSource.Override);
        }

        return values.FirstOrDefault(v => v.EnvironmentId == null) is { } defaultValue
            ? new ResolvedSecretValue(defaultValue.Value, SecretValueSource.Default)
            : new ResolvedSecretValue(null, SecretValueSource.None);
    }
}
