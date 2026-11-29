using System.Net;
using System.Web;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Tests.Pages.Search;

/// <summary>
/// Answers the search and the environment list; a query with <c>broken</c> is refused like an invalid one.
/// </summary>
internal sealed class SearchHandler : HttpMessageHandler
{
    public static readonly SearchResponse Response = new([
        new SearchResultGroup(
            SearchResultType.Folder,
            1,
            [new SearchResult(SearchResultType.Folder, "f", "Db", "Apps/Db", "/secrets?folder=f")]
        ),
        new SearchResultGroup(
            SearchResultType.Secret,
            3,
            [
                new SearchResult(SearchResultType.Secret, "a", "Password", "Apps/Password", "/secrets?item=a")
                {
                    Kind = SecretKind.Value,
                    Expiry = new SecretExpiry(DateTimeOffset.UtcNow.AddDays(5.5), false, true),
                },
                new SearchResult(SearchResultType.Secret, "b", "Cert", "Apps/Cert", "/secrets?item=b")
                {
                    Kind = SecretKind.File,
                    IsRevoked = true,
                },
            ]
        ),
    ]);

    /// <summary>
    /// The <c>q</c> of each search, unescaped.
    /// </summary>
    public List<string> Queries { get; } = [];

    /// <summary>
    /// The <c>take</c> of each search.
    /// </summary>
    public List<string> Takes { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var uri = request.RequestUri!;
        if (uri.AbsolutePath == "/api/v1/Environments")
        {
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(
                        new ListResponse<EnvironmentListItem>(
                            1,
                            [new EnvironmentListItem(Guid.NewGuid(), "production", null, 1)]
                        )
                    ),
                }
            );
        }

        var query = HttpUtility.ParseQueryString(uri.Query);
        var q = query["q"] ?? "";
        Queries.Add(q);
        Takes.Add(query["take"] ?? "");

        return Task.FromResult(
            q.Contains("broken")
                ? new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = JsonContent.Create(new ErrorResponse("The server refused it.")),
                }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Response) }
        );
    }
}
