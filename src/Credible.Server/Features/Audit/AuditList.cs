using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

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

            var query = _dbContext
                .Audit.Where(a => a.Table != "OpenIddictTokens")
                .Filtered(request, f =>
                    x =>
                        x.UserId.ToLower().Contains(f)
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

            return new ListResponse<AuditListItem>(totalCount, items);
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
