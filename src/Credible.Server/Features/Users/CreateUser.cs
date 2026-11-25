using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class CreateUser
{
    public sealed class Handler : IRequestHandler<CreateUserRequest, CreateUserResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly UserManager<UserEntity> _userManager;
        private readonly RequestValidator _validator;

        public Handler(UserManager<UserEntity> userManager, ApplicationDbContext dbContext, RequestValidator validator)
        {
            _userManager = userManager;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<CreateUserResponse> HandleAsync(
            CreateUserRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var user = new UserEntity { UserName = request.Email, Email = request.Email };

            var password = Guid.NewGuid().ToString();
            var result = await _userManager.CreateAsync(user, password);

            if (!result.Succeeded)
            {
                throw ApiException.Error(
                    "Failed to create the user.",
                    result.Errors.Select(e => e.Description).ToArray()
                );
            }

            if (request.Groups != null)
            {
                var groups = await _dbContext
                    .UserGroups.Where(g => request.Groups.Contains(g.Uid))
                    .ToListAsync(CancellationToken.None);

                user.Groups.AddRange(groups);
                await _dbContext.SaveChangesAsync(CancellationToken.None);
            }

            var isAdmin = request.IsAdmin;
            if (isAdmin)
            {
                var addToRoleResult = await _userManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
                isAdmin = addToRoleResult.Succeeded;
            }

            return new CreateUserResponse(user.Uid, user.Email, password, isAdmin);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateUserRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
        }
    }
}
