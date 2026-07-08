using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UserGroupDetail
{
    public sealed class Handler : IRequestHandler<UserGroupDetailRequest, UserGroupDetailResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<UserGroupDetailResponse> HandleAsync(UserGroupDetailRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var group = await _dbContext
                            .UserGroups
                            .Select(g => new
                            {
                                g.Uid,
                                g.Name,
                                Users = g.Users.Select(u => u.Uid)
                            })
                            .FirstOrDefaultAsync(g => g.Uid == request.Uid, cancellationToken)
                        ?? throw ApiException.NotFound();

            return new UserGroupDetailResponse(group.Uid, group.Name, group.Users.ToList());
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserGroupDetailRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
