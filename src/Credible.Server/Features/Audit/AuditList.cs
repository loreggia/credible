using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Audit;

public static class AuditList
{
    public sealed class Handler : IRequestHandler<AuditListRequest, ListResponse<AuditListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<AuditListItem>> Handle(AuditListRequest request, CancellationToken cancellationToken)
        {
            var query = _dbContext
                .Audit
                .Where(a => a.Table != "OpenIddictTokens")
                .Filtered(request, f => x => x.UserId.Contains(f) || x.Table!.Contains(f) || x.Type.Contains(f));

            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(x => x.Date)
                .Paged(request)
                .Select(x => new AuditListItem(x.Date, x.Type, x.UserId, x.Table, x.PrimaryKey, x.AffectedColumns, x.OldValues, x.NewValues))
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
