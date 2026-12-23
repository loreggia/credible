using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Models;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Features.Audit;

/// <summary>
/// The name of what an audit entry changed.
/// </summary>
/// <param name="Name">
/// The name, e.g. a secret's path or a client's name; for a permission, its folder's path. <c>null</c> if it isn't known.
/// </param>
/// <param name="Exists">Whether it still exists, so it can be opened.</param>
/// <param name="FolderUid">The folder of a folder, secret, transform or permission that still exists.</param>
/// <param name="ItemUid">The secret or transform that still exists.</param>
/// <param name="SecretKind">Whether the secret holds text or files.</param>
/// <param name="Detail">
/// Which part of it was changed: the environment of a secret's value, or whom a permission is granted to.
/// </param>
internal sealed record AuditEntryName(
    string? Name,
    bool Exists = false,
    Guid? FolderUid = null,
    Guid? ItemUid = null,
    SecretKind? SecretKind = null,
    string? Detail = null
);

/// <summary>
/// Names what the entries changed and refer to: from the rows that still exist, else from the values the audit
/// recorded.
/// </summary>
internal sealed class AuditNameResolver(ApplicationDbContext dbContext, Folder? root)
{
    public const string Separator = " · ";

    private readonly Dictionary<AuditReference, Folder> _folders = root?.SelfAndDescendants()
        .Where(f => f.Uid != Guid.Empty)
        .ToDictionary(f => AuditReference.To<FolderEntity>(f.Id))
        ?? [];

    private readonly Dictionary<AuditReference, AuditRow> _rows = [];
    private readonly Dictionary<Guid, string> _grantees = [];

    /// <summary>
    /// Loads the rows the entries changed and refer to, and gives the created ones that still exist their real key.
    /// </summary>
    public async Task LoadAsync(IReadOnlyCollection<AuditEntry> entries, CancellationToken cancellationToken)
    {
        await FindKeysAsync(entries, cancellationToken);

        // a loaded row can refer to others, e.g. a secret's value to its secret
        var seen = _rows.Keys.ToHashSet();
        var wanted = entries
            .SelectMany(e => e.GetReferences())
            .Concat(entries.Select(e => e.Reference).OfType<AuditReference>())
            .Concat(_rows.Values.SelectMany(References))
            .ToList();
        while (wanted.Count > 0)
        {
            var loaded = new List<AuditRow>();
            foreach (var group in wanted.Where(seen.Add).GroupBy(r => r.Entity).ToList())
            {
                if (AuditRowSource.All.TryGetValue(group.Key, out var source))
                {
                    var keys = group.Select(r => r.Key).ToList();
                    loaded.AddRange(await source.FindByKeyAsync(dbContext, keys, cancellationToken));
                }
            }

            Add(loaded);
            wanted = loaded.SelectMany(References).ToList();
        }

        await LoadGranteesAsync(entries, cancellationToken);
    }

    /// <summary>
    /// Names what an entry changed.
    /// </summary>
    public AuditEntryName Resolve(AuditEntry entry)
    {
        if (entry.Reference is { } reference && Find(reference) is { } name)
        {
            // a row can lose its name, e.g. a client
            return name.Name == null ? name with { Name = Recorded(entry).Name } : name;
        }

        return Recorded(entry);
    }

    /// <summary>
    /// Gets the name of a row an entry refers to, or <c>null</c> if it no longer exists.
    /// </summary>
    public string? GetName(AuditReference reference) => Find(reference)?.Name;

    /// <summary>
    /// Gets the name of the user, group or client with a UID, or <c>null</c> if it no longer exists.
    /// </summary>
    public string? GetGrantee(Guid uid) => _grantees.GetValueOrDefault(uid);

    /// <summary>
    /// Gets the row an entry's row belongs to, if it's one of <paramref name="entity"/>: a row created together with
    /// its owner has the owner's temporary key in the audit.
    /// </summary>
    public AuditReference? GetOwner(AuditEntry entry, Type entity) =>
        entry.Reference is { } reference
        && _rows.TryGetValue(reference, out var row)
        && row.Owner is { } owner
        && owner.Entity == entity
            ? owner
            : null;

    private static IEnumerable<AuditReference> References(AuditRow row) =>
        new[] { row.Owner, row.Environment }.OfType<AuditReference>();

    private void Add(IEnumerable<AuditRow> rows)
    {
        foreach (var row in rows)
        {
            _rows[row.Reference] = row;
        }
    }

