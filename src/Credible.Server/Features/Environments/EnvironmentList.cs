using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Environments;

/// <summary>
/// Lists the environments in their order (see <see cref="MoveEnvironment"/>). Every user and client can read them: they're needed to
/// pick the environment of a secret value.
/// </summary>
public static class EnvironmentList
{
    public sealed class Handler : IRequestHandler<EnvironmentListRequest, ListResponse<EnvironmentListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<ListResponse<EnvironmentListItem>> HandleAsync(
            EnvironmentListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = _dbContext.Environments.Filtered(request, filter => e => e.Name.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var items = await query
                .InOrder()
                .Paged(request)
                .Select(e => new EnvironmentListItem(e.Uid, e.Name, e.Description))
                .ToListAsync(cancellationToken);

            return new ListResponse<EnvironmentListItem>(totalCount, items);
        }
    }

    /// <summary>
    /// Sorts environments by their sort order, those with the same one by name.
    /// </summary>
    internal static IOrderedQueryable<EnvironmentEntity> InOrder(this IQueryable<EnvironmentEntity> environments) =>
        environments.OrderBy(e => e.SortOrder).ThenBy(e => e.NormalizedName);

    public sealed class RequestValidator : AbstractValidator<EnvironmentListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
