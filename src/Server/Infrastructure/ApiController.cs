using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Infrastructure;

[ApiController]
[Authorize(ServerGlobals.Policies.ApiScope)]
[Route("api/v{version:apiVersion}/[controller]")]
public class ApiController : ControllerBase
{
}
