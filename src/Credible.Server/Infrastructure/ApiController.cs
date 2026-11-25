using Microsoft.AspNetCore.Authorization;
using OpenIddict.Validation.AspNetCore;

namespace Credible.Server.Infrastructure;

[ApiController]
[Authorize(
    AuthenticationSchemes = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme,
    Policy = ServerGlobals.Policies.ApiScope
)]
[Route("api/v{version:apiVersion}/[controller]")]
public class ApiController : ControllerBase { }
