using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Transport;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Transport;

namespace Credible.Server.Features.Secrets;

public class SecretsController : ApiController
{
    [HttpPost]
    public async Task<CreateSecretResponse> CreateAsync(
        [FromMultipartJson] CreateSecretRequest request,
        [FromServices] CreateSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(
            request with
            {
                Files = await GetFilesAsync(cancellationToken),
            },
            cancellationToken
        );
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

    /// <summary>
    /// Downloads the file of a file secret for an environment. With a transport session the file is sealed
    /// (<see cref="TransportProtocol.SealedContentType"/>, with its content type packed inside).
    /// </summary>
    [SensitiveData]
    [HttpGet("File/{uid:guid}")]
    public async Task<FileResult> GetFileAsync(
        [FromRoute] Guid uid,
        [FromQuery] string? environment,
        [FromQuery] int? version,
        [FromServices] GetSecretFile.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new GetSecretFileRequest(uid, environment, version);
        var response = await handler.HandleAsync(request, cancellationToken);
        return TransportSessions.CurrentKey is not { } key
            ? File(response.Content, response.ContentType, response.Name)
            : File(
                SealedFiles.Seal(key, response.ContentType, response.Content),
                TransportProtocol.SealedContentType,
                response.Name
            );
    }

    /// <summary>
    /// Lists the values that have expired or expire soon, in the folders the caller may read.
    /// </summary>
    [HttpGet("Expiring")]
    public async Task<ListResponse<ExpiringSecretListItem>> GetExpiringAsync(
        [FromServices] ExpiringSecretList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(cancellationToken);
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

    /// <summary>
    /// Lists the versions of a secret's value for an environment, without the values.
    /// </summary>
    [HttpGet("{uid:guid}/Versions")]
    public async Task<ListResponse<SecretVersionListItem>> GetVersionsAsync(
        [FromRoute] Guid uid,
        [FromQuery] string? environment,
        [FromQuery] int? pageIndex,
        [FromQuery] int? pageSize,
        [FromServices] SecretVersionList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new SecretVersionListRequest(uid)
        {
            Environment = environment,
            PageIndex = pageIndex,
            PageSize = pageSize,
        };
        return await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Reads a version of a secret's value, which is recorded in the audit log.
    /// </summary>
    [HttpGet("{uid:guid}/Versions/{version:int}")]
    public async Task<GetSecretValueResponse> GetVersionAsync(
        [FromRoute] Guid uid,
        [FromRoute] int version,
        [FromQuery] string? environment,
        [FromServices] GetSecretVersion.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new GetSecretVersionRequest(uid, version, environment), cancellationToken);
    }

    /// <summary>
    /// Makes a version of a secret's value the current value again, as a new version.
    /// </summary>
    [HttpPost("{uid:guid}/Versions/{version:int}/Restore")]
    public async Task<RestoreSecretVersionResponse> RestoreVersionAsync(
        [FromRoute] Guid uid,
        [FromRoute] int version,
        [FromQuery] string? environment,
        [FromServices] RestoreSecretVersion.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new RestoreSecretVersionRequest(uid, version, environment), cancellationToken);
    }

    /// <summary>
    /// Revokes the current value of the secret's default or of one override.
    /// </summary>
    [HttpPost("{uid:guid}/Revoke")]
    public async Task RevokeAsync(
        [FromRoute] Guid uid,
        [FromBody] RevokeSecretValueRequest request,
        [FromServices] RevokeSecretValue.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.SecretUid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Undoes the revocation of the secret's default or of one override.
    /// </summary>
    [HttpPost("{uid:guid}/Unrevoke")]
    public async Task UnrevokeAsync(
        [FromRoute] Guid uid,
        [FromBody] UnrevokeSecretValueRequest request,
        [FromServices] UnrevokeSecretValue.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.SecretUid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Reads the values of several secrets by their paths, with an error item for each one that can't be read.
    /// </summary>
    [HttpPost("Values")]
    public async Task<GetSecretValuesResponse> GetSecretValuesAsync(
        [FromBody] GetSecretValuesRequest request,
        [FromServices] GetSecretValues.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Reads a secret's value by its path: the current value, or a version of it (recorded in the audit log).
    /// </summary>
    [HttpGet("{**path}")]
    public async Task<GetSecretValueResponse> GetSecretValueAsync(
        [FromRoute] string path,
        [FromQuery] string? environment,
        [FromQuery] int? version,
        [FromServices] GetSecretValue.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new GetSecretValueRequest(path, environment, version);
        var response = await handler.HandleAsync(request, cancellationToken);

        // for clients that only look at the headers, e.g. curl in a pipeline
        if (response.Expiry is { } expiry)
        {
            Response.Headers[ServerGlobals.Headers.ExpiresAt] = expiry.ExpiresAt.ToString("O");
            Response.Headers[ServerGlobals.Headers.Expired] = expiry.IsExpired ? "true" : "false";
        }

        return response;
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

    /// <summary>
    /// Sets one value of a secret by its path, creating the secret if it doesn't exist (see
    /// <see cref="SetSecretValueRequest"/>). The file of a file secret is uploaded in the part
    /// <see cref="SecretFileParts.Default"/>.
    /// </summary>
    [SensitiveData]
    [HttpPut("Value")]
    public async Task<SetSecretValueResponse> SetValueAsync(
        [FromMultipartJson] SetSecretValueRequest request,
        [FromServices] SetSecretValue.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(
            request with
            {
                Files = await GetFilesAsync(cancellationToken),
            },
            cancellationToken
        );
    }

    /// <summary>
    /// Moves a secret to another folder, renames it, or both.
    /// </summary>
    [HttpPost("{uid:guid}/Move")]
    public async Task MoveAsync(
        [FromRoute] Guid uid,
        [FromBody] MoveSecretRequest request,
        [FromServices] MoveSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromMultipartJson] UpdateSecretRequest request,
        [FromServices] UpdateSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request with { Files = await GetFilesAsync(cancellationToken) }, cancellationToken);
    }

    /// <summary>
    /// All the uploaded files. A file secret's files are in parts named after the default or an environment (see
    /// <see cref="SecretFileParts"/>), which binding an <see cref="IFormFileCollection"/> parameter would leave out: it
    /// only binds the files of the parts named like the parameter. Sealed files
    /// (<see cref="TransportProtocol.SealedContentType"/>) are opened with the transport session.
    /// </summary>
    private async Task<IFormFileCollection> GetFilesAsync(CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType)
        {
            return new FormFileCollection();
        }

        var files = (await Request.ReadFormAsync(cancellationToken)).Files;
        return await SealedFiles.OpenAsync(files, TransportSessions.CurrentKey, cancellationToken);
    }
}
