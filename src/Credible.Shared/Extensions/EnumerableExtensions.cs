namespace Credible.Shared.Extensions;

public static class EnumerableExtensions
{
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

        return false;
    }

    public static async Task<IEnumerable<T>> WhereAsync<T>(this IEnumerable<T> source, Func<T, Task<bool>> predicate, CancellationToken cancellationToken = default)
    {
        var result = new List<T>();

        foreach (var item in source)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (await predicate(item))
            {
                result.Add(item);
            }
        }

        return result;
    }
}
