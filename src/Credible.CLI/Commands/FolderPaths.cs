using Credible.Shared.Models.Folders;

namespace Credible.CLI.Commands;

/// <summary>
/// Turns the server's flat folder list into paths like <c>Parent/Child</c>, the form <c>secret get --secret</c> uses.
/// </summary>
public sealed class FolderPaths
{
    /// <summary>
    /// Stands for a parent folder the client can't read (permissions on a subfolder don't extend to its parents).
    /// </summary>
    public const string UnknownParent = "…";

    private readonly Dictionary<Guid, string> _paths = new();

    public FolderPaths(IReadOnlyCollection<FolderListItem> folders)
    {
        var byUid = folders.ToDictionary(f => f.Uid);

        foreach (var folder in folders)
        {
            _paths[folder.Uid] = BuildPath(folder, byUid);
        }
    }

    /// <summary>
    /// All folders with their paths, sorted by path.
    /// </summary>
    public IEnumerable<(Guid Uid, string Path)> All =>
        _paths.Select(p => (p.Key, p.Value)).OrderBy(p => p.Value, StringComparer.OrdinalIgnoreCase);

    public string GetPath(Guid uid) => _paths[uid];

    /// <summary>
    /// Finds a folder by its path, ignoring case and leading/trailing slashes.
    /// </summary>
    public Guid? Find(string path)
    {
        var normalized = path.Trim('/');
        return _paths
            .Where(p => string.Equals(p.Value, normalized, StringComparison.OrdinalIgnoreCase))
            .Select(p => (Guid?)p.Key)
            .FirstOrDefault();
    }

    private static string BuildPath(FolderListItem folder, Dictionary<Guid, FolderListItem> byUid)
    {
        var names = new List<string> { folder.Name };
        var visited = new HashSet<Guid> { folder.Uid };

        for (var parentUid = folder.ParentUid; parentUid is { } uid; )
        {
            if (!byUid.TryGetValue(uid, out var parent) || !visited.Add(uid))
            {
                names.Add(UnknownParent);
                break;
            }

            names.Add(parent.Name);
            parentUid = parent.ParentUid;
        }

        names.Reverse();
        return string.Join('/', names);
    }
}
