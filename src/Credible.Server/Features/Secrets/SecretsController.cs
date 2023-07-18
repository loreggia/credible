using Credible.Server.Authentication;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Secrets;

public class SecretsController : ApiController
{
    private readonly IMediator _mediator;

    public SecretsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    public async Task<CreateSecretResponse> CreateAsync([FromMultipartJson] CreateSecretRequest request, [FromForm] IFormFileCollection files, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request with { Files = files }, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteSecretRequest(uid), cancellationToken);
    }

    [Authorize(AuthenticationSchemes = OneTimeTokenAuthenticationHandler.DefaultScheme)]
    [HttpGet("File/{uid:guid}")]
    public async Task<FileResult> GetFileAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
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
    public async Task UpdateAsync([FromRoute] Guid uid, [FromMultipartJson] UpdateSecretRequest request, [FromForm] IFormFileCollection files, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request with { Files = files }, cancellationToken);
    }
}
