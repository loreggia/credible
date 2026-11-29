using Credible.Server.Infrastructure.Configuration;
using Quartz;

namespace Credible.Server.Jobs;

/// <summary>
/// Reloads the runtime settings from the database, so changes saved by another instance take effect here too.
/// </summary>
public class RuntimeSettingsRefreshJob : IJob
{
    private readonly RuntimeSettingsLoader _loader;

    public RuntimeSettingsRefreshJob(RuntimeSettingsLoader loader)
    {
        _loader = loader;
    }

    /// <summary>
    /// How often the settings are reloaded.
    /// </summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromMinutes(1);

    public static JobKey Key { get; } = new JobKey(nameof(RuntimeSettingsRefreshJob), "Credible");

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        await _loader.LoadAsync(cancellationToken);
    }
}
