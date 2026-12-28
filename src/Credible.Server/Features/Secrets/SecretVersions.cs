using System.Globalization;
using System.Text.Json;
using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Finds the versions of a secret's values. A secret's versions are counted per environment: an environment with
/// versions of its own (from an override, also one that was removed since) uses those, any other environment the
/// default value's.
/// </summary>
internal static class SecretVersions
{
    /// <summary>
    /// Gets the environment whose versions are used for <paramref name="environment"/>.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="secretId">The secret.</param>
    /// <param name="environment">The environment, or null for the default value.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The environment's id, or null for the default value's versions.</returns>
    public static async Task<long?> SourceAsync(
        ApplicationDbContext dbContext,
        long secretId,
        EnvironmentEntity? environment,
        CancellationToken cancellationToken
    )
    {
        if (environment == null)
        {
            return null;
        }

        var hasOwn = await dbContext.SecretValueVersions.AnyAsync(
            v => v.SecretId == secretId && v.EnvironmentId == environment.Id,
            cancellationToken
        );
        return hasOwn ? environment.Id : null;
    }

    /// <summary>
    /// Finds a version of a secret's value for an environment.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="secretId">The secret.</param>
    /// <param name="secretName">The secret's name, for the error message.</param>
    /// <param name="environment">The environment, or null for the default value.</param>
    /// <param name="version">The version's number.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">Not found: there's no such version (anymore).</exception>
    public static async Task<SecretValueVersionEntity> FindAsync(
        ApplicationDbContext dbContext,
        long secretId,
        string secretName,
        EnvironmentEntity? environment,
        int version,
        CancellationToken cancellationToken
    )
    {
        var source = await SourceAsync(dbContext, secretId, environment, cancellationToken);
        return await dbContext
            .SecretValueVersions.Include(v => v.Environment)
            .FirstOrDefaultAsync(
                v => v.SecretId == secretId && v.EnvironmentId == source && v.Version == version,
                cancellationToken
            )
            ?? throw ApiException.NotFound(
                source == null
                    ? string.Format(CultureInfo.CurrentCulture, SecretsTexts.NoVersion, secretName, version)
                    : string.Format(
                        CultureInfo.CurrentCulture,
                        SecretsTexts.NoVersionFor,
                        secretName,
                        version,
                        environment!.Name
                    )
            );
    }

    /// <summary>
    /// Records in the audit log that a version was read, with its number. Reading the current value isn't recorded.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="claimsPrincipalAccessor">Gets the reader.</param>
    /// <param name="version">The version that was read.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task AuditReadAsync(
        ApplicationDbContext dbContext,
        IClaimsPrincipalAccessor claimsPrincipalAccessor,
        SecretValueVersionEntity version,
        CancellationToken cancellationToken
    )
    {
        dbContext.Audit.Add(
            new AuditEntity
            {
                Id = 0,
                Type = AuditType.Read.ToString("G"),
                Date = DateTimeOffset.UtcNow,
                UserId = claimsPrincipalAccessor.ClaimsPrincipal.GetUid()?.ToString() ?? AuditEntities.SystemUserId,
                Table = AuditModel.GetTable<SecretValueVersionEntity>(dbContext.Model),
                PrimaryKey = JsonSerializer.Serialize(
                    new Dictionary<string, object?> { [nameof(version.Id)] = version.Id }
                ),
                NewValues = JsonSerializer.Serialize(
                    new Dictionary<string, object?>
                    {
                        [nameof(version.SecretId)] = version.SecretId,
                        [nameof(version.EnvironmentId)] = version.EnvironmentId,
                        [nameof(version.Version)] = version.Version,
                    }
                ),
            }
        );
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
