using Credible.Server.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Credible.Server.Features.Applications;

[Authorize(Globals.Policies.AdminScope)]
public class ApplicationsController : ApiController
{
    private readonly IMediator _mediator;

    public ApplicationsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("")]
    public async Task<Create.Response> CreateAsync([FromBody] Create.Request request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<List.Response> ListAsync([FromQuery] List.Request request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{id}/ResetSecret")]
    public async Task<ResetSecret.Response> ResetSecretAsync([FromRoute] string id, CancellationToken cancellationToken)
    {
        return await _mediator.Send(new ResetSecret.Request(id), cancellationToken);
    }

    [HttpPut("{id}")]
    public async Task UpdateAsync([FromRoute] string id, [FromBody] Update.Request request, CancellationToken cancellationToken)
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}