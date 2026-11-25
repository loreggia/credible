using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Features.Permissions;

public class PermissionsController : ApiController
{
    [HttpGet("Objects")]
    public async Task<ListResponse<ObjectListItem>> GetObjectsAsync(
        [FromQuery] ObjectListRequest request,
        [FromServices] ObjectList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }
}
