using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Audit;

public static class AuditList
{
    public sealed class Handler : IRequestHandler<AuditListRequest, ListResponse<AuditListItem>>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(IPermissionService permissionService, ApplicationDbContext dbContext, RequestValidator validator)
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<ListResponse<AuditListItem>> HandleAsync(
            AuditListRequest request,
            CancellationToken cancellationToken
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Audit,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            // the search also finds the entries of the users and clients whose name matches
            var matchingIds = await FindIdsByNameAsync(request.Filter, cancellationToken);
            var query = _dbContext
                .Audit.Where(a => a.Table != "OpenIddictTokens")
                .Filtered(request, f =>
                    x =>
                        x.UserId.ToLower().Contains(f)
                        || matchingIds.Contains(x.UserId)
                        || (x.Table != null && x.Table.ToLower().Contains(f))
                        || x.Type.ToLower().Contains(f)
                );

            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(x => x.Date)
                .Paged(request)
                .Select(x => new AuditListItem(
                    x.Date,
                    x.Type,
                    x.UserId,
                    x.Table,
                    x.PrimaryKey,
                    x.AffectedColumns,
                    x.OldValues,
                    x.NewValues
                ))
                .ToListAsync(cancellationToken);

            var names = await GetNamesAsync(items.Select(i => i.UserId).Distinct().ToList(), cancellationToken);
            items = items.Select(i => i with { UserName = names.GetValueOrDefault(i.UserId) }).ToList();

            return new ListResponse<AuditListItem>(totalCount, items);
        }

        /// <summary>
        /// Gets the IDs, as the audit log stores them, of the users whose email and the clients whose name contain
        /// <paramref name="filter" />.
        /// </summary>
        private async Task<List<string>> FindIdsByNameAsync(string? filter, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(filter))
            {
                return [];
            }

            var value = filter.ToLower();
            var userIds = await _dbContext
                .Users.Where(u => u.Email != null && u.Email.ToLower().Contains(value))
                .Select(u => u.Uid)
                .ToListAsync(cancellationToken);
            var clientIds = await _dbContext
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .Where(a => a.ClientId != null && a.DisplayName != null && a.DisplayName.ToLower().Contains(value))
                .Select(a => a.ClientId!)
                .ToListAsync(cancellationToken);

            return [.. userIds.Select(u => u.ToString()), .. clientIds];
        }

        /// <summary>
        /// Gets the email of each user and the name of each client among <paramref name="ids" />, by their ID as the
        /// audit log stores it. IDs of users and clients that no longer exist are left out.
        /// </summary>
        private async Task<Dictionary<string, string>> GetNamesAsync(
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

            var names = new Dictionary<string, string>();
            foreach (var client in clients)
            {
                names[client.ClientId!] = client.DisplayName!;
            }

            foreach (var user in users)
            {
                names[user.Uid.ToString()] = user.Email!;
            }

            return names;
        }
    }

    public sealed class RequestValidator : AbstractValidator<AuditListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
