using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

/// <summary>
/// Lists the folders the caller has a permission on, plus their parent folders, which are part of their paths: a
/// parent the caller can't read is listed with <see cref="PermissionLevel.None" />, so its name and place in the tree
/// are known but not its contents. The filter and the paging apply to the accessible folders, and the parents of the
/// folders on the page are added to it.
/// </summary>
public static class FolderList
{
    public class Handler : IRequestHandler<FolderListRequest, ListResponse<FolderListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task<ListResponse<FolderListItem>> HandleAsync(
            FolderListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var folders = await _dbContext
                .Folders.Select(f => new FolderRow(f.Uid, f.Name, f.Icon, (Guid?)f.Parent!.Uid, f.SortOrder))
                .ToListAsync(cancellationToken);
            var matching = await _dbContext
                .Folders.Filtered(request, filter => f => f.Name.ToLower().Contains(filter))
                .Select(f => f.Uid)
                .ToHashSetAsync(cancellationToken);

            var items = await folders
                .Where(f => matching.Contains(f.Uid))
                .OrderBy(f => f.Name)
                .SelectAsync(async f =>
                {
                    var permission = await _permissionService.GetFolderPermissionAsync(f.Uid, cancellationToken);
                    return permission != PermissionLevel.None ? f.ToItem(permission) : null;
                });
            var permitted = items.OfType<FolderListItem>().ToList();

            var totalItems = permitted.Count;

            var paged = permitted.Paged(request).ToList();

            // the parents of a folder the caller can access are part of its path, so they're listed too, without
            // their contents (Permission None); they don't count as items of the list or its pages
            var byUid = folders.ToDictionary(f => f.Uid);
            var listed = paged.Select(f => f.Uid).ToHashSet();
            var parents = new List<FolderListItem>();
            foreach (var folder in paged)
            {
                for (var parentUid = folder.ParentUid; parentUid is { } uid; )
                {
                    if (!byUid.TryGetValue(uid, out var parent) || !listed.Add(uid))
                    {
                        break;
                    }

                    var permission = await _permissionService.GetFolderPermissionAsync(uid, cancellationToken);
                    parents.Add(parent.ToItem(permission));
                    parentUid = parent.ParentUid;
                }
            }

            paged.AddRange(parents.OrderBy(f => f.Name));

            return new ListResponse<FolderListItem>(totalItems, paged);
        }
    }

    private sealed record FolderRow(Guid Uid, string Name, string? Icon, Guid? ParentUid, int SortOrder)
    {
        public FolderListItem ToItem(PermissionLevel permission) =>
            new(Uid, Name, ParentUid, Icon, SortOrder, permission);
    }

    public sealed class RequestValidator : AbstractValidator<FolderListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
