using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UserList
{
    public sealed class Handler : IRequestHandler<UserListRequest, ListResponse<UserListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<UserListItem>> Handle(UserListRequest request, CancellationToken cancellationToken)
        {
            var query = _dbContext.Users
                .Filtered(request, filter => g => g.Email!.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(u => u.Email)
                .Paged(request)
                .Select(u => new UserListItem(u.Uid, u.Email!, u.Roles.Any(r => r.Name == SharedGlobals.Roles.Admin)))
                .ToListAsync(cancellationToken);

            return new ListResponse<UserListItem>(totalCount, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
