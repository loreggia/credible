using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Api;

public interface IApiClient
{
    Uri? BaseAddress { get; }

    Task<ExecuteTransformResponse?> ExecuteTransformAsync(
        ExecuteTransformRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Downloads the content of a secret file into <paramref name="destination"/>.
    /// </summary>
    Task DownloadSecretFileAsync(Guid fileUid, Stream destination, CancellationToken cancellationToken = default);

    Task<GetSecretResponse?> GetSecretAsync(Guid uid, CancellationToken cancellationToken = default);

    Task<GetSecretValueResponse?> GetSecretValueAsync(string path, CancellationToken cancellationToken = default);

    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);
}
