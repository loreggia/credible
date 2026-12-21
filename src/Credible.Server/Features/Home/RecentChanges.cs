using System.Text.Json;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Home;

/// <summary>
/// The latest changes to what's managed in the UI, from the audit log, with the names of what was changed. Leaves out
/// the entries every sign-in and server start writes and the rows that belong to another one (versions, steps), and
/// shows a secret's value changes as changes to the secret.
/// </summary>
public static class RecentChanges
{
    public const int MaxCount = 50;

    /// <summary>
    /// The audit's user for changes without a signed-in user, e.g. registering the UI's client on startup.
    /// </summary>
    private const string SystemUser = "Unknown";

    /// <summary>
    /// How many more entries than requested are read, so that entries merged into one still fill the list.
    /// </summary>
    private const int ReadFactor = 5;

    /// <summary>
    /// How far apart the rows of one change can be in the audit.
    /// </summary>
    private static readonly TimeSpan SameSave = TimeSpan.FromSeconds(1);

    private static readonly string UpdateType = AuditType.Update.ToString("G");

    /// <summary>
    /// What each listed table holds.
    /// </summary>
    private static readonly Dictionary<string, RecentChangeKind> Tables = new()
    {
        ["Folder"] = RecentChangeKind.Folder,
        ["Secret"] = RecentChangeKind.Secret,
        ["SecretValue"] = RecentChangeKind.Secret,
        ["Transforms"] = RecentChangeKind.Transform,
        ["Environment"] = RecentChangeKind.Environment,
        ["OpenIddictApplications"] = RecentChangeKind.Client,
        ["AspNetUsers"] = RecentChangeKind.User,
        ["UserGroup"] = RecentChangeKind.UserGroup,
        ["AspNetRoles"] = RecentChangeKind.Role,
        ["Permission"] = RecentChangeKind.Permission,
        ["Setting"] = RecentChangeKind.Other,
    };

    public sealed class Handler : IRequestHandler<RecentChangesRequest, IReadOnlyList<RecentChange>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task<IReadOnlyList<RecentChange>> HandleAsync(
            RecentChangesRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Audit,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var tables = Tables.Keys.ToList();
            var rows = await _dbContext
                .Audit.Where(a => a.Table != null && tables.Contains(a.Table) && a.UserId != SystemUser)
                .OrderByDescending(a => a.Date)
                .ThenByDescending(a => a.Id)
                .Take(request.Count * ReadFactor)
                .Select(a => new
                {
                    a.Date,
                    a.Type,
                    a.UserId,
                    Table = a.Table!,
                    a.PrimaryKey,
                    a.OldValues,
                    a.NewValues,
                })
                .ToListAsync(cancellationToken);

            var parsed = rows.Select(r => new Entry(
                    r.Date,
                    r.Type,
                    r.UserId,
                    r.Table,
                    Tables[r.Table],
                    GetKey(r.PrimaryKey),
                    Values(r.NewValues, r.OldValues)
                ))
                .ToList();

            var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken);
            var names = new NameResolver(_dbContext, root);
            var entries = await names.WithKeysAsync(parsed, cancellationToken);
            await names.LoadAsync(entries, cancellationToken);
            var userNames = await GetUserNamesAsync(
                entries.Select(e => e.UserId).Distinct().ToList(),
                cancellationToken
            );

            var changes = new List<RecentChange>();
            var lastIsPart = false;
            foreach (var entry in entries)
            {
                var change = names.Resolve(entry) with { UserName = userNames.GetValueOrDefault(entry.UserId) };

                // a secret's value and a folder's permission are parts of the secret or folder
                var isPart = entry.Table is "SecretValue" or "Permission";

                // a part whose secret or folder isn't known isn't worth listing, e.g. the values deleted with their
                // secret
                if (isPart && change.Name == null)
                {
                    continue;
                }

                // a change saves several rows, e.g. a secret and its value or a folder and its creator's permission:
                // they're one change, of the secret or folder
                if (changes.Count > 0 && IsSameSave(changes[^1], change))
                {
                    if (lastIsPart && !isPart)
                    {
                        changes[^1] = change;
                        lastIsPart = false;
                    }

                    continue;
                }

                if (changes.Count == request.Count)
                {
                    break;
                }

                // setting a secret's value changes the secret
                changes.Add(entry.Table == "SecretValue" ? change with { Type = UpdateType } : change);
                lastIsPart = isPart;
            }

