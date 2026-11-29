using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.Features.Secrets;

public static class UpdateSecret
{
    public sealed class Handler : ICommandHandler<UpdateSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IOptionsSnapshot<SecretsOptions> _options;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IOptionsSnapshot<SecretsOptions> options,
            IPermissionService permissionService,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _options = options;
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

            await SecretValues.SetAsync(
                _dbContext,
                secret,
                request.Value,
                request.ExpiresAt,
                request.Overrides,
                request.Files as IFormFileCollection,
                _options.Value.MaxFileSize,
                cancellationToken
            );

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
