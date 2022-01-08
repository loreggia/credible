namespace Credible.Server.UI.Extensions;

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
}
