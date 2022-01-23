using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using MediatR;

namespace Credible.Server.Features.Folders;

public static class DeleteFolder
{
    public sealed class Handler : IRequestHandler<DeleteFolderRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(DeleteFolderRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext.Folders.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Folders.Remove(secret);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
