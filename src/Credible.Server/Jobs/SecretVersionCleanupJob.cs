using Credible.Server.DataAccess;
using Credible.Server.Features.Secrets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quartz;

namespace Credible.Server.Jobs;

/// <summary>
/// Removes the oldest versions of the secrets' values, so each secret keeps at most
/// <see cref="SecretsOptions.MaxVersions"/> versions of its default value and of each override. The current value is
/// always the newest version, so it's kept.
/// </summary>
public class SecretVersionCleanupJob : IJob
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IOptionsMonitor<SecretsOptions> _options;

    public SecretVersionCleanupJob(ApplicationDbContext dbContext, IOptionsMonitor<SecretsOptions> options)
    {
        _dbContext = dbContext;
        _options = options;
    }

    public static TimeSpan Interval { get; } = TimeSpan.FromHours(1);

    public static JobKey Key { get; } = new JobKey(nameof(SecretVersionCleanupJob), "Credible");

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        await CleanupAsync(cancellationToken);
    }

    /// <summary>
    /// Removes the versions beyond the limit.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of versions that were removed.</returns>
    public async Task<int> CleanupAsync(CancellationToken cancellationToken = default)
    {
        var max = _options.CurrentValue.MaxVersions;
        if (max <= 0)
        {
            return 0;
        }

        // only the secrets and environments with too many versions are looked at one by one
        var groups = await _dbContext
            .SecretValueVersions.GroupBy(v => new { v.SecretId, v.EnvironmentId })
            .Where(g => g.Count() > max)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        var removed = 0;
        foreach (var group in groups)
        {
            var ids = await _dbContext
                .SecretValueVersions.Where(v => v.SecretId == group.SecretId && v.EnvironmentId == group.EnvironmentId)
                .OrderByDescending(v => v.Version)
                .Skip(max)
                .Select(v => v.Id)
                .ToListAsync(cancellationToken);

            removed += await _dbContext
                .SecretValueVersions.Where(v => ids.Contains(v.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        return removed;
    }
}
