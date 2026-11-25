using Credible.Server.Authentication;
using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Secrets;

public class SecretsController : ApiController
{
    [HttpPost]
    public async Task<CreateSecretResponse> CreateAsync(
        [FromMultipartJson] CreateSecretRequest request,
        [FromForm] IFormFileCollection files,
        [FromServices] CreateSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request with { Files = files }, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromServices] DeleteSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteSecretRequest(uid), cancellationToken);
    }

    [Authorize(AuthenticationSchemes = OneTimeTokenAuthenticationHandler.DefaultScheme)]
    [HttpGet("File/{uid:guid}")]
    public async Task<FileResult> GetFileAsync(
        [FromRoute] Guid uid,
        [FromServices] GetSecretFile.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new GetSecretFileRequest(uid);
        var response = await handler.HandleAsync(request, cancellationToken);
        return File(response.Stream, response.ContentType, response.Name);
    }

    [HttpGet("{uid:guid}")]
    public async Task<GetSecretResponse> GetSecretAsync(
        [FromRoute] Guid uid,
        [FromServices] GetSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new GetSecretRequest(uid);
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("{**path}")]
    public async Task<GetSecretValueResponse> GetSecretValueAsync(
        [FromRoute] string path,
        [FromServices] GetSecretValue.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new GetSecretValueRequest(path);
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<SecretListItem>> ListSecretsAsync(
        [FromQuery] SecretListRequest request,
        [FromServices] SecretList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromMultipartJson] UpdateSecretRequest request,
        [FromForm] IFormFileCollection files,
        [FromServices] UpdateSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request with { Files = files }, cancellationToken);
    }
}
