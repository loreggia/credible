using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Audit;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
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
    /// How many more entries than requested are read, so that entries merged into one still fill the list.
    /// </summary>
    private const int ReadFactor = 5;

    /// <summary>
    /// How far apart the rows of one change can be in the audit.
    /// </summary>
    private static readonly TimeSpan SameSave = TimeSpan.FromSeconds(1);

    /// <summary>
    /// What the rows of each listed entity are.
    /// </summary>
    internal static readonly IReadOnlyDictionary<Type, RecentChangeKind> Kinds = new Dictionary<Type, RecentChangeKind>
    {
        [typeof(FolderEntity)] = RecentChangeKind.Folder,
        [typeof(SecretEntity)] = RecentChangeKind.Secret,
        [typeof(SecretValueEntity)] = RecentChangeKind.Secret,
        [typeof(TransformEntity)] = RecentChangeKind.Transform,
        [typeof(EnvironmentEntity)] = RecentChangeKind.Environment,
        [typeof(OpenIddictEntityFrameworkCoreApplication)] = RecentChangeKind.Client,
        [typeof(UserEntity)] = RecentChangeKind.User,
        [typeof(UserGroupEntity)] = RecentChangeKind.UserGroup,
        [typeof(RoleEntity)] = RecentChangeKind.Role,
        [typeof(PermissionEntity)] = RecentChangeKind.Permission,
        [typeof(SettingEntity)] = RecentChangeKind.Setting,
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

            var tables = Kinds.Keys.Select(e => AuditModel.GetTable(_dbContext.Model, e)).ToList();
            var rows = await _dbContext
                .Audit.Where(a => a.Table != null && tables.Contains(a.Table) && a.UserId != AuditEntities.SystemUserId)
                .OrderByDescending(a => a.Date)
                .ThenByDescending(a => a.Id)
                .Take(request.Count * ReadFactor)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var model = new AuditModel(_dbContext.Model);
            var entries = rows.Select(r => new AuditEntry(r, model)).ToList();
            var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken);
            var names = new AuditNameResolver(_dbContext, root);
            await names.LoadAsync(entries, cancellationToken);
            var userNames = await AuditUserNames.GetNamesAsync(
                _dbContext,
                rows.Select(r => r.UserId).Distinct().ToList(),
                cancellationToken
            );

            var changes = new List<RecentChange>();
            var lastIsPart = false;
            foreach (var entry in entries)
            {
                var name = names.Resolve(entry);
                var change = new RecentChange(
                    entry.Row.Date,
                    entry.Row.Type,
                    Kinds[entry.EntityType!.ClrType],
                    entry.Row.Table,
                    name.Name,
                    name.Exists,
                    name.FolderUid,
                    name.ItemUid,
                    name.SecretKind,
                    entry.Row.UserId,
                    userNames.GetValueOrDefault(entry.Row.UserId)
                );

                // a secret's value and a folder's permission are parts of the secret or folder
                var isPart = entry.Is<SecretValueEntity>() || entry.Is<PermissionEntity>();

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
                changes.Add(entry.Is<SecretValueEntity>() ? change with { Type = nameof(AuditType.Update) } : change);
                lastIsPart = isPart;
            }

            return changes;
        }

        private static bool IsSameSave(RecentChange first, RecentChange second) =>
            (first.Date - second.Date).Duration() < SameSave
            && Owner(first.Kind) == Owner(second.Kind)
            && first.Kind != RecentChangeKind.Setting
            && first.Name == second.Name
            && first.UserId == second.UserId;

        private static RecentChangeKind Owner(RecentChangeKind kind) =>
            kind == RecentChangeKind.Permission ? RecentChangeKind.Folder : kind;
    }

    public sealed class RequestValidator : AbstractValidator<RecentChangesRequest>
    {
        public RequestValidator()
        {
            RuleFor(r => r.Count).InclusiveBetween(1, MaxCount);
        }
    }
}
