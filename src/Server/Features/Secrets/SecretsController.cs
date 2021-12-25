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

    [HttpGet]
    public async Task<ListResponse<ListItem>> ListSecretsAsync(ListRequest<ListItem> request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }
}
