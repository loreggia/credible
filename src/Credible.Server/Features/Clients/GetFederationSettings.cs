using Credible.Server.Authentication;
using Credible.Server.Authentication.Federation;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.Options;

namespace Credible.Server.Features.Clients;

public static class GetFederationSettings
{
    public sealed class Handler : IRequestHandler<FederationSettings>
    {
        private readonly IPermissionService _permissionService;
        private readonly FederatedIssuerPolicy _issuers;
        private readonly IOptions<AuthenticationOptions> _options;

        public Handler(
            IPermissionService permissionService,
            FederatedIssuerPolicy issuers,
            IOptions<AuthenticationOptions> options
        )
        {
            _permissionService = permissionService;
            _issuers = issuers;
            _options = options;
        }

        public async Task<FederationSettings> HandleAsync(CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Read,
                cancellationToken
            );

            // the server's issuer, which the CLI requests as the audience by default (OpenIddict's issuer ends in a slash)
            var audience = _options.Value.Authority.TrimEnd('/') + "/";

            return new FederationSettings(_issuers.Issuers, audience);
        }
    }
}
