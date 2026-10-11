using Credible.Server.DataAccess;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace Credible.Server.Jobs;

public class OneTimeTokenCleanupJob : IJob
{
    private readonly ApplicationDbContext _dbContext;

    public OneTimeTokenCleanupJob(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public static JobKey Key { get; } = new JobKey(nameof(OneTimeTokenCleanupJob), "Credible");

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        var expiredTokens = await _dbContext
            .OneTimeTokens
            .Where(t => t.ExpiresAt < DateTimeOffset.Now)
            .ToListAsync(cancellationToken);

        _dbContext.OneTimeTokens.RemoveRange(expiredTokens);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
