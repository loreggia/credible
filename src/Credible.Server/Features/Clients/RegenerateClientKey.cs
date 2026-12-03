using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Authentication;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class RegenerateClientKey
{
    public sealed class Handler : IRequestHandler<RegenerateClientKeyRequest, ClientKeyResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;
        private readonly TimeProvider _timeProvider;

        public Handler(
            IPermissionService permissionService,
            IOpenIddictApplicationManager applicationManager,
            RequestValidator validator,
            TimeProvider timeProvider
        )
        {
            _permissionService = permissionService;
            _applicationManager = applicationManager;
            _validator = validator;
            _timeProvider = timeProvider;
        }

        public async Task<ClientKeyResponse> HandleAsync(
            RegenerateClientKeyRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var application = await ClientKeys.FindClientAsync(_applicationManager, request.Id, cancellationToken);
            using var key = ClientKey.Generate();

            // like resetting a secret: the old keys stop working right away
            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, cancellationToken);
            ClientKeys.ClearKeys(descriptor);
            var keyInfo = ClientKeys.AddKey(descriptor, key, _timeProvider.GetUtcNow());
            await ClientKeys.UpdateAsync(_applicationManager, application, descriptor, cancellationToken);

            return new ClientKeyResponse(keyInfo, key.ExportPrivateKeyPem());
        }
    }

    public sealed class RequestValidator : AbstractValidator<RegenerateClientKeyRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
