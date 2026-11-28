using Microsoft.AspNetCore.Authorization;
using OpenIddict.Validation.AspNetCore;

namespace Credible.Server.Infrastructure;

[ApiController]
[Authorize(
    AuthenticationSchemes = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme,
    Policy = ServerGlobals.Policies.ApiScope
)]
// the API version's token is {apiVersion}, so endpoints can have a {version} of their own
[Route("api/v{apiVersion:apiVersion}/[controller]")]
public class ApiController : ControllerBase { }
