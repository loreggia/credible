namespace Credible.Server.UI.Utilities;

/// <summary>
/// Maps the rows a <see cref="FluentDataGrid{TGridItem}" /> asks for to the page based list requests of the API.
/// </summary>
public static class GridRequestExtensions
{
    public const int DefaultPageSize = 10;

    /// <summary>
    /// Gets the zero-based page that starts at the requested row.
    /// </summary>
    /// <param name="request">The grid's request.</param>
    public static int GetPageIndex<TGridItem>(this GridItemsProviderRequest<TGridItem> request)
    {
        return request.StartIndex / request.GetPageSize();
    }

    /// <summary>
    /// Gets the number of requested rows, or <see cref="DefaultPageSize" /> when the grid doesn't limit them.
    /// </summary>
    /// <param name="request">The grid's request.</param>
    public static int GetPageSize<TGridItem>(this GridItemsProviderRequest<TGridItem> request)
    {
        return request.Count is > 0 ? request.Count.Value : DefaultPageSize;
    }

    /// <summary>
    /// Creates a result with the rows of one page.
    /// </summary>
    /// <param name="items">The rows of the page.</param>
    /// <param name="totalCount">The number of rows on all pages.</param>
    public static GridItemsProviderResult<TGridItem> ToGridResult<TGridItem>(
        this IEnumerable<TGridItem> items,
        long totalCount
    )
    {
        return GridItemsProviderResult.From(items.ToList(), (int)totalCount);
    }

    /// <summary>
    /// Creates a result without rows, e.g. when loading failed.
    /// </summary>
    public static GridItemsProviderResult<TGridItem> EmptyGridResult<TGridItem>()
    {
        return GridItemsProviderResult.From<TGridItem>([], 0);
    }
}
