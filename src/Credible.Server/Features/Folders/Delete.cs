using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using MediatR;

namespace Credible.Server.Features.Folders;

public static class Delete
{
    public sealed class Handler : IRequestHandler<FolderDeleteRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(FolderDeleteRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext.Folders.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Folders.Remove(secret);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
