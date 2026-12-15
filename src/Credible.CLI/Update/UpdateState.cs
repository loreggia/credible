using System.Text.Json;
using System.Text.Json.Serialization;
using Credible.CLI.Login;

namespace Credible.CLI.Update;

/// <summary>
/// When the CLI last looked for a newer release and what it found, in <c>update-check.json</c> in the
/// <see cref="ConfigDirectory"/>, so the update hint looks at most once a day (<see cref="UpdateNotifier"/>).
/// </summary>
public interface IUpdateState
{
    /// <summary>
    /// The stored state; empty if there's none or it can't be read.
    /// </summary>
    UpdateCheckState Read();

    /// <summary>
    /// Stores the latest version, found now.
    /// </summary>
    Task SaveAsync(CliVersion latestVersion, CancellationToken cancellationToken);

    /// <summary>
    /// Stores that the CLI looks now, keeping the latest version it found before, so a lookup that fails or doesn't
    /// finish isn't repeated before the next day.
    /// </summary>
    Task SaveAttemptAsync(CancellationToken cancellationToken);
}

public sealed class UpdateCheckState
{
    public const string FileName = "update-check.json";

    public DateTimeOffset? CheckedAt { get; set; }

    public string? LatestVersion { get; set; }
}

public sealed class UpdateState : IUpdateState
{
    private readonly ICliEnvironment _environment;
    private readonly TimeProvider _timeProvider;

    public UpdateState(ICliEnvironment environment, TimeProvider timeProvider)
    {
        _environment = environment;
        _timeProvider = timeProvider;
    }

    private string FilePath => Path.Combine(ConfigDirectory.Get(_environment), UpdateCheckState.FileName);

    public UpdateCheckState Read()
    {
        try
        {
            return JsonSerializer.Deserialize(
                PrivateFile.ReadAllBytes(FilePath),
                UpdateJsonContext.Default.UpdateCheckState
            ) ?? new UpdateCheckState();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new UpdateCheckState();
        }
    }

    public Task SaveAsync(CliVersion latestVersion, CancellationToken cancellationToken) =>
        WriteAsync(
            new UpdateCheckState { CheckedAt = _timeProvider.GetUtcNow(), LatestVersion = latestVersion.ToString() },
            cancellationToken
        );

    public Task SaveAttemptAsync(CancellationToken cancellationToken) =>
        WriteAsync(
            new UpdateCheckState { CheckedAt = _timeProvider.GetUtcNow(), LatestVersion = Read().LatestVersion },
            cancellationToken
        );

    private async Task WriteAsync(UpdateCheckState state, CancellationToken cancellationToken)
    {
        try
        {
            var content = JsonSerializer.SerializeToUtf8Bytes(state, UpdateJsonContext.Default.UpdateCheckState);
            await PrivateFile.WriteAsync(FilePath, content, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // only a hint: without the file the CLI looks again next time
        }
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(UpdateCheckState))]
internal sealed partial class UpdateJsonContext : JsonSerializerContext;
