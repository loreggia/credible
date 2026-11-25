using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class TransformList
{
    public sealed class Handler : IRequestHandler<TransformListRequest, ListResponse<TransformListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<ListResponse<TransformListItem>> HandleAsync(
            TransformListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = _dbContext.Transforms.Filtered(request, filter => t => t.Name.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var items = await query
                .OrderBy(t => t.Name)
                .Paged(request)
                .Select(t => new TransformListItem(t.Uid, t.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<TransformListItem>(totalCount, items);
        }
    }

    public sealed class RequestValidator : AbstractValidator<TransformListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
