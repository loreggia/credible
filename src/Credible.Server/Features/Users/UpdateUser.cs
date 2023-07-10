using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Users;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UpdateUser
{
    public sealed class Handler : IRequestHandler<UpdateUserRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IIdentityEmailService _emailService;
        private readonly UserManager<UserEntity> _userManager;

        public Handler(UserManager<UserEntity> userManager, IIdentityEmailService emailService, ApplicationDbContext dbContext)
        {
            _userManager = userManager;
            _emailService = emailService;
            _dbContext = dbContext;
        }

        public async Task Handle(UpdateUserRequest request, CancellationToken cancellationToken)
        {
            var user = await _userManager
                .Users
                .Include(u => u.Groups)
                .FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            if (user.Email != request.Email)
            {
                user.Email = request.Email;
                user.UserName = request.Email;
                user.EmailConfirmed = false;

                var result = await _userManager.UpdateAsync(user);

                if (!result.Succeeded)
                {
                    throw ApiException.Error("Failed to update the user.", result.Errors.Select(e => e.Description).ToArray());
                }

                await _emailService.SendEmailVerificationMessage(user);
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

            var isAdmin = await _userManager.IsInRoleAsync(user, SharedGlobals.Roles.Admin);
            if (request.IsAdmin && !isAdmin)
            {
                await _userManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
            }
            else if (!request.IsAdmin && isAdmin)
            {
                await _userManager.RemoveFromRoleAsync(user, SharedGlobals.Roles.Admin);
            }
        }
    }

    public sealed class Validator : AbstractValidator<UpdateUserRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
        }
    }
}
