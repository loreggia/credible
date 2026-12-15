using System.Text.Json;
using Credible.CLI.Commands;
using Credible.CLI.Login;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Update;

/// <summary>
/// Tells the user after a command when a newer release of the CLI exists. It looks at most once a day
/// (<see cref="IUpdateState"/>), while the command runs, and only when someone is likely to read it: not in CI, not in
/// the Docker image, not when stderr is redirected, and not when it's turned off (<c>CREDIBLE_NO_UPDATE_CHECK</c>, or
/// <c>"updateCheck": false</c> in <c>config.json</c>). It never fails the command, and waits for the lookup at most
/// <see cref="WaitAfterCommand"/> after it.
/// </summary>
public sealed class UpdateNotifier
{
    /// <summary>
    /// The environment variable that turns the hint off.
    /// </summary>
    public const string DisableVariable = "CREDIBLE_NO_UPDATE_CHECK";

    public static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// How long the lookup may take in all.
    /// </summary>
    public static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long a finished command waits for a lookup that's still running; after that, the next day's tries again.
    /// </summary>
    public static readonly TimeSpan WaitAfterCommand = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long a cancelled lookup may take to end.
    /// </summary>
    private static readonly TimeSpan CancelGracePeriod = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// The exit code of a command cancelled with Ctrl+C (System.CommandLine's, as in POSIX shells).
    /// </summary>
    private const int CancelledExitCode = 130;

    /// <summary>
    /// The exit code of a process on Windows that Ctrl+C ended (STATUS_CONTROL_C_EXIT), which <c>run</c> passes on.
    /// </summary>
    private const int WindowsCancelledExitCode = unchecked((int)0xC000013A);

    private readonly ICliEnvironment _environment;
    private readonly IInstallation _installation;
    private readonly ILogger<UpdateNotifier> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IUpdateState _state;
    private readonly TimeProvider _timeProvider;

    public UpdateNotifier(
        IServiceProvider serviceProvider,
        IInstallation installation,
        IUpdateState state,
        ICliEnvironment environment,
        TimeProvider timeProvider,
        ILogger<UpdateNotifier> logger
    )
    {
        _serviceProvider = serviceProvider;
        _installation = installation;
        _state = state;
        _environment = environment;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Runs the command, looking for a newer release meanwhile if it's time to, and shows the hint after it.
    /// </summary>
    public async Task<int> RunAsync(Command command, Func<Task<int>> invoke)
    {
        UpdateCheckState? state = null;
        try
        {
            if (IsEnabled(command))
            {
                state = _state.Read();
            }
        }
        catch (Exception ex)
        {
            // e.g. an invalid CREDIBLE_CONFIG_DIR: no hint then, but the command runs (and reports it if it needs it)
            _logger.LogDebug("The update check is off: {error}", ex.Message);
        }

        if (state == null)
        {
            return await invoke();
        }

        using var lookupCancellation = new CancellationTokenSource(LookupTimeout);
        Task<CliVersion?>? lookup = null;
        var sinceCheck = state.CheckedAt is { } checkedAt ? _timeProvider.GetUtcNow() - checkedAt : (TimeSpan?)null;
        // also when the last check is in the future, i.e. the clock was set back
        if (sinceCheck is not { } elapsed || elapsed >= CheckInterval || elapsed < TimeSpan.Zero)
        {
            lookup = LookUpAsync(lookupCancellation.Token);
        }

        int result;
        try
        {
            result = await invoke();
        }
        catch
        {
            await CancelAsync(lookup, lookupCancellation);
            throw;
        }

        // the user pressed Ctrl+C: no waiting, no hint
        if (result is CancelledExitCode or WindowsCancelledExitCode)
        {
            await CancelAsync(lookup, lookupCancellation);
            return result;
        }

        CliVersion.TryParse(state.LatestVersion, out var latest);
        if (lookup != null)
        {
            if (await Task.WhenAny(lookup, Task.Delay(WaitAfterCommand)) == lookup)
            {
                latest = await lookup ?? latest;
            }
            else
            {
                await CancelAsync(lookup, lookupCancellation);
            }
        }

        if (latest != null && latest > _installation.Version)
        {
            _logger.LogInformation(
                "credible {latest} is available (installed: {current}). Run `credible {command}` to install it.",
                latest,
                _installation.Version,
                Globals.Commands.Update
            );
        }

        return result;
    }

    /// <summary>
    /// Cancels a lookup that's still running and gives it a moment to end, so it doesn't leave a half-written
    /// <c>update-check.json</c> behind when the process exits.
    /// </summary>
    private static async Task CancelAsync(Task<CliVersion?>? lookup, CancellationTokenSource cancellation)
    {
        if (lookup == null || lookup.IsCompleted)
        {
            return;
        }

        await cancellation.CancelAsync();
        await Task.WhenAny(lookup, Task.Delay(CancelGracePeriod));
    }

    private bool IsEnabled(Command command) =>
        command is not UpdateCommand
        && _installation.ExecutablePath != null
        && !_environment.IsErrorRedirected
        && !UpdateEnvironment.IsSet(_environment.GetEnvironmentVariable(DisableVariable))
        && !UpdateEnvironment.IsCi(_environment)
        && !UpdateEnvironment.IsContainerImage(_environment)
        && IsEnabledInConfig();

    /// <summary>
    /// Whether <c>config.json</c> doesn't turn the hint off; a file that can't be read doesn't (the command that reads
    /// the profiles reports it).
    /// </summary>
    private bool IsEnabledInConfig()
    {
        try
        {
            var path = Path.Combine(ConfigDirectory.Get(_environment), UserConfig.FileName);
            if (!File.Exists(path))
            {
                return true;
            }

            var config = JsonSerializer.Deserialize(
                PrivateFile.ReadAllBytes(path),
                LoginJsonContext.Default.UserConfig
            );
            return config?.UpdateCheck != false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return true;
        }
    }

    private async Task<CliVersion?> LookUpAsync(CancellationToken cancellationToken)
    {
        try
        {
            // first, so a lookup that fails or doesn't finish isn't repeated by every command of the day
            await _state.SaveAttemptAsync(cancellationToken);
            var latest = await _serviceProvider
                .GetRequiredService<IReleaseSource>()
                .GetLatestVersionAsync(cancellationToken);
            await _state.SaveAsync(latest, cancellationToken);
            return latest;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("The update check failed: {error}", ex.Message);
            return null;
        }
    }
}
