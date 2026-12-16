using System.Net;
using Credible.CLI.Api;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// Base class for command actions: handles every error the same way and maps it to an exit code (see
/// <see cref="Globals.ExitCodes"/>), so commands only implement the successful path.
/// </summary>
public abstract class CliCommandAction : AsynchronousCommandLineAction
{
    private readonly ILogger _logger;

    protected CliCommandAction(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// The exit code when the server responds with 404, i.e. what the command asked for doesn't exist.
    /// </summary>
    protected virtual int NotFoundExitCode => Globals.ExitCodes.UnknownError;

    /// <summary>
    /// The exit code for a 404 response, by default <see cref="NotFoundExitCode"/>; for commands whose 404 can mean
    /// different things, e.g. a missing folder or a missing secret.
    /// </summary>
    /// <param name="exception">The 404 response.</param>
    protected virtual int GetNotFoundExitCode(ApiRequestException exception) => NotFoundExitCode;

    public sealed override async Task<int> InvokeAsync(
        ParseResult parseResult,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return await ExecuteAsync(parseResult, cancellationToken);
        }
        catch (CliException ex)
        {
            // the code that threw it has already logged the details
            if (ex.LogMessage && !string.IsNullOrEmpty(ex.Message))
            {
                _logger.LogError("{error}", ex.Message);
            }
            return ex.ExitCode;
        }
        catch (ApiRequestException ex)
        {
            switch (ex.StatusCode)
            {
                case HttpStatusCode.Unauthorized:
                    _logger.LogError("Authentication failed: {error}", ex.Message);
                    break;
                case HttpStatusCode.Forbidden:
                    _logger.LogError("Permission denied: {error}", ex.Message);
                    break;
                default:
                    _logger.LogError("{error}", ex.Message);
                    break;
            }
            return ex.StatusCode == HttpStatusCode.NotFound ? GetNotFoundExitCode(ex) : GetExitCode(ex.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            // no response at all (DNS, refused connection, TLS, ...)
            _logger.LogError("Could not connect to the server: {error}", ex.Message);
            _logger.LogDebug(ex, "Connection exception.");
            return Globals.ExitCodes.ConnectionFailed;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError("The server did not respond in time.");
            _logger.LogDebug(ex, "Timeout exception.");
            return Globals.ExitCodes.ConnectionFailed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError("Unexpected error: {error}", ex.Message);
            _logger.LogDebug(ex, "Unexpected exception.");
            return Globals.ExitCodes.UnknownError;
        }
    }

    protected abstract Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken cancellationToken);

    private int GetExitCode(HttpStatusCode statusCode) =>
        statusCode switch
        {
            HttpStatusCode.Unauthorized => Globals.ExitCodes.AuthenticationFailed,
            HttpStatusCode.Forbidden => Globals.ExitCodes.PermissionDenied,
            HttpStatusCode.NotFound => NotFoundExitCode,
            // a revoked secret value
            HttpStatusCode.Gone => Globals.ExitCodes.SecretRevoked,
            HttpStatusCode.Conflict => Globals.ExitCodes.Conflict,
            _ => Globals.ExitCodes.RequestFailed,
        };
}
