using System.Linq.Expressions;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.DataAccess;

public static class QueryableExtensions
{
    public static IQueryable<T> Filtered<T>(
        this IQueryable<T> source,
        IListRequest request,
        Func<string, Expression<Func<T, bool>>> filter,
        bool toLower = true
    )
    {
        if (!string.IsNullOrEmpty(request.Filter))
        {
            var filterValue = toLower ? request.Filter.ToLowerInvariant() : request.Filter;
            return source.Where(filter(filterValue));
        }

        return source;
    }

    public static async Task<T?> FindByUidAsync<T>(
        this IQueryable<T> source,
        Guid id,
        CancellationToken cancellationToken = default
    )
        where T : IIdentifiable
    {
        return await source.SingleOrDefaultAsync(x => x.Uid == id, cancellationToken);
    }

    public static IQueryable<T> Paged<T>(this IQueryable<T> source, IListRequest request)
    {
        return source.Paged(request.PageIndex, request.PageSize);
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
