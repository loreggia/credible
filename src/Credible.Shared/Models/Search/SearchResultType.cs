namespace Credible.Shared.Models.Search;

/// <summary>
/// What a search result is; the results are grouped by it.
/// </summary>
public enum SearchResultType
{
    Folder,
    Secret,
    Transform,
    User,
    UserGroup,
    Client,
    Role,
}
