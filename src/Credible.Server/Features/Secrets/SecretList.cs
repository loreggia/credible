using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class SecretList
{
    public sealed class Handler : IRequestHandler<SecretListRequest, ListResponse<SecretListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<SecretListItem>> Handle(SecretListRequest request, CancellationToken cancellationToken)
        {
            var folder = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.FolderUid, cancellationToken)
                ?? throw ApiException.NotFound();

            var query = _dbContext
                .Secrets
                .Where(s => s.FolderId == folder.Id)
                .Filtered(request, filter => s => EF.Functions.Like(s.Name, $"%{filter}%"));

            var totalCount = await query.CountAsync(cancellationToken);

            var result = await query
                .OrderBy(s => s.Name)
                .Paged(request)
                .Select(s => new SecretListItem(s.Uid, s.Name))
                .ToArrayAsync(cancellationToken);

            return new ListResponse<SecretListItem>(totalCount, result);
        }
    }
}
