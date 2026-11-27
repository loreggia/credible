using Credible.Server.Infrastructure;
using Credible.Shared.Models.Settings;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Settings;

/// <summary>
/// The server settings, readable without signing in.
/// </summary>
[AllowAnonymous]
public class SettingsController : ApiController
{
    [HttpGet]
    public Task<ServerSettingsResponse> GetAsync(
        [FromServices] GetServerSettings.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return handler.HandleAsync(cancellationToken);
    }
}
