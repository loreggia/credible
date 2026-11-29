using Credible.Server.Infrastructure;
using Credible.Shared.Models.Settings;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Settings;

/// <summary>
/// The public server settings, readable without signing in, and the runtime settings, which only administrators can
/// see and change.
/// </summary>
public class SettingsController : ApiController
{
    [HttpGet]
    [AllowAnonymous]
    public Task<ServerSettingsResponse> GetAsync(
        [FromServices] GetServerSettings.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return handler.HandleAsync(cancellationToken);
    }

    [HttpGet("Runtime")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public Task<RuntimeSettingsResponse> GetRuntimeAsync(
        [FromServices] GetRuntimeSettings.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return handler.HandleAsync(cancellationToken);
    }

    [HttpPut("Runtime")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public Task<RuntimeSettingsResponse> UpdateRuntimeAsync(
        [FromBody] UpdateRuntimeSettingsRequest request,
        [FromServices] UpdateRuntimeSettings.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return handler.HandleAsync(request, cancellationToken);
    }
}
