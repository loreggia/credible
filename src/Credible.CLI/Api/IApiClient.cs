using Credible.Shared.Models.Connection;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Search;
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
    /// <param name="version">A version of the file instead of the current one, or null.</param>
    /// <param name="destination">Where the file's content is written.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task DownloadSecretFileAsync(
        Guid secretUid,
        string? environment,
        int? version,
        Stream destination,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Searches what the client can read, see <see cref="Credible.Shared.Models.Search.SearchQueryParser"/>.
    /// </summary>
    /// <param name="query">The query, e.g. <c>is:expiring env:production</c>.</param>
    /// <param name="take">The most results per type.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<SearchResponse> SearchAsync(string query, int take, CancellationToken cancellationToken = default);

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
    /// <param name="version">A version of the value instead of the current one, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<GetSecretValueResponse> GetSecretValueAsync(
        string path,
        string? environment,
        int? version = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Reads the values of several secrets at once; a secret that can't be read has an error instead of a value.
    /// </summary>
    /// <param name="request">The secrets and the environment.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<GetSecretValuesResponse> GetSecretValuesAsync(
        GetSecretValuesRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Lists the versions of a secret's value, newest first, without the values.
    /// </summary>
    /// <param name="secretUid">The secret.</param>
    /// <param name="environment">The environment whose versions are listed, or null for the default value's.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<SecretVersionListItem>> GetSecretVersionsAsync(
        Guid secretUid,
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

    /// <summary>
    /// Sets one value of a secret by its path, creating the secret if the request allows it.
    /// </summary>
    /// <param name="request">The path, the value and how to create a missing secret.</param>
    /// <param name="file">The file of a file secret, or null for a value.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<SetSecretValueResponse> SetSecretValueAsync(
        SetSecretValueRequest request,
        SecretFileUpload? file,
        CancellationToken cancellationToken = default
    );

    Task DeleteSecretAsync(Guid secretUid, CancellationToken cancellationToken = default);

    Task MoveSecretAsync(MoveSecretRequest request, CancellationToken cancellationToken = default);

    Task RevokeSecretAsync(RevokeSecretValueRequest request, CancellationToken cancellationToken = default);

    Task UnrevokeSecretAsync(UnrevokeSecretValueRequest request, CancellationToken cancellationToken = default);

    Task<CreateFolderResponse> CreateFolderAsync(
        CreateFolderRequest request,
        CancellationToken cancellationToken = default
    );

    Task UpdateFolderAsync(UpdateFolderRequest request, CancellationToken cancellationToken = default);

    Task DeleteFolderAsync(Guid folderUid, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the secrets and transforms of a folder (not of its subfolders).
    /// </summary>
    /// <param name="folderUid">The folder.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<long> CountFolderItemsAsync(Guid folderUid, CancellationToken cancellationToken = default);

    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Who the CLI is authenticated as: the signed-in user or the client.
    /// </summary>
    Task<ConnectionIdentityResponse> GetIdentityAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// A file to upload as the value of a file secret.
/// </summary>
/// <param name="FileName">The file's name, without a path.</param>
/// <param name="ContentType">The file's content type.</param>
/// <param name="Content">The file's content.</param>
public sealed record SecretFileUpload(string FileName, string ContentType, byte[] Content);
