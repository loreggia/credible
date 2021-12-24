using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Credible.Server.Infrastructure;

[ApiController]
[Authorize(Globals.Policies.ApiScope)]
[Route("[controller]")]
public class ApiController : ControllerBase
{
}