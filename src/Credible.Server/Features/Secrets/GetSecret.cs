using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class GetSecret
{
    public sealed class Handler : IRequestHandler<GetSecretRequest, GetSecretResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<GetSecretResponse> Handle(GetSecretRequest request, CancellationToken cancellationToken)
        {
            var secret = await _dbContext
                             .Secrets
                             .Select(s => new
                             {
                                 s.Uid,
                                 s.Name,
                                 s.Value,
                                 FolderUid = s.Folder.Uid,
                                 Files = s.Files.Select(f => new
                                 {
                                     f.Uid,
                                     f.Name,
                                     f.ContentType,
                                     f.Created
                                 })
                             })
                             .SingleOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                         ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(secret.FolderUid, PermissionLevel.Read, cancellationToken);

            return new GetSecretResponse(
                secret.Uid,
                secret.FolderUid,
                secret.Name,
                secret.Value,
                secret.Files.Select(x => new SecretFile(x.Uid, x.Name, x.ContentType, x.Created)).ToList()
            );
        }
    }

    public sealed class Validator : AbstractValidator<GetSecretRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
