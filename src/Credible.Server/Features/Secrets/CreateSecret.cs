using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Credible.Server.Features.Secrets;

public static class CreateSecret
{
    public sealed class Handler : IRequestHandler<CreateSecretRequest, CreateSecretResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ISecretProtector _protector;
        private readonly IOptionsSnapshot<SecretsOptions> _options;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            ISecretProtector protector,
            IOptionsSnapshot<SecretsOptions> options,
            IPermissionService permissionService,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _protector = protector;
            _options = options;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task<CreateSecretResponse> HandleAsync(
            CreateSecretRequest request,
            CancellationToken cancellationToken = default
        )
        {
            request = request with { Name = request.Name.Trim() };
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            await _permissionService.RequireFolderPermissionAsync(
                request.FolderUid,
                PermissionLevel.Write,
                cancellationToken
            );

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(
                f => f.Uid == request.FolderUid,
                cancellationToken
            )
                ?? throw ApiException.NotFound(
                    string.Format(CultureInfo.CurrentCulture, FoldersTexts.NamedNotFound, request.FolderUid)
                );

            await SecretNames.EnsureNameIsFreeAsync(_dbContext, folder.Id, request.Name, null, cancellationToken);

            var secret = new SecretEntity
            {
                Folder = folder,
                Name = request.Name,
                Kind = request.Kind,
            };
            await SecretValues.SetAsync(
                _dbContext,
                _protector,
                secret,
                request.Value,
                request.ExpiresAt,
                request.Overrides,
                request.Files as IFormFileCollection,
                _options.Value.MaxFileSize,
                cancellationToken
            );

            await _dbContext.Secrets.AddAsync(secret, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateSecretResponse(secret.Uid, secret.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.FolderUid).NotEqual(Guid.Empty);
            SecretNames.AddRules(this, x => x.Name);
            RuleFor(x => x.Kind).IsInEnum();
            SecretValues.AddRules(this, x => x.Overrides);
        }
    }
}
