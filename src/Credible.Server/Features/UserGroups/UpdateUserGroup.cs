using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UpdateUserGroup
{
    public sealed class Handler : ICommandHandler<UpdateUserGroupRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateUserGroupRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext
                             .UserGroups
                             .Include(g => g.Users)
                             .FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            entity.Name = request.Name;

            if (request.Users != null)
            {
                var users = await _dbContext
                    .Users
                    .Where(u => request.Users.Contains(u.Uid))
                    .ToListAsync(CancellationToken.None);
                entity.Users.Clear();
                entity.Users.AddRange(users);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateUserGroupRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
