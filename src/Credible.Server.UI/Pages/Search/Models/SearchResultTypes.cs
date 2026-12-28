using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Pages.Search.Models;

/// <summary>
/// How the types of search results are shown.
/// </summary>
public static class SearchResultTypes
{
    /// <summary>
    /// The heading of a group of results, e.g. "Secrets".
    /// </summary>
    /// <param name="type">The type of the results.</param>
    public static string Title(SearchResultType type) =>
        type switch
        {
            SearchResultType.Folder => SearchTexts.Folders,
            SearchResultType.Secret => SearchTexts.Secrets,
            SearchResultType.Transform => SearchTexts.Transforms,
            SearchResultType.User => CommonTexts.Users,
            SearchResultType.UserGroup => CommonTexts.UserGroups,
            SearchResultType.Client => SearchTexts.Clients,
            SearchResultType.Role => CommonTexts.Roles,
            _ => type.ToString(),
        };

    /// <summary>
    /// What a result is, e.g. "Secret".
    /// </summary>
    /// <param name="type">The type of the result.</param>
    public static string Name(SearchResultType type) =>
        type switch
        {
            SearchResultType.Folder => SearchTexts.Folder,
            SearchResultType.Secret => SearchTexts.Secret,
            SearchResultType.Transform => SearchTexts.Transform,
            SearchResultType.User => SearchTexts.User,
            SearchResultType.UserGroup => SearchTexts.UserGroup,
            SearchResultType.Client => SearchTexts.Client,
            SearchResultType.Role => SearchTexts.Role,
            _ => type.ToString(),
        };

    /// <summary>
    /// The icon of a result.
    /// </summary>
    /// <param name="result">The result.</param>
    public static Icon Icon(SearchResult result) =>
        result.Type switch
        {
            SearchResultType.Folder => new Icons.Regular.Size16.Folder(),
            SearchResultType.Secret when result.Kind == SecretKind.File => new Icons.Regular.Size16.Document(),
            SearchResultType.Secret => new Icons.Regular.Size16.Key(),
            SearchResultType.Transform => new Icons.Regular.Size16.ArrowSwap(),
            SearchResultType.User => new Icons.Regular.Size16.Person(),
            SearchResultType.UserGroup => new Icons.Regular.Size16.People(),
            SearchResultType.Client => new Icons.Regular.Size16.Apps(),
            _ => new Icons.Regular.Size16.Shield(),
        };
}
