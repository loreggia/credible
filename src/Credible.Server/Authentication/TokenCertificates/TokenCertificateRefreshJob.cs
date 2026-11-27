using Quartz;

namespace Credible.Server.Authentication.TokenCertificates;

/// <summary>
/// Refreshes the generated token certificates regularly: generates the next ones in time, and loads the ones generated
/// by other instances.
/// </summary>
public class TokenCertificateRefreshJob : IJob
{
    private readonly TokenCertificateStore _store;

    /// <summary>
    /// Creates the job.
    /// </summary>
    /// <param name="store">The generated certificates.</param>
    public TokenCertificateRefreshJob(TokenCertificateStore store)
    {
        _store = store;
    }

    /// <summary>
    /// How often the job runs; much shorter than <see cref="TokenCertificateStore.ActivationDelay"/>.
    /// </summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromHours(1);

    public static JobKey Key { get; } = new(nameof(TokenCertificateRefreshJob), "Credible");

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        await _store.RefreshAsync(cancellationToken);
    }
}
