using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class FederatedCredentialList
{
    public sealed class Handler
        : IRequestHandler<FederatedCredentialListRequest, IReadOnlyList<FederatedCredentialInfo>>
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

        public async Task<IReadOnlyList<FederatedCredentialInfo>> HandleAsync(
            FederatedCredentialListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var applicationId = await FederatedCredentials.FindApplicationIdAsync(
                _applicationManager,
                request.ClientId,
                cancellationToken
            );

            var credentials = await _dbContext
                .FederatedCredentials.AsNoTracking()
                .Where(c => c.ApplicationId == applicationId)
                .OrderBy(c => c.Name)
                .ThenBy(c => c.Id)
                .ToListAsync(cancellationToken);

            return credentials.Select(FederatedCredentials.ToInfo).ToList();
        }
    }

    public sealed class RequestValidator : AbstractValidator<FederatedCredentialListRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.ClientId).NotEmpty();
        }
    }
}
