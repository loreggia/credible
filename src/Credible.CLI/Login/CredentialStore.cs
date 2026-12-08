using System.Security.Cryptography;
using System.Text.Json;

namespace Credible.CLI.Login;

/// <summary>
/// The logins of <c>credible login</c> in <c>credentials.json</c> (<see cref="ConfigDirectory"/>), one per server, so a
/// refresh token is only ever sent to the server that issued it. On Windows the file is encrypted for the current user
/// (DPAPI); elsewhere only the current user can read it (mode 0600).
/// </summary>
public interface ICredentialStore
{
    /// <summary>
    /// The login for the server, or null.
    /// </summary>
    StoredLogin? Get(string server);

    /// <summary>
    /// Changes the login for the server while no other command (in this or another process) changes the logins, so
    /// a refresh token used by one of them isn't used again by another, and no one's change is lost.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="update">
    /// Gets the current login (or null) and returns the new one, or null to remove it; its result is only written when
    /// it isn't the same object.
    /// </param>
    /// <param name="cancellationToken">Cancels the wait for the other commands; the change is written once made.</param>
    /// <returns>The login for the server after the change.</returns>
    Task<StoredLogin?> UpdateAsync(
        string server,
        Func<StoredLogin?, Task<StoredLogin?>> update,
        CancellationToken cancellationToken
    );
}

public static class CredentialStoreExtensions
{
    /// <summary>
    /// Stores the login for the server, and returns the one it replaced, or null.
    /// </summary>
    public static Task<StoredLogin?> SetAsync(
        this ICredentialStore store,
        string server,
        StoredLogin login,
        CancellationToken cancellationToken
    ) => ReplaceAsync(store, server, login, cancellationToken);

    /// <summary>
    /// Removes the login for the server, and returns it, or null if there was none.
    /// </summary>
    public static Task<StoredLogin?> RemoveAsync(
        this ICredentialStore store,
        string server,
        CancellationToken cancellationToken
    ) => ReplaceAsync(store, server, null, cancellationToken);

    private static async Task<StoredLogin?> ReplaceAsync(
        ICredentialStore store,
        string server,
        StoredLogin? login,
        CancellationToken cancellationToken
    )
    {
        StoredLogin? previous = null;
        await store.UpdateAsync(
            server,
            current =>
            {
                previous = current;
                return Task.FromResult(login);
            },
            cancellationToken
        );
        return previous;
    }
}

/// <summary>
/// The content of <c>credentials.json</c>.
/// </summary>
public sealed class StoredCredentials
{
    public const string FileName = "credentials.json";

    /// <summary>
    /// The logins by server (<see cref="CredentialStore.GetKey"/>).
    /// </summary>
    public Dictionary<string, StoredLogin> Servers { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>
/// A user's login on a server.
/// </summary>
public sealed class StoredLogin
{
    public required string RefreshToken { get; set; }

    /// <summary>
    /// The last access token, reused by the following commands until shortly before it expires.
    /// </summary>
    public string? AccessToken { get; set; }

    public DateTimeOffset? AccessTokenExpiresAt { get; set; }
}

public sealed class CredentialStore : ICredentialStore
{
    /// <summary>
    /// Ties the DPAPI encryption to this file, so the blob can't be passed to another application as its own data.
    /// </summary>
    private static readonly byte[] Entropy = "Credible.CLI.Credentials.v1"u8.ToArray();

    private readonly ICliEnvironment _environment;

    public CredentialStore(ICliEnvironment environment)
    {
        _environment = environment;
    }

    private string FilePath => Path.Combine(ConfigDirectory.Get(_environment), StoredCredentials.FileName);

    /// <summary>
    /// The key of a server's login: its URL without a trailing slash, e.g. <c>https://credible.example.com</c>.
    /// </summary>
    public static string GetKey(string server)
    {
        if (!Uri.TryCreate(server, UriKind.Absolute, out var uri))
        {
            return server.TrimEnd('/');
        }

        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    public StoredLogin? Get(string server) => Read().Servers.GetValueOrDefault(GetKey(server));

    /// <summary>
    /// Whether two server URLs are the same server, i.e. have the same login (<see cref="GetKey"/>).
    /// </summary>
    public static bool IsSameServer(string? a, string? b) => a != null && b != null && GetKey(a) == GetKey(b);

    public async Task<StoredLogin?> UpdateAsync(
        string server,
        Func<StoredLogin?, Task<StoredLogin?>> update,
        CancellationToken cancellationToken
    )
    {
        await using var fileLock = await FileLock.AcquireAsync(FilePath, cancellationToken);

        // read again under the lock: another command may have changed the logins since
        var credentials = Read();
        var key = GetKey(server);
        var current = credentials.Servers.GetValueOrDefault(key);
        var updated = await update(current);
        if (ReferenceEquals(updated, current))
        {
            return current;
        }

        if (updated == null)
        {
            credentials.Servers.Remove(key);
        }
        else
        {
            credentials.Servers[key] = updated;
        }

        // written even if the command is cancelled now: the server may already have replaced the refresh token
        await WriteAsync(credentials, CancellationToken.None);
        return updated;
    }

    private StoredCredentials Read()
    {
        var path = FilePath;
        if (!File.Exists(path))
        {
            return new StoredCredentials();
        }

        try
        {
            var content = PrivateFile.ReadAllBytes(path);
            if (OperatingSystem.IsWindows())
            {
                content = ProtectedData.Unprotect(content, Entropy, DataProtectionScope.CurrentUser);
            }

            var credentials = JsonSerializer.Deserialize(content, LoginJsonContext.Default.StoredCredentials)
                ?? new StoredCredentials();
            credentials.Servers = new Dictionary<string, StoredLogin>(credentials.Servers, StringComparer.Ordinal);
            return credentials;
        }
        catch (FileNotFoundException)
        {
            return new StoredCredentials();
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException)
        {
            // e.g. copied from another user or machine: the logins are lost, not the profiles
            throw new CliException(
                Globals.ExitCodes.AuthenticationFailed,
                logMessage: true,
                $"The stored logins in {path} can't be read ({ex.Message}); delete the file and run "
                    + $"`credible {Globals.Commands.Login}` again."
            );
        }
    }

    private async Task WriteAsync(StoredCredentials credentials, CancellationToken cancellationToken)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(credentials, LoginJsonContext.Default.StoredCredentials);
        if (OperatingSystem.IsWindows())
        {
            content = ProtectedData.Protect(content, Entropy, DataProtectionScope.CurrentUser);
        }

        await PrivateFile.WriteAsync(FilePath, content, cancellationToken);
    }
}
