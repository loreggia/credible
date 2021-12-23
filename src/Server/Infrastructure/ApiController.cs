using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Credible.Server.Infrastructure;

[ApiController]
[Authorize(Policy = "ApiScope")]
[Route("[controller]")]
public class ApiController : ControllerBase
{
}