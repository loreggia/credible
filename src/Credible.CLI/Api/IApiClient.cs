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
    /// Downloads the file of a file secret into <paramref name="destination"/>.
    /// </summary>
    /// <param name="secretUid">The file secret.</param>
    /// <param name="environment">The environment whose file is downloaded, or null for the default file.</param>
    /// <param name="destination">Where the file's content is written.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task DownloadSecretFileAsync(
        Guid secretUid,
        string? environment,
        Stream destination,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// The environments, in their sort order.
    /// </summary>
    Task<IReadOnlyList<EnvironmentListItem>> GetEnvironmentsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The folders the client can read.
    /// </summary>
    Task<IReadOnlyList<FolderListItem>> GetFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the value of a secret by its path.
    /// </summary>
    /// <param name="path">The secret's path.</param>
    /// <param name="environment">The environment whose value is read, or null for the default value.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<GetSecretValueResponse> GetSecretValueAsync(
        string path,
        string? environment,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<SecretListItem>> GetSecretsAsync(Guid folderUid, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the transforms the client can read, with their paths.
    /// </summary>
    /// <param name="folder">Only the transforms in this folder and its subfolders, by path; null for all.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<TransformListItem>> GetTransformsAsync(
        string? folder = null,
        CancellationToken cancellationToken = default
    );

    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);
}
