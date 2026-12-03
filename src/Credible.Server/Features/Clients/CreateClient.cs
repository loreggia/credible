using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Features.Clients;

public static class CreateClient
{
    public sealed class Handler : IRequestHandler<CreateClientRequest, CreateClientResponse>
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

        public async Task<CreateClientResponse> HandleAsync(
            CreateClientRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            using var key = ClientKeys.CreateKey(request.PublicKey);

            // a confidential client without a secret: it authenticates with a client assertion signed by its key
            var desc = new OpenIddictApplicationDescriptor
            {
                ClientId = Guid.NewGuid().ToString("D"),
                DisplayName = request.Name,
                ClientType = ClientTypes.Confidential,
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.GrantTypes.ClientCredentials,
                    OpenIddictConstants.Permissions.Prefixes.Scope + SharedGlobals.Scopes.Api,
                },
            };
            var keyInfo = ClientKeys.AddKey(desc, key, _timeProvider.GetUtcNow());

            var appObject = await _applicationManager.CreateAsync(desc, cancellationToken);
            var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
            return new CreateClientResponse(
                name!,
                desc.ClientId,
                keyInfo,
                key.HasPrivateKey ? key.ExportPrivateKeyPem() : null
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateClientRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
            RuleFor(x => x.PublicKey).ValidPublicKey();
        }
    }
}
