using System.Text.Json;
using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.DataAccess;

public class AuditInterceptor : SaveChangesInterceptor
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;

    public AuditInterceptor(IClaimsPrincipalAccessor claimsPrincipalAccessor)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context != null)
        {
            var entities = CreateAuditEntities(eventData.Context);
            eventData.Context.AddRange(entities);
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context != null)
        {
            var entities = CreateAuditEntities(eventData.Context);
            await eventData.Context.AddRangeAsync(entities, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private IEnumerable<AuditEntity> CreateAuditEntities(DbContext dbContext)
    {
        var userId = _claimsPrincipalAccessor.ClaimsPrincipal.GetUid();
        var entries = dbContext
            .ChangeTracker.Entries()
            .Where(e =>
                e.Entity is not AuditEntity
                && e.State is not (EntityState.Detached or EntityState.Unchanged)
                && !Attribute.IsDefined(e.Entity.GetType(), typeof(ExcludeFromAuditAttribute))
                // a used client assertion is recorded on every client login, only to refuse replays
                && e.Entity
                    is not OpenIddictEntityFrameworkCoreToken { Type: ClientKeyAuthentication.UsedAssertionTokenType }
            )
            .ToList();

        foreach (var entry in entries)
        {
            var tableName = entry.Metadata.GetTableName();
            var type = entry.State switch
            {
                EntityState.Added => AuditType.Create,
                EntityState.Deleted => AuditType.Delete,
                EntityState.Modified => AuditType.Update,
                _ => AuditType.None,
            };

            var keyValues = new Dictionary<string, object?>();
            var affectedColumns = new List<string>();
            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();
            foreach (var property in entry.Properties)
            {
                var propertyName = property.Metadata.Name;
                if (property.Metadata.IsPrimaryKey())
                {
                    keyValues[propertyName] = property.CurrentValue;
                    continue;
                }

                // created and deleted rows are recorded with all their values (e.g. the environment of a secret
                // value), changed rows with the values that changed
                if (
                    type is AuditType.Create or AuditType.Delete
                    || !Equals(property.OriginalValue, property.CurrentValue)
                )
                {
                    var isRedacted = AuditRedaction.IsRedacted(property.Metadata);
                    object? Value(object? value) => isRedacted && value != null ? AuditRedaction.RedactedValue : value;

                    if (type == AuditType.Create)
                    {
                        newValues[propertyName] = Value(property.CurrentValue);
                    }
                    else if (type == AuditType.Delete)
                    {
                        oldValues[propertyName] = Value(property.OriginalValue);
                    }
                    else if (type == AuditType.Update)
                    {
                        affectedColumns.Add(propertyName);
                        oldValues[propertyName] = Value(property.OriginalValue);
                        newValues[propertyName] = Value(property.CurrentValue);
                    }
                }
            }

            var auditEntity = new AuditEntity
            {
                Id = 0,
                Type = type.ToString("G"),
                Date = DateTimeOffset.UtcNow,
                UserId = userId?.ToString() ?? AuditEntities.SystemUserId,
                Table = tableName,
                PrimaryKey = keyValues.Count > 0 ? JsonSerializer.Serialize(keyValues) : null,
                AffectedColumns = affectedColumns.Count > 0 ? JsonSerializer.Serialize(affectedColumns) : null,
                OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
            };
            yield return auditEntity;
        }
    }
}