    /// <summary>
    /// Finds the created rows, which have a temporary key in the audit, by their UID.
    /// </summary>
    private async Task FindKeysAsync(IReadOnlyCollection<AuditEntry> entries, CancellationToken cancellationToken)
    {
        var groups = entries
            .Where(e => e is { Key: null, Uid: not null, EntityType: not null })
            .GroupBy(e => e.EntityType!.ClrType);
        foreach (var group in groups)
        {
            Dictionary<Guid, AuditReference> found;
            if (group.Key == typeof(FolderEntity))
            {
                found = _folders.ToDictionary(f => f.Value.Uid, f => f.Key);
            }
            else if (AuditRowSource.All.TryGetValue(group.Key, out var source))
            {
                var uids = group.Select(e => e.Uid!.Value).Distinct().ToList();
                var rows = await source.FindByUidAsync(dbContext, uids, cancellationToken);
                Add(rows);
                found = rows.ToDictionary(r => r.Uid!.Value, r => r.Reference);
            }
            else
            {
                continue;
            }

            foreach (var entry in group)
            {
                entry.Key = found.TryGetValue(entry.Uid!.Value, out var reference) ? reference.Key : null;
            }
        }
    }

    private async Task LoadGranteesAsync(IReadOnlyCollection<AuditEntry> entries, CancellationToken cancellationToken)
    {
        var uids = _rows
            .Values.Select(r => r.Grantee)
            .Concat(entries.Where(e => e.Is<PermissionEntity>()).Select(RecordedGrantee))
            .OfType<Guid>()
            .Distinct()
            .ToList();
        if (uids.Count == 0)
        {
            return;
        }

        var groups = await AuditRowSource
            .All[typeof(UserGroupEntity)]
            .FindByUidAsync(dbContext, uids, cancellationToken);
        foreach (var group in groups.Where(g => g.Name != null))
        {
            _grantees[group.Uid!.Value] = group.Name!;
        }

        // a user's ID in the audit is its UID, a client's its client ID
        var names = await AuditUserNames.GetNamesAsync(
            dbContext,
            uids.Select(u => u.ToString()).ToList(),
            cancellationToken
        );
        foreach (var (id, name) in names)
        {
            _grantees[Guid.Parse(id)] = name;
        }
    }

    private static Guid? RecordedGrantee(AuditEntry entry) =>
        entry.Is<PermissionEntity>() && Guid.TryParse(entry.GetString(nameof(PermissionEntity.ObjectUid)), out var uid)
            ? uid
            : null;

    /// <summary>
    /// Names a row that still exists; <c>null</c> if it doesn't.
    /// </summary>
    private AuditEntryName? Find(AuditReference reference)
    {
        if (_folders.TryGetValue(reference, out var folder))
        {
            return new AuditEntryName(folder.GetPath(), true, folder.Uid);
        }

        return _rows.TryGetValue(reference, out var row) ? Describe(row, exists: true) : null;
    }

    /// <summary>
    /// Names a row from the values the audit recorded.
    /// </summary>
    private AuditEntryName Recorded(AuditEntry entry)
    {
        var (nameProperty, owner) =
            entry.Is<FolderEntity>() ? (nameof(FolderEntity.Name), typeof(FolderEntity))
            : entry.EntityType != null && AuditRowSource.All.TryGetValue(entry.EntityType.ClrType, out var source)
                ? (source.NameProperty, source.Owner)
            : (null, null);
        return Describe(
            new AuditRow(default, nameProperty == null ? null : entry.GetString(nameProperty))
            {
                Owner = owner == null ? null : entry.GetReference(owner),
                Environment = entry.Is<ISecretValueData>() ? entry.GetReference(typeof(EnvironmentEntity)) : null,
                Grantee = RecordedGrantee(entry),
            },
            exists: false
        );
    }

    private AuditEntryName Describe(AuditRow row, bool exists)
    {
        var owner = row.Owner is { } reference ? Find(reference) : null;
        if (row.Name == null)
        {
            // it goes by its owner's name, e.g. a secret's value
            return (owner ?? new AuditEntryName(null, exists && row.Owner == null)) with
            {
                Detail =
                    row.Environment is { } environment ? GetName(environment)
                    : row.Grantee is { } grantee ? GetGrantee(grantee)
                    : null,
            };
        }

        if (row.Owner?.Entity == typeof(FolderEntity))
        {
            var folder = _folders.GetValueOrDefault(row.Owner.Value);
            exists = exists && folder != null;
            return new AuditEntryName(
                folder?.GetItemPath(row.Name) ?? row.Name,
                exists,
                exists ? folder!.Uid : null,
                exists ? row.Uid : null,
                row.SecretKind
            );
        }

        return new AuditEntryName(
            owner?.Name == null ? row.Name : string.Concat(owner.Name, Separator, row.Name),
            exists
        );
    }
}
