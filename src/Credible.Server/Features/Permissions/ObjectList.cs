using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Core;

namespace Credible.Server.Features.Permissions;

public static class ObjectList
{
    public sealed class Handler : IRequestHandler<ListRequest<ObjectListItem>, ListResponse<ObjectListItem>>
    {
        private readonly IOpenIddictApplicationManager _clientApplicationManager;
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext, OpenIddictApplicationManager<OpenIddictApplicationDescriptor> clientApplicationManager)
        {
            _dbContext = dbContext;
            _clientApplicationManager = clientApplicationManager;
        }

        public async Task<ListResponse<ObjectListItem>> Handle(ListRequest<ObjectListItem> request, CancellationToken cancellationToken)
        {
            var users = _dbContext.Users.Select(u => new { Type = PermissionType.User, Uid = u.Uid, Name = u.Email });
            var userGroups = _dbContext.UserGroups.Select(g => new { Type = PermissionType.UserGroup, Uid = g.Uid, Name = g.Name });
            var query = users.Union(userGroups);
            var list = await query
                .Select(x => new ObjectListItem(x.Type, x.Uid, x.Name))
                .ToListAsync(cancellationToken);

            var clients = _clientApplicationManager.ListAsync(cancellationToken: cancellationToken);
            await foreach (var client in clients.WithCancellation(cancellationToken))
            {
                var clientId = await _clientApplicationManager.GetClientIdAsync(client, cancellationToken);
                var name = await _clientApplicationManager.GetDisplayNameAsync(client, cancellationToken);
                if (clientId == null || name == null)
                {
                    continue;
                }
                list.Add(new ObjectListItem(PermissionType.Client, Guid.Parse(clientId), name));
            }

            IEnumerable<ObjectListItem> result = list;
            if (!string.IsNullOrEmpty(request.Filter))
            {
                result = result.Where(x => x.Name.Contains(request.Filter, StringComparison.InvariantCultureIgnoreCase));
            }

            if (request.PageIndex != null && request.PageSize != null)
            {
                result = result.Skip(request.PageIndex.Value * request.PageSize.Value);
            }

            if (request.PageSize != null)
            {
                result = result.Take(request.PageSize.Value);
            }

            return new ListResponse<ObjectListItem>(list.Count, result);
        }
    }
}
