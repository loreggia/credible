using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using MediatR;

namespace Credible.Server.Features.Folders;

public class FoldersController : ApiController
{
    private readonly IMediator _mediator;

    public FoldersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("")]
    public async Task<ListResponse<ListItem>> GetListAsync()
    {
        return await _mediator.Send(new ListRequest<ListItem>());
    }
}
