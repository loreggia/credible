using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Api;

public interface IApiClient
{
    Uri? BaseAddress { get; }

    Task<ExecuteTransformResponse> ExecuteTransformAsync(
        ExecuteTransformRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Downloads the content of a secret file into <paramref name="destination"/>.
    /// </summary>
    Task DownloadSecretFileAsync(Guid fileUid, Stream destination, CancellationToken cancellationToken = default);

    /// <summary>
    /// The environments, in their sort order.
    /// </summary>
    Task<IReadOnlyList<EnvironmentListItem>> GetEnvironmentsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The folders the client can read.
    /// </summary>
    Task<IReadOnlyList<FolderListItem>> GetFoldersAsync(CancellationToken cancellationToken = default);

    Task<GetSecretResponse> GetSecretAsync(Guid uid, CancellationToken cancellationToken = default);

    Task<GetSecretValueResponse> GetSecretValueAsync(string path, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SecretListItem>> GetSecretsAsync(Guid folderUid, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TransformListItem>> GetTransformsAsync(CancellationToken cancellationToken = default);

    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);
}
