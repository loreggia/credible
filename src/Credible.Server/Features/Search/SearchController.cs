using Credible.Server.Infrastructure;
using Credible.Shared.Models.Search;

namespace Credible.Server.Features.Search;

public class SearchController : ApiController
{
    /// <summary>
    /// Searches the folders, secrets and transforms the caller may read, and the users, user groups, clients and
    /// roles of the areas they may read, e.g. <c>?q=db is:expiring env:production</c>. An invalid query is a 400
    /// with the reason.
    /// </summary>
    [HttpGet]
    public Task<SearchResponse> SearchAsync(
        [FromQuery] SearchRequest request,
        [FromServices] GlobalSearch.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return handler.HandleAsync(request, cancellationToken);
    }
}
