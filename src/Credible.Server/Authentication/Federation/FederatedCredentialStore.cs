using System.Text.Json;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Authentication.Federation;

/// <summary>
/// The federated credentials the token endpoint checks, and the record of their use.
/// </summary>
public interface IFederatedCredentialStore
{
    /// <summary>
    /// Finds a client's credentials for an issuer.
    /// </summary>
    /// <param name="applicationId">The ID of the client's OpenIddict application.</param>
    /// <param name="issuer">The issuer.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<FederatedCredentialEntity>> FindAsync(
        string applicationId,
        string issuer,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Records that a pipeline authenticated with a credential: its last use and an audit entry.
    /// </summary>
    /// <param name="credential">The credential.</param>
    /// <param name="clientId">The client ID, the audit entry's user.</param>
    /// <param name="subject">The id token's subject.</param>
    /// <param name="usedAt">When it was used.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task RecordUseAsync(
        FederatedCredentialEntity credential,
        string clientId,
        string? subject,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken
    );
}

/// <inheritdoc />
public sealed class FederatedCredentialStore : IFederatedCredentialStore
{
    private readonly ApplicationDbContext _dbContext;

    public FederatedCredentialStore(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<FederatedCredentialEntity>> FindAsync(
        string applicationId,
        string issuer,
        CancellationToken cancellationToken
    )
    {
        return await _dbContext
            .FederatedCredentials.AsNoTracking()
            .Where(c => c.ApplicationId == applicationId && c.Issuer == issuer)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task RecordUseAsync(
        FederatedCredentialEntity credential,
        string clientId,
        string? subject,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken
    )
    {
        // not through the change tracker: the audit interceptor would record it as a change by an unknown user
        await _dbContext
            .FederatedCredentials.Where(c => c.Id == credential.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastUsedAt, usedAt), cancellationToken);

        _dbContext.Audit.Add(
            new AuditEntity
            {
                Id = 0,
                Type = AuditType.Login.ToString("G"),
                Date = usedAt,
                UserId = clientId,
                Table = AuditModel.GetTable<FederatedCredentialEntity>(_dbContext.Model),
                PrimaryKey = JsonSerializer.Serialize(
                    new Dictionary<string, object?> { [nameof(credential.Id)] = credential.Id }
                ),
                NewValues = JsonSerializer.Serialize(
                    new Dictionary<string, object?>
                    {
                        [nameof(credential.Name)] = credential.Name,
                        [nameof(credential.Issuer)] = credential.Issuer,
                        [nameof(credential.Subject)] = subject,
                    }
                ),
            }
        );
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
