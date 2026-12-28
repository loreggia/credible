using Credible.Shared.Models;

namespace Credible.Shared.Extensions;

public static class EnumerableExtensions
{
    public static IEnumerable<T> Filtered<T>(
        this IEnumerable<T> source,
        IListRequest request,
        Func<string, Func<T, bool>> filter,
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

    public static IEnumerable<T> Paged<T>(this IEnumerable<T> source, IListRequest request)
    {
        return source.Paged(request.PageIndex, request.PageSize);
    }

    public static IEnumerable<T> Paged<T>(this IEnumerable<T> source, int? pageIndex = null, int? pageSize = null)
    {
        if (pageIndex != null && pageSize != null)
        {
            source = source.Skip(pageIndex.Value * pageSize.Value).Take(pageSize.Value);
        }

        return source;
    }

    public static async Task<List<TResult>> SelectAsync<TSource, TResult>(
        this IEnumerable<TSource> source,
        Func<TSource, Task<TResult>> selector
    )
    {
        var result = new List<TResult>();

        foreach (var item in source)
        {
            var resultItem = await selector(item);
            result.Add(resultItem);
        }

        return result;
    }

    public static bool TryFindIndex<T>(this IEnumerable<T> source, Func<T, bool> predicate, out int index)
    {
        index = 0;

        foreach (var item in source)
        {
            if (predicate(item))
            {
                return true;
            }
            index++;
        }

        index = -1;
        return false;
    }

    public static async Task<IEnumerable<T>> WhereAsync<T>(
        this IEnumerable<T> source,
        Func<T, Task<bool>> predicate,
        CancellationToken cancellationToken = default
    )
    {
        return await WhereAsync(source, async (item, _) => await predicate(item), cancellationToken);
    }

    public static async Task<IEnumerable<T>> WhereAsync<T>(
        this IEnumerable<T> source,
        Func<T, CancellationToken, Task<bool>> predicate,
        CancellationToken cancellationToken = default
    )
    {
        var result = new List<T>();

        foreach (var item in source)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (await predicate(item, cancellationToken))
            {
                result.Add(item);
            }
        }

        return result;
    }
}
