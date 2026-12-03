using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class RemoveClientKey
{
    public sealed class Handler : ICommandHandler<RemoveClientKeyRequest>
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

        public async Task HandleAsync(RemoveClientKeyRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var application = await ClientKeys.FindClientAsync(_applicationManager, request.Id, cancellationToken);

            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, cancellationToken);
            ClientKeys.RemoveKey(descriptor, request.KeyId);
            await ClientKeys.UpdateAsync(_applicationManager, application, descriptor, cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<RemoveClientKeyRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.KeyId).NotEmpty();
        }
    }
}
