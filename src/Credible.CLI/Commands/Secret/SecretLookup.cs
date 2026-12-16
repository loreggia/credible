using Credible.CLI.Api;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Finds a secret by its path in the list of its folder, without reading its value: that would fail for a revoked
/// or expired value, which can still be unrevoked, renamed or deleted.
/// </summary>
public static class SecretLookup
{
    /// <summary>
    /// Finds a secret by its full path.
    /// </summary>
    /// <param name="apiClient">The API client.</param>
    /// <param name="path">The secret's full path, e.g. <c>Apps/Db</c>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The secret's uid.</returns>
    /// <exception cref="CliException">The folder (<see cref="Globals.ExitCodes.FolderNotFound"/>) or the secret
    /// (<see cref="Globals.ExitCodes.SecretNotFound"/>) doesn't exist or can't be read.</exception>
    public static async Task<Guid> FindAsync(IApiClient apiClient, string path, CancellationToken cancellationToken)
    {
        var separator = path.LastIndexOf('/');
        if (separator <= 0)
        {
            throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                true,
                $"A secret is in a folder: give its path, e.g. 'Apps/Db', not '{path}'."
            );
        }

        var folderPath = path[..separator];
        var name = path[(separator + 1)..];
        var folders = new FolderPaths(await apiClient.GetFoldersAsync(cancellationToken));
        if (folders.Find(folderPath) is not { } folderUid || !folders.IsAccessible(folderUid))
        {
            throw new CliException(
                Globals.ExitCodes.FolderNotFound,
                true,
                $"The folder {folderPath} does not exist or can't be read."
            );
        }

        var secret = (await apiClient.GetSecretsAsync(folderUid, cancellationToken)).FirstOrDefault(s =>
            string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)
        );
        return secret?.Uid
            ?? throw new CliException(Globals.ExitCodes.SecretNotFound, true, $"The secret {path} does not exist.");
    }
}
