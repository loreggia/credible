using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Clients;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class ClientsController : ApiController
{
    [HttpPost("")]
    public async Task<CreateClientResponse> CreateAsync(
        [FromBody] CreateClientRequest request,
        [FromServices] CreateClient.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{id}")]
    public async Task DeleteAsync(
        [FromRoute] string id,
        [FromServices] DeleteClient.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteClientRequest(id), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<ClientListItem>> ListAsync(
        [FromQuery] ClientListRequest request,
        [FromServices] ClientList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPost("{id}/Keys")]
    public async Task<ClientKeyResponse> AddKeyAsync(
        [FromRoute] string id,
        [FromBody] AddClientKeyRequest request,
        [FromServices] AddClientKey.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{id}/Keys/{keyId}")]
    public async Task RemoveKeyAsync(
        [FromRoute] string id,
        [FromRoute] string keyId,
        [FromServices] RemoveClientKey.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new RemoveClientKeyRequest(id, keyId), cancellationToken);
    }

    [HttpPut("{id}/RegenerateKey")]
    public async Task<ClientKeyResponse> RegenerateKeyAsync(
        [FromRoute] string id,
        [FromServices] RegenerateClientKey.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new RegenerateClientKeyRequest(id), cancellationToken);
    }

    [HttpPut("{id}")]
    public async Task UpdateAsync(
        [FromRoute] string id,
        [FromBody] UpdateClientRequest request,
        [FromServices] UpdateClient.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }
}
