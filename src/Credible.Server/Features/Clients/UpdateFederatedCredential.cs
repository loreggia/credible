using Credible.Server.Authentication.Federation;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class UpdateFederatedCredential
{
    public sealed class Handler : IRequestHandler<SaveFederatedCredentialRequest, FederatedCredentialInfo>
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

        public async Task<FederatedCredentialInfo> HandleAsync(
            SaveFederatedCredentialRequest request,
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
                request.Uid!.Value,
                cancellationToken
            );

            FederatedCredentials.Apply(request, credential);
            await FederatedCredentials.RequireUniqueAsync(_dbContext, credential, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return FederatedCredentials.ToInfo(credential);
        }
    }

    public sealed class RequestValidator : AbstractValidator<SaveFederatedCredentialRequest>
    {
        public RequestValidator(FederatedIssuerPolicy issuers)
        {
            Include(new FederatedCredentials.SaveValidator(issuers));
            RuleFor(x => x.Uid).NotNull().NotEqual(Guid.Empty);
        }
    }
}
