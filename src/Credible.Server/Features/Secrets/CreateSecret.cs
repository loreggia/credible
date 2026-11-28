using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class CreateSecret
{
    public sealed class Handler : IRequestHandler<CreateSecretRequest, CreateSecretResponse>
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

        public async Task<CreateSecretResponse> HandleAsync(
            CreateSecretRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            await _permissionService.RequireFolderPermissionAsync(
                request.FolderUid,
                PermissionLevel.Write,
                cancellationToken
            );

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(
                f => f.Uid == request.FolderUid,
                cancellationToken
            ) ?? throw ApiException.NotFound($"Folder {request.FolderUid} not found.");

            var secret = new SecretEntity { Folder = folder, Name = request.Name };
            SecretValues.SetDefault(secret, request.Value);
            if (request.Overrides != null)
            {
                await SecretValues.SetOverridesAsync(_dbContext, secret, request.Overrides, cancellationToken);
            }

            await _dbContext.Secrets.AddAsync(secret, cancellationToken);

            await request.HandleSecretFileUpload(_dbContext, secret, cancellationToken);

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateSecretResponse(secret.Uid, secret.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.FolderUid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
            SecretValues.AddRules(this, x => x.Overrides);
        }
    }
}
