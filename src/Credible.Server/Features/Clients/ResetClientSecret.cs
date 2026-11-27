using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class ResetClientSecret
{
    public sealed class Handler : IRequestHandler<ResetClientSecretRequest, ResetClientSecretResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            IOpenIddictApplicationManager applicationManager,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _applicationManager = applicationManager;
            _validator = validator;
        }

        public async Task<ResetClientSecretResponse> HandleAsync(
            ResetClientSecretRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var application = await _applicationManager.FindByClientIdAsync(request.Id, cancellationToken);

            if (application == null)
            {
                throw ApiException.NotFound();
            }

            var secret = RandomStringGenerator.GetString(32);
            await _applicationManager.UpdateAsync(application, secret, cancellationToken);

            return new ResetClientSecretResponse(secret);
        }
    }

    public sealed class RequestValidator : AbstractValidator<ResetClientSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
