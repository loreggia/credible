using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UpdateUser
{
    public sealed class Handler : IRequestHandler<UpdateUserRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly UserManager<UserEntity> _userManager;

        public Handler(UserManager<UserEntity> userManager, ApplicationDbContext dbContext)
        {
            _userManager = userManager;
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(UpdateUserRequest request, CancellationToken cancellationToken)
        {
            var user = await _userManager
                .Users
                .Include(u => u.Groups)
                .FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            if (user.Email != request.Email)
            {
                user.Email = request.Email;
                user.EmailConfirmed = false;
            }

            var result = await _userManager.UpdateAsync(user);

            if (!result.Succeeded)
            {
                // TODO validation middleware
                throw new ValidationException(string.Join(", ", result.Errors.Select(e => e.Description)));
            }

            if (request.Groups != null)
            {
                var groups = await _dbContext
                    .UserGroups
                    .Where(g => request.Groups.Contains(g.Uid))
                    .ToListAsync(cancellationToken);

                user.Groups.Clear();
                user.Groups.AddRange(groups);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return Unit.Value;
        }
    }
}
