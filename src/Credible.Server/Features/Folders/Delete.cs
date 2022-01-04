using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using MediatR;

namespace Credible.Server.Features.Folders;

public static class Delete
{
    public sealed class Handler : IRequestHandler<DeleteRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(DeleteRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext.Secrets.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Secrets.Remove(secret);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
