using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class AddClientKey
{
    public sealed class Handler : IRequestHandler<AddClientKeyRequest, ClientKeyResponse>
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
            AddClientKeyRequest request,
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
            using var key = ClientKeys.CreateKey(request.PublicKey);

            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, cancellationToken);
            var keyInfo = ClientKeys.AddKey(descriptor, key, _timeProvider.GetUtcNow());
            await ClientKeys.UpdateAsync(_applicationManager, application, descriptor, cancellationToken);

            return new ClientKeyResponse(keyInfo, key.HasPrivateKey ? key.ExportPrivateKeyPem() : null);
        }
    }

    public sealed class RequestValidator : AbstractValidator<AddClientKeyRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.PublicKey).ValidPublicKey();
        }
    }
}
