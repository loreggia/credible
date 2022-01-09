using Credible.Server.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.DataAccess;

public static class QueryableExtensions
{
    public static async Task<T?> FindByIdAsync<T>(this IQueryable<T> source, Guid id, CancellationToken cancellationToken = default)
        where T : IIdentifiable
    {
        return await source.FirstOrDefaultAsync(x => x.Uid == id, cancellationToken);
    }

    public static IQueryable<T> Paged<T>(this IQueryable<T> source, int? pageIndex = null, int? pageSize = null)
    {
        if (pageIndex != null && pageSize != null)
        {
            source = source.Skip(pageIndex.Value * pageSize.Value).Take(pageSize.Value);
        }

        return source;
    }
}
