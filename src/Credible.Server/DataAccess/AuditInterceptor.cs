using System.Text.Json;
using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Credible.Server.DataAccess;

public class AuditInterceptor : SaveChangesInterceptor
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;

    public AuditInterceptor(IClaimsPrincipalAccessor claimsPrincipalAccessor)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } dbContext)
        {
            return result;
        }

        var userId = _claimsPrincipalAccessor.ClaimsPrincipal.GetUid();
        var entries = dbContext
            .ChangeTracker
            .Entries()
            .Where(e => e.Entity is not AuditEntity && e.State is not (EntityState.Detached or EntityState.Unchanged))
            .ToList();

        foreach (var entry in entries)
        {
            var tableName = entry.Metadata.GetTableName();
            var type = entry.State switch
            {
                EntityState.Added => AuditType.Create,
                EntityState.Deleted => AuditType.Delete,
                EntityState.Modified => AuditType.Update,
                _ => AuditType.None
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

                if (property.OriginalValue != property.CurrentValue)
                {
                    affectedColumns.Add(propertyName);

                    if (type == AuditType.Create)
                    {
                        newValues[propertyName] = property.CurrentValue;
                    }
                    else if (type == AuditType.Delete)
                    {
                        oldValues[propertyName] = property.OriginalValue;
                    }
                    else if (type == AuditType.Update)
                    {
                        oldValues[propertyName] = property.OriginalValue;
                        newValues[propertyName] = property.CurrentValue;
                    }
                }
            }

            var auditEntity = new AuditEntity
            {
                Id = 0,
                Type = type.ToString("G"),
                Date = DateTimeOffset.UtcNow,
                UserId = userId?.ToString() ?? "Unknown",
                Table = tableName,
                PrimaryKey = keyValues.Count > 0 ? JsonSerializer.Serialize(keyValues) : null,
                AffectedColumns = affectedColumns.Count > 0 ? JsonSerializer.Serialize(affectedColumns) : null,
                OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
            };
            await dbContext.AddAsync(auditEntity, cancellationToken);
        }

        return result;
    }
}