            return changes;
        }

        private static bool IsSameSave(RecentChange first, RecentChange second) =>
            (first.Date - second.Date).Duration() < SameSave
            && Owner(first.Kind) == Owner(second.Kind)
            && first.Kind != RecentChangeKind.Other
            && first.Name == second.Name
            && first.UserId == second.UserId;

        private static RecentChangeKind Owner(RecentChangeKind kind) =>
            kind == RecentChangeKind.Permission ? RecentChangeKind.Folder : kind;

        /// <summary>
        /// Gets the email of each user and the name of each client among <paramref name="ids" />, by their ID as the
        /// audit log stores it. IDs of users and clients that no longer exist are left out.
        /// </summary>
        private async Task<Dictionary<string, string>> GetUserNamesAsync(
            List<string> ids,
            CancellationToken cancellationToken
        )
        {
            var uids = ids.Select(id => Guid.TryParse(id, out var uid) ? uid : (Guid?)null).OfType<Guid>().ToList();
            var users = await _dbContext
                .Users.Where(u => uids.Contains(u.Uid) && u.Email != null)
                .Select(u => new { u.Uid, u.Email })
                .ToListAsync(cancellationToken);
            var clients = await _dbContext
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .Where(a => a.ClientId != null && ids.Contains(a.ClientId) && a.DisplayName != null)
                .Select(a => new { a.ClientId, a.DisplayName })
                .ToListAsync(cancellationToken);

            var names = clients.ToDictionary(c => c.ClientId!, c => c.DisplayName!);
            foreach (var user in users)
            {
                names[user.Uid.ToString()] = user.Email!;
            }

            return names;
        }

        /// <summary>
        /// Gets the row's key, the <c>Id</c> of the audit's primary key.
        /// </summary>
        private static string? GetKey(string? primaryKey)
        {
            var values = Parse(primaryKey);
            return values.TryGetValue("Id", out var id) ? AsString(id) : null;
        }

        /// <summary>
        /// The row's values after the change, and before it for the ones that didn't change or were deleted.
        /// </summary>
        private static Dictionary<string, JsonElement> Values(string? newValues, string? oldValues)
        {
            var values = Parse(oldValues);
            foreach (var (key, value) in Parse(newValues))
            {
                values[key] = value;
            }

            return values;
        }

        private static Dictionary<string, JsonElement> Parse(string? json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return [];
            }

            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }
    }

    public sealed class RequestValidator : AbstractValidator<RecentChangesRequest>
    {
        public RequestValidator()
        {
            RuleFor(r => r.Count).InclusiveBetween(1, MaxCount);
        }
    }

    private static string? AsString(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null,
        };

    private static long? AsLong(JsonElement element) => long.TryParse(AsString(element), out var value) ? value : null;

    /// <summary>
    /// An audit entry of a listed table.
    /// </summary>
    private sealed record Entry(
        DateTimeOffset Date,
        string Type,
        string UserId,
        string Table,
        RecentChangeKind Kind,
        string? Key,
        Dictionary<string, JsonElement> Values
    )
    {
        public long? Id => long.TryParse(Key, out var id) ? id : null;

        public Guid? Uid => Guid.TryParse(GetString("Uid"), out var uid) ? uid : null;

        public string? GetString(string name) => Values.TryGetValue(name, out var value) ? AsString(value) : null;

        public long? GetLong(string name) => Values.TryGetValue(name, out var value) ? AsLong(value) : null;
    }

    /// <summary>
    /// Names what the entries changed: from the rows that still exist, else from the values the audit recorded.
    /// </summary>
    private sealed class NameResolver(ApplicationDbContext dbContext, Folder? root)
    {
        private readonly Dictionary<long, Folder> _folders = root?.SelfAndDescendants()
            .Where(f => f.Uid != Guid.Empty)
            .ToDictionary(f => f.Id)
            ?? [];

        private Dictionary<long, SecretRow> _secrets = [];
        private Dictionary<long, long> _secretValues = [];
        private Dictionary<long, ItemRow> _transforms = [];
        private Dictionary<long, string> _environments = [];
        private Dictionary<string, string?> _clients = [];
        private Dictionary<long, string?> _users = [];
        private Dictionary<long, string> _userGroups = [];
        private Dictionary<long, string?> _roles = [];
        private Dictionary<long, long> _permissions = [];

        /// <summary>
        /// Gives the entries of rows that still exist their row's key. A created row has a temporary key in the audit,
        /// since the audit is written before the row is saved, so the rows are found by their UID (a client by its
        /// client ID).
        /// </summary>
        public async Task<List<Entry>> WithKeysAsync(List<Entry> entries, CancellationToken cancellationToken)
        {
            List<Guid> Uids(string table) =>
                entries.Where(e => e.Table == table).Select(e => e.Uid).OfType<Guid>().Distinct().ToList();

            var keys = new Dictionary<(string Table, Guid Uid), long>();
            void Add(string table, IEnumerable<(long Id, Guid Uid)> rows)
            {
                foreach (var row in rows)
                {
                    keys[(table, row.Uid)] = row.Id;
                }
            }

            Add("Folder", _folders.Values.Select(f => (f.Id, f.Uid)));

            var secretUids = Uids("Secret");
            Add(
                "Secret",
                (
                    await dbContext
                        .Secrets.Where(s => secretUids.Contains(s.Uid))
                        .Select(s => new { s.Id, s.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var valueUids = Uids("SecretValue");
            Add(
                "SecretValue",
                (
                    await dbContext
                        .SecretValues.Where(v => valueUids.Contains(v.Uid))
                        .Select(v => new { v.Id, v.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var transformUids = Uids("Transforms");
            Add(
                "Transforms",
                (
                    await dbContext
                        .Transforms.Where(t => transformUids.Contains(t.Uid))
                        .Select(t => new { t.Id, t.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var environmentUids = Uids("Environment");
            Add(
                "Environment",
                (
                    await dbContext
                        .Environments.Where(e => environmentUids.Contains(e.Uid))
                        .Select(e => new { e.Id, e.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var userUids = Uids("AspNetUsers");
            Add(
                "AspNetUsers",
                (
                    await dbContext
                        .Users.Where(u => userUids.Contains(u.Uid))
                        .Select(u => new { u.Id, u.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var userGroupUids = Uids("UserGroup");
            Add(
                "UserGroup",
                (
                    await dbContext
                        .UserGroups.Where(g => userGroupUids.Contains(g.Uid))
                        .Select(g => new { g.Id, g.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var roleUids = Uids("AspNetRoles");
            Add(
                "AspNetRoles",
                (
                    await dbContext
                        .Roles.Where(r => roleUids.Contains(r.Uid))
                        .Select(r => new { r.Id, r.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );
            var permissionUids = Uids("Permission");
            Add(
                "Permission",
                (
                    await dbContext
                        .Permissions.Where(p => permissionUids.Contains(p.Uid))
                        .Select(p => new { p.Id, p.Uid })
                        .ToListAsync(cancellationToken)
                ).Select(r => (r.Id, r.Uid))
            );

            var clientIds = entries
                .Where(e => e.Table == "OpenIddictApplications")
                .Select(e => e.GetString("ClientId"))
                .OfType<string>()
                .Distinct()
                .ToList();
            var clientKeys = await dbContext
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .Where(a => a.ClientId != null && clientIds.Contains(a.ClientId))
                .ToDictionaryAsync(a => a.ClientId!, a => a.Id!, cancellationToken);

            return entries
                .Select(e =>
                    e.Uid is { } uid && keys.TryGetValue((e.Table, uid), out var id) ? e with { Key = id.ToString() }
                    : e.Table == "OpenIddictApplications"
                    && e.GetString("ClientId") is { } clientId
                    && clientKeys.TryGetValue(clientId, out var clientKey)
                        ? e with
                        {
                            Key = clientKey,
                        }
                    : e
                )
                .ToList();
        }

        public async Task LoadAsync(List<Entry> entries, CancellationToken cancellationToken)
        {
            List<long> Ids(string table) =>
                entries.Where(e => e.Table == table).Select(e => e.Id).OfType<long>().Distinct().ToList();

            var secretValueIds = Ids("SecretValue");
            _secretValues = await dbContext
                .SecretValues.Where(v => secretValueIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, v => v.SecretId, cancellationToken);

            var secretIds = Ids("Secret")
                .Concat(entries.Where(e => e.Table == "SecretValue").Select(SecretIdOf).OfType<long>())
                .Distinct()
                .ToList();
            _secrets = await dbContext
                .Secrets.Where(s => secretIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => new SecretRow(s.Uid, s.Name, s.FolderId, s.Kind), cancellationToken);

            var transformIds = Ids("Transforms");
            _transforms = await dbContext
                .Transforms.Where(t => transformIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => new ItemRow(t.Uid, t.Name, t.FolderId), cancellationToken);

            var environmentIds = Ids("Environment");
            _environments = await dbContext
                .Environments.Where(e => environmentIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.Name, cancellationToken);

            var clientKeys = entries
                .Where(e => e.Table == "OpenIddictApplications" && e.Key != null)
                .Select(e => e.Key!)
                .Distinct()
                .ToList();
            _clients = await dbContext
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .Where(a => clientKeys.Contains(a.Id!))
                .ToDictionaryAsync(a => a.Id!, a => a.DisplayName, cancellationToken);

            var userIds = Ids("AspNetUsers");
            _users = await dbContext
                .Users.Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);

            var userGroupIds = Ids("UserGroup");
            _userGroups = await dbContext
                .UserGroups.Where(g => userGroupIds.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id, g => g.Name, cancellationToken);

            var roleIds = Ids("AspNetRoles");
            _roles = await dbContext
                .Roles.Where(r => roleIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);

            var permissionIds = Ids("Permission");
            _permissions = await dbContext
                .Permissions.Where(p => permissionIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.FolderId, cancellationToken);
        }

        public RecentChange Resolve(Entry entry)
        {
            var change = new RecentChange(
                entry.Date,
                entry.Type,
                entry.Kind,
                entry.Table,
                null,
                false,
                null,
                null,
                null,
                entry.UserId,
                null
            );
            var id = entry.Id;

            switch (entry.Table)
            {
                case "Folder":
                    return id is { } folderId && _folders.TryGetValue(folderId, out var folder)
                        ? change with
                        {
                            Name = folder.GetPath(),
                            Exists = true,
                            FolderUid = folder.Uid,
                        }
                        : change with
                        {
                            Name = ItemPath(entry.GetLong("ParentId"), entry.GetString("Name")),
                        };

                case "Secret":
                case "SecretValue":
                    var secretId = entry.Table == "Secret" ? id : SecretIdOf(entry);
                    if (secretId is { } sid && _secrets.TryGetValue(sid, out var secret))
                    {
                        var exists = _folders.TryGetValue(secret.FolderId, out var secretFolder);
                        return change with
                        {
                            Name = ItemPath(secret.FolderId, secret.Name),
                            Exists = exists,
                            FolderUid = secretFolder?.Uid,
                            ItemUid = exists ? secret.Uid : null,
                            SecretKind = secret.Kind,
                        };
                    }

                    // a deleted secret's name is only known from its own row
                    return entry.Table == "Secret"
                        ? change with
                        {
                            Name = ItemPath(entry.GetLong("FolderId"), entry.GetString("Name")),
                        }
                        : change;

                case "Transforms":
                    if (id is { } transformId && _transforms.TryGetValue(transformId, out var transform))
                    {
                        var exists = _folders.TryGetValue(transform.FolderId, out var transformFolder);
                        return change with
                        {
                            Name = ItemPath(transform.FolderId, transform.Name),
                            Exists = exists,
                            FolderUid = transformFolder?.Uid,
                            ItemUid = exists ? transform.Uid : null,
                        };
                    }

                    return change with
                    {
                        Name = ItemPath(entry.GetLong("FolderId"), entry.GetString("Name")),
                    };

                case "Environment":
                    return Named(change, id, _environments, entry.GetString("Name"));

                case "OpenIddictApplications":
                    return entry.Key != null && _clients.TryGetValue(entry.Key, out var client)
                        ? change with
                        {
                            Name = client ?? entry.GetString("DisplayName"),
                            Exists = true,
                        }
                        : change with
                        {
                            Name = entry.GetString("DisplayName"),
                        };

                case "AspNetUsers":
                    return Named(change, id, _users, entry.GetString("Email"));

                case "UserGroup":
                    return Named(change, id, _userGroups, entry.GetString("Name"));

                case "AspNetRoles":
                    return Named(change, id, _roles, entry.GetString("Name"));

                case "Permission":
                    var permissionFolderId =
                        id is { } permissionId && _permissions.TryGetValue(permissionId, out var permissionFolder)
                            ? permissionFolder
                            : entry.GetLong("FolderId");
                    return permissionFolderId is { } pfid && _folders.TryGetValue(pfid, out var permissionOn)
                        ? change with
                        {
                            Name = permissionOn.GetPath(),
                            Exists = true,
                            FolderUid = permissionOn.Uid,
                        }
                        : change;

                default:
                    return change with { Name = entry.GetString("Key") };
            }
        }

        /// <summary>
        /// The value's secret: from the value if it still exists, since a value created with its secret has the
        /// secret's temporary key in the audit.
        /// </summary>
        private long? SecretIdOf(Entry entry) =>
            entry.Id is { } id && _secretValues.TryGetValue(id, out var secretId)
                ? secretId
                : entry.GetLong("SecretId");

        /// <summary>
        /// The item's path in its folder, or its name alone if the folder no longer exists.
        /// </summary>
        private string? ItemPath(long? folderId, string? name)
        {
            if (name == null)
            {
                return null;
            }

            return folderId is { } fid && _folders.TryGetValue(fid, out var folder) ? folder.GetItemPath(name) : name;
        }

        private static RecentChange Named<TName>(
            RecentChange change,
            long? id,
            Dictionary<long, TName> names,
            string? recorded
        ) =>
            id is { } key && names.TryGetValue(key, out var name)
                ? change with
                {
                    Name = name?.ToString() ?? recorded,
                    Exists = true,
                }
                : change with
                {
                    Name = recorded,
                };
    }

    private sealed record SecretRow(Guid Uid, string Name, long FolderId, SecretKind Kind);

    private sealed record ItemRow(Guid Uid, string Name, long FolderId);
}
