using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using MediatR;

namespace Credible.Server.Features.Users;

public static class Delete
{
    public sealed class Handler : IRequestHandler<UserDeleteRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(UserDeleteRequest request, CancellationToken cancellationToken)
        {
            var entity = await _dbContext.Users.FindByIdAsync(request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            _dbContext.Users.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
