namespace Credible.Server.DataAccess;

public static class QueryableExtensions
{
    public static IQueryable<T> Paged<T>(this IQueryable<T> source, int? offset = null, int? count = null)
    {
        if (offset != null)
        {
            source = source.Skip(offset.Value);
        }

        if (count != null)
        {
            source = source.Take(count.Value);
        }

        return source;
    }
}
