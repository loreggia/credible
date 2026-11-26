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
        // a parameter instead of DateTimeOffset.Now in the query: SQLite stores DateTimeOffset converted to a number
        // and can't translate the function call
        var now = DateTimeOffset.Now;
        var expiredTokens = await _dbContext.OneTimeTokens.Where(t => t.ExpiresAt < now).ToListAsync(cancellationToken);

        _dbContext.OneTimeTokens.RemoveRange(expiredTokens);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
