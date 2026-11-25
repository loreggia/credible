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

            var data = await _dbContext
                .Folders.Filtered(request, filter => f => f.Name.ToLower().Contains(filter))
                .Select(f => new
                {
                    f.Uid,
                    f.Name,
                    f.Icon,
                    ParentUid = (Guid?)f.Parent!.Uid,
                    f.SortOrder,
                })
                .OrderBy(f => f.Name)
                .ToListAsync(cancellationToken);

            var items = await data.SelectAsync(async x =>
            {
                var permission = await _permissionService.GetFolderPermissionAsync(x.Uid, cancellationToken);
                return permission != PermissionLevel.Deny
                    ? new FolderListItem(x.Uid, x.Name, x.ParentUid, x.Icon, x.SortOrder, permission)
                    : null;
            });
            var permitted = items.OfType<FolderListItem>().ToList();

            var totalItems = permitted.Count;

            var paged = permitted.Paged(request).ToList();

            return new ListResponse<FolderListItem>(totalItems, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<FolderListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
