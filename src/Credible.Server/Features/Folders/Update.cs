using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class Update
{
    public sealed class Handler : IRequestHandler<FolderUpdateRequest>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<Unit> Handle(FolderUpdateRequest request, CancellationToken cancellationToken)
        {
            var folder = await _dbContext.Folders.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            Folder? parent = null;
            if (request.ParentUid != null)
            {
                parent = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.ParentUid.Value, cancellationToken)
                    ?? throw ApiException.BadRequest();
            }

            folder.Name = request.Name;
            folder.Parent = parent;
            folder.Icon = request.Icon;

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
