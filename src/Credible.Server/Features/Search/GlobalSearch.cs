using Credible.Server.DataAccess;
using Credible.Server.Features.Clients;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Core;
using OpenIddict.EntityFrameworkCore.Models;
using static Credible.Shared.Models.Search.SearchQueryParser;

namespace Credible.Server.Features.Search;

/// <summary>
/// Searches everything the caller can see (see <see cref="SearchRequest"/> and <see cref="SearchQueryParser"/>).
/// Folders, secrets and transforms need Read on their folder; users, user groups and clients Read on their area, and
/// roles Read on users or user groups. Secrets are found by name and path, never by value.
/// </summary>
/// <remarks>
/// The words and the folder operators narrow down the query of each type in the database, with the folder paths
/// taken from the cached folder tree; the other operators are checked on the loaded rows, as SQLite can't compare
/// its stored dates.
/// </remarks>
public static class GlobalSearch
{
    public sealed class Handler : IRequestHandler<SearchRequest, SearchResponse>
    {
        private readonly OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> _applicationManager;
        private readonly ApplicationDbContext _dbContext;
        private readonly SecretExpiries _expiries;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            SecretExpiries expiries,
            OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> applicationManager,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _expiries = expiries;
            _applicationManager = applicationManager;
            _validator = validator;
        }

        public async Task<SearchResponse> HandleAsync(
            SearchRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            if (!TryParse(request.Q, out var query, out var error))
            {
                throw ApiException.BadRequest(error);
            }

            if (query.IsEmpty)
            {
                return new SearchResponse([]);
            }

            var search = new SearchMatcher(
                query,
                _expiries.Now,
                _expiries.WarningLimit,
                request.Take ?? SearchRequest.DefaultTake
            );
            var types = GetTypes(request, query, out var kinds);
            var groups = new List<SearchResultGroup>();

            if (types.Overlaps([SearchResultType.Folder, SearchResultType.Secret, SearchResultType.Transform]))
            {
                var tree = await LoadFolderTreeAsync(search, cancellationToken);
                if (types.Contains(SearchResultType.Folder) && search.AppliesTo(SearchResultType.Folder))
                {
                    groups.Add(await SearchFoldersAsync(search, tree, cancellationToken));
                }

                if (types.Contains(SearchResultType.Secret) && search.AppliesTo(SearchResultType.Secret))
                {
                    groups.Add(await SearchSecretsAsync(search, tree, kinds, cancellationToken));
                }

                if (types.Contains(SearchResultType.Transform) && search.AppliesTo(SearchResultType.Transform))
                {
                    groups.Add(await SearchTransformsAsync(search, tree, cancellationToken));
                }
            }

            var areas = await _permissionService.GetAreaPermissionsAsync(cancellationToken);
            bool CanRead(PermissionArea area) => areas[area] >= PermissionLevel.Read;

            if (
                types.Contains(SearchResultType.User)
                && search.AppliesTo(SearchResultType.User)
                && CanRead(PermissionArea.Users)
            )
            {
                groups.Add(await SearchUsersAsync(search, cancellationToken));
            }

            if (
                types.Contains(SearchResultType.UserGroup)
                && search.AppliesTo(SearchResultType.UserGroup)
                && CanRead(PermissionArea.UserGroups)
            )
            {
                groups.Add(await SearchUserGroupsAsync(search, cancellationToken));
            }

            if (
                types.Contains(SearchResultType.Client)
                && search.AppliesTo(SearchResultType.Client)
                && CanRead(PermissionArea.Clients)
            )
            {
                groups.Add(await SearchClientsAsync(search, cancellationToken));
            }

            // the same as RoleList: roles are read by those who assign them
            if (
                types.Contains(SearchResultType.Role)
                && search.AppliesTo(SearchResultType.Role)
                && (CanRead(PermissionArea.Users) || CanRead(PermissionArea.UserGroups))
            )
            {
                groups.Add(await SearchRolesAsync(search, cancellationToken));
            }

            return new SearchResponse(groups.Where(g => g.TotalCount > 0).ToList());
        }

