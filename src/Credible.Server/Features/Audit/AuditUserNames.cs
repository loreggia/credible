using Credible.Server.DataAccess;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Audit;

/// <summary>
/// Finds the users and clients of the audit log, which stores them by their ID: the uid of a user, the client ID of a
/// client, or <see cref="AuditEntities.SystemUserId"/> for the server itself.
/// </summary>
internal static class AuditUserNames
{
    /// <summary>
    /// The table of the tokens, whose entries the audit log leaves out: one is recorded on every login.
    /// </summary>
    public const string TokenTable = "OpenIddictTokens";

    /// <summary>
    /// Gets the IDs of the users whose email and the clients whose name contain <paramref name="filter" />, and the
    /// ID of the server itself if <c>System</c> contains it.
    /// </summary>
    public static async Task<List<string>> FindIdsAsync(
        ApplicationDbContext dbContext,
        string? filter,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrEmpty(filter))
        {
            return [];
        }

        var value = filter.ToLower();
        var userIds = await dbContext
            .Users.Where(u => u.Email != null && u.Email.ToLower().Contains(value))
            .Select(u => u.Uid)
            .ToListAsync(cancellationToken);
        var clientIds = await dbContext
            .Set<OpenIddictEntityFrameworkCoreApplication>()
            .Where(a => a.ClientId != null && a.DisplayName != null && a.DisplayName.ToLower().Contains(value))
            .Select(a => a.ClientId!)
            .ToListAsync(cancellationToken);

        List<string> ids = [.. userIds.Select(u => u.ToString()), .. clientIds];
        if (AuditEntities.SystemUserName.Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            ids.Add(AuditEntities.SystemUserId);
        }

        return ids;
    }

    /// <summary>
    /// Gets the email of each user and the name of each client among <paramref name="ids" />, and <c>System</c> for
    /// the server itself. IDs of users and clients that no longer exist are left out.
    /// </summary>
    public static async Task<Dictionary<string, string>> GetNamesAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<string> ids,
        CancellationToken cancellationToken
    )
    {
        var uids = ids.Select(id => Guid.TryParse(id, out var uid) ? uid : (Guid?)null).OfType<Guid>().ToList();
        var users = await dbContext
            .Users.Where(u => uids.Contains(u.Uid) && u.Email != null)
            .Select(u => new { u.Uid, u.Email })
            .ToListAsync(cancellationToken);
        var clients = await dbContext
            .Set<OpenIddictEntityFrameworkCoreApplication>()
            .Where(a => a.ClientId != null && ids.Contains(a.ClientId) && a.DisplayName != null)
            .Select(a => new { a.ClientId, a.DisplayName })
            .ToListAsync(cancellationToken);

        var names = new Dictionary<string, string>();
        if (ids.Contains(AuditEntities.SystemUserId))
        {
            names[AuditEntities.SystemUserId] = AuditEntities.SystemUserName;
        }

        foreach (var client in clients)
        {
            names[client.ClientId!] = client.DisplayName!;
        }

        foreach (var user in users)
        {
            names[user.Uid.ToString()] = user.Email!;
        }

        return names;
    }
}
