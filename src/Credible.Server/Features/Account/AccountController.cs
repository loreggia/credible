using Credible.Server.Infrastructure;
using Credible.Shared.Models.Account;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Account;

/// <summary>
/// Information about the signed-in user, for the admin UI.
/// </summary>
[Authorize(ServerGlobals.Policies.AdminScope)]
public class AccountController : ApiController
{
    [HttpGet("Permissions")]
    public async Task<AccountPermissionsResponse> GetPermissionsAsync(
        [FromServices] AccountPermissions.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(cancellationToken);
    }

    /// <summary>
    /// Sets the language the signed-in user sees Credible in.
    /// </summary>
    [HttpPut("Language")]
    public Task SetLanguageAsync(
        SetAccountLanguageRequest request,
        [FromServices] SetAccountLanguage.Handler handler,
        CancellationToken cancellationToken
    ) => handler.HandleAsync(request, cancellationToken);
}
