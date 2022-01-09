using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Features.Users;

public static class Create
{
    public sealed class Handler : IRequestHandler<CreateRequest, CreateResponse>
    {
        private readonly UserManager<User> _userManager;

        public Handler(UserManager<User> userManager)
        {
            _userManager = userManager;
        }

        public async Task<CreateResponse> Handle(CreateRequest request, CancellationToken cancellationToken)
        {
            var user = new User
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

            return new CreateResponse(user.Uid, user.Email, password);
        }
    }
}
