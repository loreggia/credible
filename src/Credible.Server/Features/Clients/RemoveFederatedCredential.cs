using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class RemoveFederatedCredential
{
    public sealed class Handler : ICommandHandler<RemoveFederatedCredentialRequest>
    {
        private readonly IPermissionService _permissionService;
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            IOpenIddictApplicationManager applicationManager,
            ApplicationDbContext dbContext,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _applicationManager = applicationManager;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task HandleAsync(
            RemoveFederatedCredentialRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var applicationId = await FederatedCredentials.FindApplicationIdAsync(
                _applicationManager,
                request.ClientId,
                cancellationToken
            );
            var credential = await FederatedCredentials.FindAsync(
                _dbContext,
                applicationId,
                request.Uid,
                cancellationToken
            );

            _dbContext.FederatedCredentials.Remove(credential);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<RemoveFederatedCredentialRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.ClientId).NotEmpty();
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
