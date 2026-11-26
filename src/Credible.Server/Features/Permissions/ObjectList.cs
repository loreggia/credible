using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Permissions;

public static class ObjectList
{
    public sealed class Handler : IRequestHandler<ObjectListRequest, ListResponse<ObjectListItem>>
    {
        private readonly IOpenIddictApplicationManager _clientApplicationManager;
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IOpenIddictApplicationManager clientApplicationManager,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _clientApplicationManager = clientApplicationManager;
            _validator = validator;
        }

        public async Task<ListResponse<ObjectListItem>> HandleAsync(
            ObjectListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var users = _dbContext.Users.Select(u => new
            {
                Type = PermissionType.User,
                Uid = u.Uid,
                Name = u.Email!,
            });
            var userGroups = _dbContext.UserGroups.Select(g => new
            {
                Type = PermissionType.UserGroup,
                Uid = g.Uid,
                Name = g.Name,
            });
            var query = users.Union(userGroups);
            var list = await query
                .Select(x => new ObjectListItem(x.Type, x.Uid, x.Name))
                .ToListAsync(cancellationToken);

            await foreach (var client in _clientApplicationManager.ListAsync(cancellationToken: cancellationToken))
            {
                var clientId = await _clientApplicationManager.GetClientIdAsync(client, cancellationToken);
                var name = await _clientApplicationManager.GetDisplayNameAsync(client, cancellationToken);
                if (clientId == null || name == null || !Guid.TryParse(clientId, out var clientUid))
                {
                    continue;
                }
                list.Add(new ObjectListItem(PermissionType.Client, clientUid, name));
            }

            var filtered = list.Filtered(request, filter =>
                    x => x.Name.Contains(filter, StringComparison.InvariantCultureIgnoreCase)
                )
                .ToList();
            var totalCount = filtered.Count;
            var paged = filtered.OrderBy(x => x.Name).Paged(request).ToList();

            return new ListResponse<ObjectListItem>(totalCount, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<ObjectListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
