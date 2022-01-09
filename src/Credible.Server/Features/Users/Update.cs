using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class Update
{
    public sealed class Handler : IRequestHandler<UpdateRequest>
    {
        private readonly UserManager<User> _userManager;

        public Handler(UserManager<User> userManager)
        {
            _userManager = userManager;
        }

        public async Task<Unit> Handle(UpdateRequest request, CancellationToken cancellationToken)
        {
            var entity = await _userManager.Users.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                       ?? throw ApiException.NotFound();

            if (entity.Email != request.Email)
            {
                entity.Email = request.Email;
                entity.EmailConfirmed = false;
            }

            var result = await _userManager.UpdateAsync(entity);

            if (!result.Succeeded)
            {
                // TODO validation middleware
                throw new ValidationException(string.Join(", ", result.Errors.Select(e => e.Description)));
            }

            return Unit.Value;
        }
    }
}
