using Credible.Server.Infrastructure;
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
}
