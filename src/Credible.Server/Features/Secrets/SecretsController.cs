using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using MediatR;

namespace Credible.Server.Features.Secrets;

public class SecretsController : ApiController
{
    private readonly IMediator _mediator;

    public SecretsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    public async Task<SecretCreateResponse> CreateAsync([FromBody] SecretCreateRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new SecretDeleteRequest(uid), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<SecretListItem>> ListSecretsAsync([FromQuery] SecretListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync([FromRoute] Guid uid, [FromBody] SecretUpdateRequest request, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}
