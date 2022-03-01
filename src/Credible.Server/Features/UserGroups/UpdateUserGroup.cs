using System.Data;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UpdateUserGroup
{
    public sealed class Handler : IRequestHandler<UpdateUserGroupRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(UpdateUserGroupRequest request, CancellationToken cancellationToken)
        {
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

            return Unit.Value;
        }
    }

    public sealed class Validator : AbstractValidator<UpdateUserGroupRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
