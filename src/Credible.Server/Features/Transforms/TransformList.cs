using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

/// <summary>
/// Lists the transforms in the folders the caller may read, with their paths.
/// </summary>
public static class TransformList
{
    public sealed class Handler : IRequestHandler<TransformListRequest, ListResponse<TransformListItem>>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            ApplicationDbContext dbContext,
            IFolderService folderService,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _folderService = folderService;
            _validator = validator;
        }

        public async Task<ListResponse<TransformListItem>> HandleAsync(
            TransformListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken)
                ?? throw ApiException.NotFound();

            var start = root;
            if (!string.IsNullOrWhiteSpace(request.Folder))
            {
                start = root.FindByPath(request.Folder.Trim('/').Split('/'))
                    ?? throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, FoldersTexts.NamedNotFound, request.Folder)
                    );
            }

            // the folder tree is cached, so checking each folder doesn't query the database
            var folders = new Dictionary<long, Folder>();
            foreach (var folder in start.SelfAndDescendants().Where(f => f.Uid != Guid.Empty))
            {
                if (
                    await _permissionService.GetFolderPermissionAsync(folder.Uid, cancellationToken)
                    >= PermissionLevel.Read
                )
                {
                    folders[folder.Id] = folder;
                }
            }

            var folderIds = folders.Keys.ToList();
            var transforms = await _dbContext
                .Transforms.Where(t => folderIds.Contains(t.FolderId))
                .Select(t => new
                {
                    t.Uid,
                    t.Name,
                    t.FolderId,
                })
                .ToListAsync(cancellationToken);

            var items = transforms
                .Select(t => new TransformListItem(t.Uid, t.Name, folders[t.FolderId].GetItemPath(t.Name)))
                .Filtered(request, filter =>
                    item => item.Path.Contains(filter, StringComparison.InvariantCultureIgnoreCase)
                )
                .OrderBy(t => t.Path, StringComparer.InvariantCultureIgnoreCase)
                .ToList();

            return new ListResponse<TransformListItem>(items.Count, items.Paged(request).ToList());
        }
    }

    public sealed class RequestValidator : AbstractValidator<TransformListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
