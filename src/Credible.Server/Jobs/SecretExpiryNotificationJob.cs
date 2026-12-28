using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quartz;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Jobs;

/// <summary>
/// Mails that secret values expire soon (within <see cref="SecretsOptions.ExpiryWarningDays"/>) and that they have
/// expired: to <see cref="SecretsOptions.ExpiryNotificationRecipients"/> if set, else to the users with Write on the
/// secret's folder. Each mail is sent once per value (see <see cref="SecretValueEntity.ExpiryNotice"/>); a value whose
/// expiry changes is mailed again. Revoked values aren't mailed.
/// </summary>
public partial class SecretExpiryNotificationJob : IJob
{
    private readonly IOptions<AuthenticationOptions> _authenticationOptions;
    private readonly ApplicationDbContext _dbContext;
    private readonly IEmailSender _emailSender;
    private readonly SecretExpiries _expiries;
    private readonly IFolderService _folderService;
    private readonly ILogger<SecretExpiryNotificationJob> _logger;
    private readonly IOptionsMonitor<SecretsOptions> _options;

    public SecretExpiryNotificationJob(
        ApplicationDbContext dbContext,
        IFolderService folderService,
        IEmailSender emailSender,
        SecretExpiries expiries,
        IOptionsMonitor<SecretsOptions> options,
        IOptions<AuthenticationOptions> authenticationOptions,
        ILogger<SecretExpiryNotificationJob> logger
    )
    {
        _dbContext = dbContext;
        _folderService = folderService;
        _emailSender = emailSender;
        _expiries = expiries;
        _options = options;
        _authenticationOptions = authenticationOptions;
        _logger = logger;
    }

    public static TimeSpan Interval { get; } = TimeSpan.FromDays(1);

    public static JobKey Key { get; } = new JobKey(nameof(SecretExpiryNotificationJob), "Credible");

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        await NotifyAsync(cancellationToken);
    }

    /// <summary>
    /// Sends the mails that are due.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of values a mail was sent for.</returns>
    public async Task<int> NotifyAsync(CancellationToken cancellationToken = default)
    {
        // few values expire, so they're compared in memory (SQLite can't compare its stored offsets)
        var values = await _dbContext
            .SecretValues.Include(v => v.Secret)
                .ThenInclude(s => s.Folder)
            .Include(v => v.Environment)
            .Where(v => v.ExpiresAt != null && v.RevokedAt == null && v.ExpiryNotice != SecretExpiryNotice.Expired)
            .ToListAsync(cancellationToken);

        var now = _expiries.Now;
        var limit = _expiries.WarningLimit;
        var sent = 0;
        foreach (var value in values)
        {
            var notice =
                value.ExpiresAt <= now ? SecretExpiryNotice.Expired
                : value.ExpiresAt <= limit ? SecretExpiryNotice.Warning
                : SecretExpiryNotice.None;
            if (notice <= value.ExpiryNotice)
            {
                continue;
            }

            var folder = await _folderService.GetFolderTreeAsync(value.Secret.Folder.Uid, cancellationToken);
            var path = folder?.GetItemPath(value.Secret.Name) ?? value.Secret.Name;
            var recipients = await GetRecipientsAsync(folder, cancellationToken);
            if (recipients.Count == 0)
            {
                LogNoRecipients(path);
            }
            else if (!await TrySendAsync(recipients, path, value, now))
            {
                // tried again on the next run
                continue;
            }

            value.ExpiryNotice = notice;
            sent++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return sent;
    }

    private async Task<bool> TrySendAsync(
        IReadOnlyCollection<Recipient> recipients,
        string path,
        SecretValueEntity value,
        DateTimeOffset now
    )
    {
        // called for each recipient, in their language
        var createMessage = () =>
            SecretExpiryEmail.Create(
                path,
                value.Environment?.Name,
                _expiries.Of(value.ExpiresAt)!,
                now,
                _expiries.BlockExpired,
                GetSecretUrl(value.Secret),
                _options.CurrentValue.ExpiryNotificationRecipients.Length > 0
            );

        try
        {
            foreach (var recipient in recipients)
            {
                await _emailSender.SendAsync(recipient.Email, recipient.Language, createMessage);
            }

            return true;
        }
        catch (Exception ex)
        {
            LogSendFailed(ex, path);
            return false;
        }
    }

    /// <summary>
    /// The secret in the UI: its folder, with the secret open in its editor. Null if the
    /// <see cref="AuthenticationOptions.Authority"/> isn't an absolute URL.
    /// </summary>
    /// <param name="secret">The secret, with its folder.</param>
    private string? GetSecretUrl(SecretEntity secret)
    {
        if (!Uri.TryCreate(_authenticationOptions.Value.Authority, UriKind.Absolute, out var authority))
        {
            return null;
        }

        // the UI is served below the authority, which may have a path
        var root = new Uri(authority.AbsoluteUri.TrimEnd('/') + "/");
        var type = secret.Kind == SecretKind.File ? FolderItemType.File : FolderItemType.Value;
        return new Uri(root, $"secrets?folder={secret.Folder.Uid}&item={secret.Uid}&type={type}").AbsoluteUri;
    }

    /// <summary>
    /// The configured recipients, else the mail addresses of the users with Write on the folder or a folder above it,
    /// directly or through a group, with their languages.
    /// </summary>
    private async Task<IReadOnlyCollection<Recipient>> GetRecipientsAsync(
        Folder? folder,
        CancellationToken cancellationToken
    )
    {
        var configured = _options.CurrentValue.ExpiryNotificationRecipients;
        if (configured.Length > 0)
        {
            // the language of those that have an account
            var normalized = configured.Select(e => e.ToUpperInvariant()).ToList();
            var languages = await _dbContext
                .Users.Where(u => u.Language != null && normalized.Contains(u.NormalizedEmail!))
                .Select(u => new { u.NormalizedEmail, u.Language })
                .ToListAsync(cancellationToken);
            return configured
                .Select(e => new Recipient(
                    e,
                    languages.FirstOrDefault(l => l.NormalizedEmail == e.ToUpperInvariant())?.Language
                ))
                .ToList();
        }

        var userUids = new HashSet<Guid>();
        for (var current = folder; current != null; current = current.Parent)
        {
            foreach (var permission in current.Permissions)
            {
                if (permission.Level >= PermissionLevel.Write && permission.Type != PermissionType.Client)
                {
                    userUids.UnionWith(permission.UserUids);
                }
            }
        }

        if (userUids.Count == 0)
        {
            return [];
        }

        return await _dbContext
            .Users.Where(u => userUids.Contains(u.Uid) && u.Email != null)
            .Select(u => new Recipient(u.Email!, u.Language))
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Who gets a mail.
    /// </summary>
    /// <param name="Email">The address.</param>
    /// <param name="Language">The language of the account, or null for the default one.</param>
    private sealed record Recipient(string Email, string? Language);

    [LoggerMessage(LogLevel.Warning, "Nobody to mail about the expiry of {Path}: no user has Write on its folder.")]
    private partial void LogNoRecipients(string path);

    [LoggerMessage(LogLevel.Error, "The expiry mail for {Path} could not be sent.")]
    private partial void LogSendFailed(Exception exception, string path);
}
