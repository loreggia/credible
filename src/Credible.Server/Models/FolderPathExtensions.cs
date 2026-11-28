namespace Credible.Server.Models;

/// <summary>
/// Paths of folders in the cached folder tree, e.g. <c>Apps/Web</c>. The names are compared ignoring case.
/// </summary>
public static class FolderPathExtensions
{
    /// <summary>
    /// Gets the folder's path: the names from the top folder down to it, separated by <c>/</c>. The tree's root has
    /// an empty path.
    /// </summary>
    /// <param name="folder">The folder.</param>
    public static string GetPath(this Folder folder)
    {
        var names = new List<string>();
        for (var current = folder; current != null && current.Uid != Guid.Empty; current = current.Parent)
        {
            names.Add(current.Name);
        }

        names.Reverse();
        return string.Join('/', names);
    }

    /// <summary>
    /// Gets the path of an item in the folder: the folder's path and the item's name.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="name">The item's name.</param>
    public static string GetItemPath(this Folder folder, string name)
    {
        var path = folder.GetPath();
        return path.Length == 0 ? name : $"{path}/{name}";
    }

    /// <summary>
    /// Finds a folder below <paramref name="root"/> by the names of the folders on its path.
    /// </summary>
    /// <param name="root">The folder the path starts at, usually the tree's root.</param>
    /// <param name="names">The folder names, from the top.</param>
    /// <returns>The folder, or null if one of the names isn't found.</returns>
    public static Folder? FindByPath(this Folder root, IEnumerable<string> names)
    {
        var folder = root;
        foreach (var name in names)
        {
            folder = folder.Children.FirstOrDefault(f =>
                string.Equals(f.Name, name, StringComparison.InvariantCultureIgnoreCase)
            );
            if (folder == null)
            {
                return null;
            }
        }

        return folder;
    }

    /// <summary>
    /// Gets the folder and all folders below it.
    /// </summary>
    /// <param name="folder">The folder.</param>
    public static IEnumerable<Folder> SelfAndDescendants(this Folder folder)
    {
        yield return folder;
        foreach (var descendant in folder.Children.SelectMany(SelfAndDescendants))
        {
            yield return descendant;
        }
    }
}
