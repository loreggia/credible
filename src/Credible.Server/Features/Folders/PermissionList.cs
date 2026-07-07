using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using MediatR;

namespace Credible.Server.Features.Folders;

public static class PermissionList
{
    public sealed class Handler : IRequestHandler<FolderPermissionListRequest, ListResponse<PermissionListItem>>
    {
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(IPermissionService permissionService, IFolderService folderService)
        {
            _permissionService = permissionService;
            _folderService = folderService;
        }

        public async Task<ListResponse<PermissionListItem>> Handle(FolderPermissionListRequest request, CancellationToken cancellationToken)
        {
            var permission = await _permissionService.GetFolderPermissionAsync(request.FolderUid, cancellationToken);

            if (permission == PermissionLevel.Deny)
            {
                throw ApiException.Forbidden();
            }

            var folder = await _folderService.GetFolderTreeAsync(request.FolderUid, cancellationToken)
                ?? throw ApiException.NotFound();

            var totalCount = folder.Permissions.Count;

            var filtered = folder.Permissions.Filtered(request, filter => x => x.ObjectName.Contains(filter, StringComparison.InvariantCultureIgnoreCase));
            var paged = filtered.OrderBy(x => x.ObjectName).Paged(request);
            var items = paged.Select(p => new PermissionListItem(p.Uid, p.Type, p.ObjectUid, p.ObjectName, p.Level)).ToList();

            return new ListResponse<PermissionListItem>(totalCount, items);
        }
    }

    public sealed class RequestValidator : AbstractValidator<FolderPermissionListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