        /// <summary>
        /// The types to search: the request's, narrowed down by the query's <c>type:</c> operators, and which kinds
        /// of secrets.
        /// </summary>
        private static HashSet<SearchResultType> GetTypes(
            SearchRequest request,
            SearchQuery query,
            out HashSet<SecretKind> kinds
        )
        {
            var types = (request.Types ?? Enum.GetValues<SearchResultType>()).ToHashSet();
            kinds = [SecretKind.Value, SecretKind.File];

            var included = query.Get(Keys.Type).Select(f => f.Value).ToList();
            if (included.Count > 0)
            {
                types.IntersectWith(included.Select(ToResultType));
                if (!included.Contains(Types.Secret))
                {
                    kinds.IntersectWith(included.Select(ToKind).OfType<SecretKind>());
                }
            }

            foreach (var excluded in query.Filters.Where(f => f.IsNegated && f.Key == Keys.Type).Select(f => f.Value))
            {
                if (ToKind(excluded) is { } kind)
                {
                    kinds.Remove(kind);
                }
                else
                {
                    types.Remove(ToResultType(excluded));
                }
            }

            if (kinds.Count == 0)
            {
                types.Remove(SearchResultType.Secret);
            }

            return types;
        }

        private static SecretKind? ToKind(string type) =>
            type switch
            {
                Types.Value => SecretKind.Value,
                Types.File => SecretKind.File,
                _ => null,
            };

        private static SearchResultType ToResultType(string type) =>
            type switch
            {
                Types.Folder => SearchResultType.Folder,
                Types.Secret or Types.Value or Types.File => SearchResultType.Secret,
                Types.Transform => SearchResultType.Transform,
                Types.User => SearchResultType.User,
                Types.Group => SearchResultType.UserGroup,
                Types.Client => SearchResultType.Client,
                _ => SearchResultType.Role,
            };

        private async Task<FolderTree> LoadFolderTreeAsync(SearchMatcher search, CancellationToken cancellationToken)
        {
            var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken)
                ?? new Folder(0, Guid.Empty, "<Root>", null, 0);

            var readable = new Dictionary<long, (Folder Folder, string Path)>();
            foreach (var folder in root.SelfAndDescendants().Where(f => f.Uid != Guid.Empty))
            {
                var level = await _permissionService.GetFolderPermissionAsync(folder.Uid, cancellationToken);
                if (level >= PermissionLevel.Read)
                {
                    readable[folder.Id] = (folder, folder.GetPath());
                }
            }

            // in: operators by the folders they cover; an unknown path covers none
            HashSet<long> Covered(string path) =>
                root.FindByPath(path.Split('/', StringSplitOptions.RemoveEmptyEntries)) is { } found
                    ? found.SelfAndDescendants().Select(f => f.Id).ToHashSet()
                    : [];

