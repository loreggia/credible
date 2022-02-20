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
    public async Task<CreateSecretResponse> CreateAsync([FromBody] CreateSecretRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteSecretRequest(uid), cancellationToken);
    }

    [HttpGet("File/{uid:guid}")]
    public async Task<FileResult> GetFileAsync(Guid uid, CancellationToken cancellationToken)
    {
        var request = new GetSecretFileRequest(uid);
        var response = await _mediator.Send(request, cancellationToken);
        return File(response.Stream, response.ContentType, response.Name);
    }

    [HttpGet("{uid:guid}")]
    public async Task<GetSecretResponse> GetSecretAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        var request = new GetSecretRequest(uid);
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("{**path}")]
    public async Task<GetSecretValueResponse> GetSecretValueAsync([FromRoute] string path, CancellationToken cancellationToken)
    {
        var request = new GetSecretValueRequest(path);
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<SecretListItem>> ListSecretsAsync([FromQuery] SecretListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync([FromRoute] Guid uid, [FromMultipartJson] UpdateSecretRequest request, IFormFileCollection files, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        var wrapper = new UpdateSecret.UpdateSecretInternalRequest(request, files);
        await _mediator.Send(wrapper, cancellationToken);
    }
}
