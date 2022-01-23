using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;
using MediatR;

namespace Credible.Server.Features.Secrets;

public static class DeleteSecret
{
    public sealed class Handler : IRequestHandler<DeleteSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(DeleteSecretRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext.Secrets.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Secrets.Remove(secret);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