            var inFolders = search
                .Query.Filters.Where(f => f.Key == Keys.In)
                .Distinct()
                .ToDictionary(f => f, f => Covered(f.Value));
            return new FolderTree(readable, inFolders);
        }

        private async Task<SearchResultGroup> SearchFoldersAsync(
            SearchMatcher search,
            FolderTree tree,
            CancellationToken cancellationToken
        )
        {
            var candidates = tree
                .Readable.Values.Where(f => search.MatchesTerms(f.Path))
                .Select(f => new Candidate(
                    SearchResultType.Folder,
                    f.Folder.Uid.ToString(),
                    f.Folder.Name,
                    f.Path,
                    $"/secrets?folder={f.Folder.Uid}"
                )
                {
                    Id = f.Folder.Id,
                    // a folder is in the folders above it, not in itself
                    ContainerId = f.Folder.Parent is { Uid: var uid } parent && uid != Guid.Empty ? parent.Id : null,
                })
                .ToList();

            if (search.NeedsChanges && candidates.Count > 0)
            {
                var ids = candidates.Select(c => c.Id).ToList();
                var changes = await _dbContext
                    .Folders.Where(f => ids.Contains(f.Id))
                    .Select(f => new { f.Id, Change = new Change(f.Modified, f.Creator, f.Modifier) })
                    .ToDictionaryAsync(f => f.Id, f => f.Change, cancellationToken);
                foreach (var candidate in candidates)
                {
                    candidate.Changes = changes.TryGetValue(candidate.Id, out var change) ? [change] : [];
                }
            }

            return search.ToGroup(SearchResultType.Folder, candidates, tree);
        }

        private async Task<SearchResultGroup> SearchSecretsAsync(
            SearchMatcher search,
            FolderTree tree,
            HashSet<SecretKind> kinds,
            CancellationToken cancellationToken
        )
        {
            var folderIds = tree.Readable.Keys.ToList();
            var query = _dbContext.Secrets.Where(s => folderIds.Contains(s.FolderId) && kinds.Contains(s.Kind));
            foreach (var (term, matchingFolders) in tree.TermFolders(search))
            {
                query = query.Where(s => s.Name.ToLower().Contains(term) || matchingFolders.Contains(s.FolderId));
            }

            if (tree.IncludedFolders(search) is { } included)
            {
                query = query.Where(s => included.Contains(s.FolderId));
            }

            var secrets = await query
                .Select(s => new
                {
                    s.Uid,
                    s.Name,
                    s.Kind,
                    s.FolderId,
                    Change = new Change(s.Modified, s.Creator, s.Modifier),
                    Values = s
                        .Values.Select(v => new
                        {
                            v.EnvironmentId,
                            Value = new ValueStatus(v.EnvironmentId, v.ExpiresAt, v.RevokedAt != null),
                            Change = new Change(v.Modified, v.Creator, v.Modifier),
                        })
                        .ToList(),
                })
                .ToListAsync(cancellationToken);

            await search.ResolveEnvironmentsAsync(_dbContext, cancellationToken);

            // the env:, is: and expires: operators only look at the overrides the caller can read
            var environmentUids = await _dbContext.Environments.ToDictionaryAsync(
                e => e.Id,
                e => e.Uid,
                cancellationToken
            );
            var access = new Dictionary<long, FolderAccess>();
            foreach (var folderId in secrets.Select(s => s.FolderId).Distinct())
            {
                access[folderId] = await _permissionService.GetFolderAccessAsync(
                    tree.Readable[folderId].Folder.Uid,
                    cancellationToken
                );
            }

            bool CanRead(long folderId, long? environmentId) =>
                environmentId == null
                || (environmentUids.TryGetValue(environmentId.Value, out var uid) && access[folderId].CanRead(uid));

            var candidates = secrets
                .Select(s =>
                {
                    var (folder, folderPath) = tree.Readable[s.FolderId];
                    var path = folderPath.Length == 0 ? s.Name : $"{folderPath}/{s.Name}";
                    var type = s.Kind == SecretKind.File ? FolderItemType.File : FolderItemType.Value;
                    return new Candidate(
                        SearchResultType.Secret,
                        s.Uid.ToString(),
                        s.Name,
                        path,
                        $"/secrets?folder={folder.Uid}&item={s.Uid}&type={type}"
                    )
                    {
                        ContainerId = s.FolderId,
                        Kind = s.Kind,
                        Values = s
                            .Values.Where(v => CanRead(s.FolderId, v.EnvironmentId))
                            .Select(v => v.Value)
                            .ToList(),
                        Changes =
                        [
                            s.Change,
                            .. s.Values.Where(v => CanRead(s.FolderId, v.EnvironmentId)).Select(v => v.Change),
                        ],
                    };
                })
                .ToList();

            return search.ToGroup(SearchResultType.Secret, candidates, tree);
        }

        private async Task<SearchResultGroup> SearchTransformsAsync(
            SearchMatcher search,
            FolderTree tree,
            CancellationToken cancellationToken
        )
        {
            var folderIds = tree.Readable.Keys.ToList();
            var query = _dbContext.Transforms.Where(t => folderIds.Contains(t.FolderId));
            foreach (var (term, matchingFolders) in tree.TermFolders(search))
            {
                query = query.Where(t => t.Name.ToLower().Contains(term) || matchingFolders.Contains(t.FolderId));
            }

            if (tree.IncludedFolders(search) is { } included)
            {
                query = query.Where(t => included.Contains(t.FolderId));
            }

            var transforms = await query
                .Select(t => new
                {
                    t.Uid,
                    t.Name,
                    t.FolderId,
                    Change = new Change(t.Modified, t.Creator, t.Modifier),
                })
                .ToListAsync(cancellationToken);

            var candidates = transforms
                .Select(t =>
                {
                    var (folder, folderPath) = tree.Readable[t.FolderId];
                    return new Candidate(
                        SearchResultType.Transform,
                        t.Uid.ToString(),
                        t.Name,
                        folderPath.Length == 0 ? t.Name : $"{folderPath}/{t.Name}",
                        $"/secrets?folder={folder.Uid}&item={t.Uid}&type={FolderItemType.Transform}"
                    )
                    {
                        ContainerId = t.FolderId,
                        Changes = [t.Change],
                    };
                })
                .ToList();

            return search.ToGroup(SearchResultType.Transform, candidates, tree);
        }

        private async Task<SearchResultGroup> SearchUsersAsync(
            SearchMatcher search,
            CancellationToken cancellationToken
        )
        {
            var query = _dbContext.Users.AsQueryable();
            foreach (var term in search.LowerTerms)
            {
                query = query.Where(u => u.Email!.ToLower().Contains(term));
            }

            var users = await query
                .Select(u => new
                {
                    u.Uid,
                    u.Email,
                    Change = new Change(u.Modified, u.Creator, u.Modifier),
                })
                .ToListAsync(cancellationToken);

            var candidates = users
                .Select(u => new Candidate(
                    SearchResultType.User,
                    u.Uid.ToString(),
                    u.Email ?? "",
                    null,
                    $"/users?search={Uri.EscapeDataString(u.Email ?? "")}"
                )
                {
                    Changes = [u.Change],
                })
                .ToList();

            return search.ToGroup(SearchResultType.User, candidates, null);
        }

        private async Task<SearchResultGroup> SearchUserGroupsAsync(
            SearchMatcher search,
            CancellationToken cancellationToken
        )
        {
            var query = _dbContext.UserGroups.AsQueryable();
            foreach (var term in search.LowerTerms)
            {
                query = query.Where(g => g.Name.ToLower().Contains(term));
            }

            var groups = await query
                .Select(g => new
                {
                    g.Uid,
                    g.Name,
                    Change = new Change(g.Modified, g.Creator, g.Modifier),
                })
                .ToListAsync(cancellationToken);

            var candidates = groups
                .Select(g => new Candidate(
                    SearchResultType.UserGroup,
                    g.Uid.ToString(),
                    g.Name,
                    null,
                    $"/usergroups?search={Uri.EscapeDataString(g.Name)}"
                )
                {
                    Changes = [g.Change],
                })
                .ToList();

            return search.ToGroup(SearchResultType.UserGroup, candidates, null);
        }

        private async Task<SearchResultGroup> SearchClientsAsync(
            SearchMatcher search,
            CancellationToken cancellationToken
        )
        {
            var terms = search.LowerTerms;
            var list = _applicationManager.ListAsync(
                source =>
                {
                    // the server's own clients aren't managed in the UI, as in ClientList
                    var query = source.Where(ClientKeys.IsManaged);
                    foreach (var term in terms)
                    {
                        query = query.Where(app => app.DisplayName!.ToLower().Contains(term));
                    }

                    return query;
                },
                cancellationToken
            );

            var candidates = new List<Candidate>();
            await foreach (var app in list)
            {
                candidates.Add(
                    new Candidate(
                        SearchResultType.Client,
                        app.ClientId!,
                        app.DisplayName ?? app.ClientId!,
                        null,
                        $"/clients?search={Uri.EscapeDataString(app.DisplayName ?? "")}"
                    )
                );
            }

            return search.ToGroup(SearchResultType.Client, candidates, null);
        }

        private async Task<SearchResultGroup> SearchRolesAsync(
            SearchMatcher search,
            CancellationToken cancellationToken
        )
        {
            var query = _dbContext.Roles.AsQueryable();
            foreach (var term in search.LowerTerms)
            {
                query = query.Where(r => r.Name!.ToLower().Contains(term));
            }

            var roles = await query.Select(r => new { r.Uid, r.Name }).ToListAsync(cancellationToken);
            var candidates = roles
                .Select(r => new Candidate(
                    SearchResultType.Role,
                    r.Uid.ToString(),
                    r.Name ?? "",
                    null,
                    $"/roles?search={Uri.EscapeDataString(r.Name ?? "")}"
                ))
                .ToList();

            return search.ToGroup(SearchResultType.Role, candidates, null);
        }
    }

    public sealed class RequestValidator : AbstractValidator<SearchRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Q).MaximumLength(1000);
            RuleFor(x => x.Take).InclusiveBetween(1, SearchRequest.MaxTake);
            RuleForEach(x => x.Types).IsInEnum();
        }
    }

    /// <summary>
    /// When and by whom a row was created and last changed.
    /// </summary>
    private sealed record Change(DateTimeOffset Modified, string Creator, string Modifier);

    /// <summary>
    /// What the status operators look at in a secret's value.
    /// </summary>
    private sealed record ValueStatus(long? EnvironmentId, DateTimeOffset? ExpiresAt, bool IsRevoked);

    /// <summary>
    /// A row that the words of the query matched (in the database), before the operators are checked.
    /// </summary>
    private sealed record Candidate(SearchResultType Type, string ResultId, string Name, string? Path, string Route)
    {
        public IReadOnlyList<Change> Changes { get; set; } = [];

        /// <summary>
        /// The folder a secret or transform is in, or a folder's parent folder.
        /// </summary>
        public long? ContainerId { get; init; }

        public long Id { get; init; }

        public SecretKind? Kind { get; init; }

        /// <summary>
        /// A secret's values; null for the other types.
        /// </summary>
        public IReadOnlyList<ValueStatus>? Values { get; init; }
    }

    /// <summary>
    /// The folders the caller may read, with their paths, and the folders that the query's <c>in:</c> operators
    /// cover.
    /// </summary>
    private sealed record FolderTree(
        Dictionary<long, (Folder Folder, string Path)> Readable,
        Dictionary<SearchFilter, HashSet<long>> InFolders
    )
    {
        /// <summary>
        /// The folders that any of the query's <c>in:</c> operators cover, or null if it has none.
        /// </summary>
        public HashSet<long>? IncludedFolders(SearchMatcher search)
        {
            var included = search.Query.Get(Keys.In).ToList();
            return included.Count == 0 ? null : included.SelectMany(f => InFolders[f]).ToHashSet();
        }

        /// <summary>
        /// Each word with the folders whose path contains it, so the database finds the items whose name or folder
        /// matches. A word with a slash may span a folder and the item's name, so it's only checked on the rows.
        /// </summary>
        public IEnumerable<(string Term, List<long> Folders)> TermFolders(SearchMatcher search) =>
            search
                .LowerTerms.Where(t => !t.Contains('/'))
                .Select(t =>
                    (
                        t,
                        Readable
                            .Where(f => f.Value.Path.Contains(t, StringComparison.OrdinalIgnoreCase))
                            .Select(f => f.Key)
                            .ToList()
                    )
                );
    }

    /// <summary>
    /// Checks the rows against the query and ranks them.
    /// </summary>
    private sealed class SearchMatcher
    {
        private readonly DateTimeOffset _now;
        private readonly int _take;
        private readonly DateTimeOffset _warningLimit;
        private Dictionary<string, long?>? _environments;

        public SearchMatcher(SearchQuery query, DateTimeOffset now, DateTimeOffset warningLimit, int take)
        {
            Query = query;
            _now = now;
            _warningLimit = warningLimit;
            _take = take;
            LowerTerms = query.Terms.Select(t => t.ToLowerInvariant()).ToList();
        }

        public IReadOnlyList<string> LowerTerms { get; }

        /// <summary>
        /// Whether the query has operators that need when and by whom the rows were changed.
        /// </summary>
        public bool NeedsChanges => Query.Filters.Any(f => f.Key is Keys.Updated or Keys.By);

        public SearchQuery Query { get; }

        /// <summary>
        /// Whether a type can match the query: an operator that doesn't apply to a type never matches it, unless
        /// it's negated.
        /// </summary>
        public bool AppliesTo(SearchResultType type) =>
            Query
                .Filters.Where(f => !f.IsNegated)
                .All(f =>
                    f.Key switch
                    {
                        Keys.In => type
                            is SearchResultType.Folder
                                or SearchResultType.Secret
                                or SearchResultType.Transform,
                        Keys.Env or Keys.Is or Keys.Expires => type == SearchResultType.Secret,
                        Keys.Updated or Keys.By => type is not (SearchResultType.Client or SearchResultType.Role),
                        _ => true,
                    }
                );

        public bool MatchesTerms(string text) =>
            LowerTerms.All(t => text.Contains(t, StringComparison.OrdinalIgnoreCase));

        public async Task ResolveEnvironmentsAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
        {
            var names = Query
                .Filters.Where(f => f.Key == Keys.Env)
                .Select(f => f.Value.ToLowerInvariant())
                .Distinct()
                .ToList();
            if (names.Count == 0)
            {
                _environments = [];
                return;
            }

            var found = await dbContext
                .Environments.Where(e => names.Contains(e.Name.ToLower()))
                .Select(e => new { e.Id, e.Name })
                .ToListAsync(cancellationToken);
            _environments = names.ToDictionary(
                n => n,
                n => found.FirstOrDefault(e => e.Name.Equals(n, StringComparison.OrdinalIgnoreCase))?.Id
            );
        }

        public SearchResultGroup ToGroup(SearchResultType type, List<Candidate> candidates, FolderTree? tree)
        {
            // several in: operators match any of the folders, the other operators all have to match
            var included = Query.Get(Keys.In).ToList();
            var others = Query.Filters.Where(f => f.IsNegated || f.Key != Keys.In).ToList();
            var matches = candidates
                .Where(c =>
                    MatchesTerms(c.Path ?? c.Name)
                    && (included.Count == 0 || included.Any(f => Matches(c, f, tree)))
                    && others.All(f => Matches(c, f, tree) != f.IsNegated)
                )
                .OrderBy(Rank)
                .ThenBy(c => c.Path ?? c.Name, StringComparer.InvariantCultureIgnoreCase)
                .ToList();

            var items = matches.Take(_take).Select(ToResult).ToList();
            return new SearchResultGroup(type, matches.Count, items);
        }

        private SearchResult ToResult(Candidate candidate)
        {
            var scope = Scope(candidate);
            var expiry = scope?.Where(v => !v.IsRevoked && v.ExpiresAt != null).Min(v => v.ExpiresAt);
            return new SearchResult(candidate.Type, candidate.ResultId, candidate.Name, candidate.Path, candidate.Route)
            {
                Kind = candidate.Kind,
                IsRevoked = scope?.Any(v => v.IsRevoked) ?? false,
                Expiry = expiry is { } at ? ExpiryOf(at) : null,
            };
        }

        private SecretExpiry ExpiryOf(DateTimeOffset at)
        {
            var expired = at <= _now;
            return new SecretExpiry(at, expired, !expired && at <= _warningLimit);
        }

        /// <summary>
        /// Whether a row matches an operator, ignoring its negation.
        /// </summary>
        private bool Matches(Candidate candidate, SearchFilter filter, FolderTree? tree)
        {
            switch (filter.Key)
            {
                case Keys.Type:
                    // the types and kinds were chosen before
                    return !filter.IsNegated;

                case Keys.In:
                    return tree != null
                        && candidate.ContainerId is { } containerId
                        && tree.InFolders[filter].Contains(containerId);

                case Keys.Env:
                    return candidate.Values != null
                        && _environments!.GetValueOrDefault(filter.Value.ToLowerInvariant()) is { } environmentId
                        && candidate.Values.Any(v => v.EnvironmentId == environmentId);

                case Keys.Is:
                    return Scope(candidate) is { } values && MatchesStatus(values, filter.Value);

                case Keys.Expires:
                    SearchComparison.TryParse(filter.Value, out var expires);
                    return Scope(candidate) is { } expiring
                        && expiring.Any(v =>
                            !v.IsRevoked && v.ExpiresAt is { } at && expires!.Value.Matches(at, _now, isPast: false)
                        );

                case Keys.Updated:
                    SearchComparison.TryParse(filter.Value, out var updated);
                    return candidate.Changes.Count > 0
                        && updated!.Value.Matches(candidate.Changes.Max(c => c.Modified), _now, isPast: true);

                case Keys.By:
                    return candidate.Changes.Any(c =>
                        c.Creator.Contains(filter.Value, StringComparison.OrdinalIgnoreCase)
                        || c.Modifier.Contains(filter.Value, StringComparison.OrdinalIgnoreCase)
                    );

                default:
                    return false;
            }
        }

        private bool MatchesStatus(IReadOnlyList<ValueStatus> values, string status)
        {
            bool IsExpired(ValueStatus v) => v.ExpiresAt is { } at && at <= _now;

            return status switch
            {
                Statuses.Revoked => values.Any(v => v.IsRevoked),
                Statuses.Expired => values.Any(v => !v.IsRevoked && IsExpired(v)),
                // like the folder's "Expiring soon" filter, expired values count too
                Statuses.Expiring => values.Any(v => !v.IsRevoked && v.ExpiresAt is { } at && at <= _warningLimit),
                Statuses.Active => values.Count > 0 && values.All(v => !v.IsRevoked && !IsExpired(v)),
                _ => false,
            };
        }

        private int Rank(Candidate candidate)
        {
            if (LowerTerms.Count == 0)
            {
                return 0;
            }

            if (LowerTerms.Any(t => candidate.Name.StartsWith(t, StringComparison.OrdinalIgnoreCase)))
            {
                return 0;
            }

            return LowerTerms.Any(t => candidate.Name.Contains(t, StringComparison.OrdinalIgnoreCase)) ? 1 : 2;
        }

        /// <summary>
        /// The values of a secret the status operators look at: the overrides of the query's <c>env:</c>
        /// environments, or all values; null for the other types.
        /// </summary>
        private IReadOnlyList<ValueStatus>? Scope(Candidate candidate)
        {
            if (candidate.Values == null)
            {
                return null;
            }

            var environments = Query
                .Get(Keys.Env)
                .Select(f => _environments?.GetValueOrDefault(f.Value.ToLowerInvariant()))
                .ToList();
            return environments.Count == 0
                ? candidate.Values
                : candidate
                    .Values.Where(v => v.EnvironmentId != null && environments.Contains(v.EnvironmentId))
                    .ToList();
        }
    }
}
