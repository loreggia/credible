using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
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

            // tokens are left out: they were recorded on every login
            var tokenTable = AuditModel.GetTable<OpenIddictEntityFrameworkCoreToken>(_dbContext.Model);
            var query = _dbContext.Audit.AsNoTracking().Where(a => a.Table != tokenTable);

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

            var rows = await query.OrderByDescending(x => x.Date).Paged(request).ToListAsync(cancellationToken);

            // the names of what was changed, and of what its values refer to
            var model = new AuditModel(_dbContext.Model);
            var entries = rows.Select(r => new AuditEntry(r, model)).ToList();
            var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken);
            var names = new AuditNameResolver(_dbContext, root);
            await names.LoadAsync(entries, cancellationToken);

            var userNames = await AuditUserNames.GetNamesAsync(
                _dbContext,
                rows.Select(r => r.UserId).Distinct().ToList(),
                cancellationToken
            );
            var items = entries
                .Select(e =>
                {
                    var name = names.Resolve(e);
                    return new AuditListItem(
                        e.Row.Date,
                        e.Row.Type,
                        e.Row.UserId,
                        e.Row.Table,
                        e.Key,
                        AuditFields.Get(e, names),
                        userNames.GetValueOrDefault(e.Row.UserId),
                        AuditEntities.GetName(e.Row.Table),
                        name is { Name: not null, Detail: not null }
                            ? string.Concat(name.Name, AuditNameResolver.Separator, name.Detail)
                            : name.Name
                    );
                })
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
                .WithMessage(_ => AuditTexts.DateRangeInvalid);
            RuleFor(r => r.Type).IsInEnum().NotEqual(AuditType.None);
            RuleFor(r => r.User).MaximumLength(256);
            RuleFor(r => r.Entity).MaximumLength(256);
        }
    }
}
