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

            var query = _dbContext.Audit.Where(a => a.Table != AuditUserNames.TokenTable);

            if (request.From is { } from)
            {
                var value = from.ToUniversalTime();
                query = query.Where(a => a.Date >= value);
            }

            if (request.To is { } to)
            {
                var value = to.ToUniversalTime();
                query = query.Where(a => a.Date < value);
            }

            if (request.Type is { } type)
            {
                var value = type.ToString("G");
                query = query.Where(a => a.Type == value);
            }

            if (!string.IsNullOrEmpty(request.User))
            {
                query = query.Where(a => a.UserId == request.User);
            }

            if (!string.IsNullOrEmpty(request.Entity))
            {
                var tables = AuditEntities.GetTables(request.Entity);
                query = query.Where(a => a.Table != null && tables.Contains(a.Table));
            }

            // the search also finds the entries of the users and clients whose name matches, and of the entities
            // whose name matches
            var matchingIds = await AuditUserNames.FindIdsAsync(_dbContext, request.Filter, cancellationToken);
            var matchingTables = string.IsNullOrEmpty(request.Filter) ? [] : AuditEntities.FindTables(request.Filter);
            query = query.Filtered(request, f =>
                x =>
                    x.UserId.ToLower().Contains(f)
                    || matchingIds.Contains(x.UserId)
                    || (x.Table != null && (x.Table.ToLower().Contains(f) || matchingTables.Contains(x.Table)))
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
                    x.NewValues,
                    null,
                    null
                ))
                .ToListAsync(cancellationToken);

            var names = await AuditUserNames.GetNamesAsync(
                _dbContext,
                items.Select(i => i.UserId).Distinct().ToList(),
                cancellationToken
            );
            items = items
                .Select(i =>
                    i with
                    {
                        UserName = names.GetValueOrDefault(i.UserId),
                        Entity = AuditEntities.GetName(i.Table),
                    }
                )
                .ToList();

            return new ListResponse<AuditListItem>(totalCount, items);
        }
    }

    public sealed class RequestValidator : AbstractValidator<AuditListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
            RuleFor(r => r.To)
                .GreaterThan(r => r.From)
                .When(r => r.From != null && r.To != null)
                .WithMessage("'To' must be after 'From'.");
            RuleFor(r => r.Type).IsInEnum().NotEqual(AuditType.None);
            RuleFor(r => r.User).MaximumLength(256);
            RuleFor(r => r.Entity).MaximumLength(256);
        }
    }
}
