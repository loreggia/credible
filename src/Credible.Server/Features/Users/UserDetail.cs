using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models.Users;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UserDetail
{
    public sealed class Handler : IRequestHandler<UserDetailRequest, UserDetailResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<UserDetailResponse> Handle(UserDetailRequest request, CancellationToken cancellationToken)
        {
            var user = await _dbContext
                .Users
                .Select(u => new
                {
                    u.Uid,
                    u.Email,
                    Groups = u.Groups.Select(g => g.Uid),
                    IsAdmin = u.Roles.Any(r => r.Name == SharedGlobals.Roles.Admin),
                })
                .FirstOrDefaultAsync(u => u.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            return new UserDetailResponse(user.Uid, user.Email!, user.IsAdmin, user.Groups.ToList());
        }
    }

    public sealed class Validator : AbstractValidator<UserDetailRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
