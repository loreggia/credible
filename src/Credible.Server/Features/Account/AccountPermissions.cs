using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Account;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Features.Account;

public static class AccountPermissions
{
    public sealed class Handler : IRequestHandler<AccountPermissionsResponse>
    {
        private readonly IPermissionService _permissionService;

        public Handler(IPermissionService permissionService)
        {
            _permissionService = permissionService;
        }

        public async Task<AccountPermissionsResponse> HandleAsync(CancellationToken cancellationToken = default)
        {
            var permissions = await _permissionService.GetAreaPermissionsAsync(cancellationToken);

            return new AccountPermissionsResponse(
                _permissionService.IsAdmin,
                permissions.OrderBy(p => p.Key).Select(p => new AreaPermission(p.Key, p.Value)).ToList()
            );
        }
    }
}
