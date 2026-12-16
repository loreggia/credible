using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.CLI.Commands;

/// <summary>
/// Turns the server's flat folder list into paths like <c>Parent/Child</c>, the form <c>secret get --secret</c> uses.
/// </summary>
public sealed class FolderPaths
{
    /// <summary>
    /// Stands for a parent folder missing from the list. The server lists the parents of the folders the client can
    /// access, so this is only a fallback.
    /// </summary>
    public const string UnknownParent = "…";

    private readonly Dictionary<Guid, string> _paths = new();
    private readonly HashSet<Guid> _accessible = new();

    public FolderPaths(IReadOnlyCollection<FolderListItem> folders)
    {
        var byUid = folders.ToDictionary(f => f.Uid);

        foreach (var folder in folders)
        {
            _paths[folder.Uid] = BuildPath(folder, byUid);
            if (folder.Permission != PermissionLevel.None)
            {
                _accessible.Add(folder.Uid);
            }
        }
    }

    /// <summary>
    /// All folders with their paths, sorted by path.
    /// </summary>
    public IEnumerable<(Guid Uid, string Path)> All =>
        _paths.Select(p => (p.Key, p.Value)).OrderBy(p => p.Value, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The folders the client has a permission on, with their paths, sorted by path. The others are listed by the
    /// server only as parents of these, so their paths are known but not their contents.
    /// </summary>
    public IEnumerable<(Guid Uid, string Path)> Accessible => All.Where(f => _accessible.Contains(f.Uid));

    /// <summary>
    /// Whether the client has a permission on the folder, rather than only seeing it as a parent of one.
    /// </summary>
    /// <param name="uid">The folder.</param>
    public bool IsAccessible(Guid uid) => _accessible.Contains(uid);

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
