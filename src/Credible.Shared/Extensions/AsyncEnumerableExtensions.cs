namespace Credible.Shared.Extensions;

public static class AsyncEnumerableExtensions
{
    public static async Task<List<T>> ToListAsync<T>(this IAsyncEnumerable<T> source)
    {
        var list = new List<T>();

        await foreach (var element in source)
        {
            list.Add(element);
        }

        return list;
    }
}
