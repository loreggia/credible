using Credible.Server.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Credible.Server.DataAccess;

public class EntityInterceptor : SaveChangesInterceptor
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;

    public EntityInterceptor(IClaimsPrincipalAccessor claimsPrincipalAccessor)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context == null)
        {
            return result;
        }

        var user = _claimsPrincipalAccessor.ClaimsPrincipal.Identity?.Name ?? "Unknown user";

        foreach (var entry in eventData.Context.ChangeTracker.Entries())
        {
            if (entry.Entity is IEntity entity)
            {
                if (entry.State == EntityState.Added)
                {
                    entity.Creator = user;
                    entity.Modifier = user;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entity.Modifier = user;
                }
            }
        }

        return result;
    }
}
