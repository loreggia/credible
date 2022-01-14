using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class Create
{
    public class Handler : IRequestHandler<FolderCreateRequest, FolderCreateResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<FolderCreateResponse> Handle(FolderCreateRequest request, CancellationToken cancellationToken)
        {
            Folder? parent = null;

            if (request.ParentUid != null)
            {
                parent = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.ParentUid.Value, cancellationToken);
                if (parent == null)
                {
                    throw ApiException.BadRequest();
                }
            }

            var folder = new Folder
            {
                Uid = Guid.NewGuid(),
                Name = request.Name,
                Parent = parent,
                Icon = request.Icon
            };

            await _dbContext.Folders.AddAsync(folder, cancellationToken);

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new FolderCreateResponse(folder.Uid, folder.Name, parent?.Uid, folder.Icon);
        }
    }
}
