using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class CreateUser
{
    public sealed class Handler : IRequestHandler<CreateUserRequest, CreateUserResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly UserManager<UserEntity> _userManager;

        public Handler(UserManager<UserEntity> userManager, ApplicationDbContext dbContext)
        {
            _userManager = userManager;
            _dbContext = dbContext;
        }

        public async Task<CreateUserResponse> Handle(CreateUserRequest request, CancellationToken cancellationToken)
        {
            var user = new UserEntity
            {
                UserName = request.Email,
                Email = request.Email
            };

            var password = Guid.NewGuid().ToString();
            var result = await _userManager.CreateAsync(user, password);

            if (!result.Succeeded)
            {
                // TODO add custom validation exception / middleware
                throw new ValidationException(string.Join(", ", result.Errors.Select(e => e.Description)));
            }

            if (request.Groups != null)
            {
                var groups = await _dbContext
                    .UserGroups
                    .Where(g => request.Groups.Contains(g.Uid))
                    .ToListAsync(CancellationToken.None);

                user.Groups.AddRange(groups);
                await _dbContext.SaveChangesAsync(CancellationToken.None);
            }

            return new CreateUserResponse(user.Uid, user.Email, password);
        }
    }
}
