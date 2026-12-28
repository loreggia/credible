using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Pages.Home;

/// <summary>
/// How the home page shows a recent change: its title, what happened, and the page that shows what was changed.
/// </summary>
public static class RecentChangeLinks
{
    /// <summary>
    /// The name of what was changed, or what it is if the name isn't known.
    /// </summary>
    public static string Title(RecentChange change) => change.Name ?? KindName(change);

    /// <summary>
    /// What happened, e.g. <c>Updated secret</c>: a text for each kind of change and of what was changed, or only what was
    /// changed if there's none.
    /// </summary>
    public static string Description(RecentChange change) =>
        HomeTexts.ResourceManager.GetString($"{change.Type}{change.Kind}", CultureInfo.CurrentUICulture)
        ?? KindName(change);

    /// <summary>
    /// The page that shows what was changed, or <c>null</c> if it no longer exists or has no page.
    /// </summary>
    public static string? Href(RecentChange change)
    {
        if (!change.Exists)
        {
            return null;
        }

        return change.Kind switch
        {
            RecentChangeKind.Folder or RecentChangeKind.Permission when change.FolderUid is { } folder =>
                $"/secrets?folder={folder}",
            RecentChangeKind.Secret when change is { FolderUid: { } folder, ItemUid: { } item } => SecretHref(
                folder,
                item,
                change.SecretKind ?? SecretKind.Value
            ),
            RecentChangeKind.Transform when change is { FolderUid: { } folder, ItemUid: { } item } =>
                $"/secrets?folder={folder}&item={item}&type=Transform",
            RecentChangeKind.Environment => "/environments",
            RecentChangeKind.Client => Search("/clients", change.Name),
            RecentChangeKind.User => Search("/users", change.Name),
            RecentChangeKind.UserGroup => Search("/usergroups", change.Name),
            RecentChangeKind.Role => Search("/roles", change.Name),
            RecentChangeKind.Setting => "/settings",
            _ => null,
        };
    }

    /// <summary>
    /// The link that opens a secret in its folder on the Secrets page.
    /// </summary>
    /// <param name="folder">The secret's folder.</param>
    /// <param name="item">The secret.</param>
    /// <param name="kind">Whether it's a value or a file.</param>
    public static string SecretHref(Guid folder, Guid item, SecretKind kind) =>
        $"/secrets?folder={folder}&item={item}&type={(kind == SecretKind.File ? "File" : "Value")}";

    private static string KindName(RecentChange change) => AuditEntities.GetName(change.Table) ?? HomeTexts.Change;

    private static string? Search(string page, string? name) =>
        name == null ? page : $"{page}?search={Uri.EscapeDataString(name)}";
}
