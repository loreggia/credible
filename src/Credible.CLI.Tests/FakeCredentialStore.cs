using Credible.CLI.Login;

namespace Credible.CLI.Tests;

/// <summary>
/// The stored logins in memory.
/// </summary>
public sealed class FakeCredentialStore : ICredentialStore
{
    public Dictionary<string, StoredLogin> Logins { get; } = new();

    public StoredLogin? Get(string server) => Logins.GetValueOrDefault(CredentialStore.GetKey(server));

    /// <summary>
    /// How often the logins were written.
    /// </summary>
    public int Writes { get; private set; }

    /// <summary>
    /// Runs when an update has the lock, before it reads the logins: what another command changed meanwhile.
    /// </summary>
    public Action? BeforeUpdate { get; set; }

    public async Task<StoredLogin?> UpdateAsync(
        string server,
        Func<StoredLogin?, Task<StoredLogin?>> update,
        CancellationToken cancellationToken
    )
    {
        BeforeUpdate?.Invoke();
        var key = CredentialStore.GetKey(server);
        var current = Logins.GetValueOrDefault(key);
        var updated = await update(current);
        // like the real store: written only when changed
        if (ReferenceEquals(updated, current))
        {
            return current;
        }

        if (updated == null)
        {
            Logins.Remove(key);
        }
        else
        {
            Logins[key] = updated;
        }

        Writes++;
        return updated;
    }
}
