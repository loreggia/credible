using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Users;
using MediatR;

namespace Credible.Server.Features.Users;

public static class Create
{
    public sealed class Handler : IRequestHandler<CreateRequest, CreateResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<CreateResponse> Handle(CreateRequest request, CancellationToken cancellationToken)
        {
            var user = new User
            {
                UserName = request.Name,
                Email = request.Email
            };

            await _dbContext.Users.AddAsync(user, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateResponse(user.Uid, user.UserName, user.Email);
        }
    }
}
