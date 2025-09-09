using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UserGroupList
{
    public sealed class Handler : IRequestHandler<UserGroupListRequest, ListResponse<UserGroupListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<UserGroupListItem>> Handle(UserGroupListRequest request, CancellationToken cancellationToken)
        {
            var query = _dbContext
                .UserGroups
                .Filtered(request, filter => g => g.Name.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(g => g.Name)
                .Paged(request)
                .Select(g => new UserGroupListItem(g.Uid, g.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<UserGroupListItem>(totalCount, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserGroupListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
