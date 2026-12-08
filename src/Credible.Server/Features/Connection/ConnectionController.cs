using Credible.Server.Infrastructure;
using Credible.Shared.Models.Connection;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Connection;

public class ConnectionController : ApiController
{
    [HttpGet("Admin")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public bool TestConnectionAdmin()
    {
        return true;
    }

    [HttpGet("Api")]
    [Authorize(ServerGlobals.Policies.ApiScope)]
    public bool TestConnectionApi()
    {
        return true;
    }

    /// <summary>
    /// Who the request is authenticated as: a user or a client.
    /// </summary>
    [HttpGet("Identity")]
    [Authorize(ServerGlobals.Policies.ApiScope)]
    public Task<ConnectionIdentityResponse> GetIdentityAsync(
        [FromServices] GetIdentity.Handler handler,
        CancellationToken cancellationToken
    ) => handler.HandleAsync(cancellationToken);
}
