using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class UpdateSecret
{
    public sealed class Handler : ICommandHandler<UpdateSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateSecretRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = await _dbContext
                .Secrets.Include(s => s.Values)
                .Select(s => new { Secret = s, FolderUid = s.Folder.Uid })
                .FirstOrDefaultAsync(x => x.Secret.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(
                query.FolderUid,
                PermissionLevel.Write,
                cancellationToken
            );

            var secret = query.Secret;

            secret.Name = request.Name;
            SecretValues.SetDefault(secret, request.Value);
            if (request.Overrides != null)
            {
                await SecretValues.SetOverridesAsync(_dbContext, secret, request.Overrides, cancellationToken);
            }

            // delete files
            if (request.DeletedFiles != null)
            {
                var deletedFileUids = request.DeletedFiles.ToArray();
                // only files of this secret: the permission check above is for its folder
                var deletedFiles = await _dbContext
                    .SecretFiles.Where(f => f.Secret.Id == secret.Id && deletedFileUids.Contains(f.Uid))
                    .Select(f => new SecretFileEntity { Id = f.Id })
                    .ToListAsync(cancellationToken);
                _dbContext.RemoveRange(deletedFiles);
            }

            // handle file upload
            await request.HandleSecretFileUpload(_dbContext, secret, cancellationToken);

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
            SecretValues.AddRules(this, x => x.Overrides);
        }
    }
}
