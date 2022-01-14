using Credible.Server.DataAccess;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Permissions;

public static class FolderList
{
    public sealed class Handler : IRequestHandler<FolderPermissionListRequest, PermissionListResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<PermissionListResponse> Handle(FolderPermissionListRequest request, CancellationToken cancellationToken)
        {
            IEnumerable<PermissionListItem> items;

            if (request.FolderUid == null)
            {
                var users = _dbContext.Users.Select(u => new PermissionListItem(PermissionTarget.User, u.Uid, u.Email, null));
                var groups = _dbContext.UserGroups.Select(g => new PermissionListItem(PermissionTarget.UserGroup, g.Uid, g.Name, null));
                items = await users.Concat(groups).ToListAsync(cancellationToken);
            }
            else
            {
                var users = from user in _dbContext.Users
                            from permission in user.Permissions.Where(p => p.Folder!.Uid == request.FolderUid).DefaultIfEmpty()
                            select new PermissionListItem(PermissionTarget.User, user.Uid, user.Email, permission.Level);
                var groups = from user in _dbContext.Users
                             from permission in user.Permissions.Where(p => p.Folder!.Uid == request.FolderUid).DefaultIfEmpty()
                             select new PermissionListItem(PermissionTarget.User, user.Uid, user.Email, permission.Level);

                items = await users.Concat(groups).ToListAsync(cancellationToken);
            }

            return new PermissionListResponse(items);
        }
    }
}
