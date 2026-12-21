using Credible.Server.Infrastructure;
using Credible.Shared.Models.Home;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Home;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class HomeController : ApiController
{
    /// <summary>
    /// Gets whether the server has a secret and a client, for the home page's getting started steps.
    /// </summary>
    [HttpGet("Setup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<HomeSetup> GetSetupAsync(
        [FromServices] HomeSetupQuery.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(cancellationToken);
    }

    /// <summary>
    /// Gets the latest changes to what's managed in the UI, with the names of what was changed.
    /// </summary>
    [HttpGet("RecentChanges")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IReadOnlyList<RecentChange>> GetRecentChangesAsync(
        [FromQuery] RecentChangesRequest request,
        [FromServices] RecentChanges.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }
}
