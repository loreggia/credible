namespace Credible.Shared.Extensions;

public static class EnumerableExtensions
{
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
