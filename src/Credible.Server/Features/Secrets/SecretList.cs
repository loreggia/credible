using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class SecretList
{
    public sealed class Handler : IRequestHandler<SecretListRequest, ListResponse<SecretListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<ListResponse<SecretListItem>> Handle(SecretListRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.FolderUid, PermissionLevel.Read, cancellationToken);

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.FolderUid, cancellationToken)
                ?? throw ApiException.NotFound();

            var query = _dbContext
                .Secrets
                .Where(s => s.FolderId == folder.Id)
                .Filtered(request, filter => s => s.Name.ToLower().Contains(filter));

            var totalCount = await query.CountAsync(cancellationToken);

            var result = await query
                .OrderBy(s => s.Name)
                .Paged(request)
                .Select(s => new SecretListItem(s.Uid, s.Name))
                .ToArrayAsync(cancellationToken);

            return new ListResponse<SecretListItem>(totalCount, result);
        }
    }

    public sealed class RequestValidator : AbstractValidator<SecretListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
