using System.CommandLine;
using System.Net;
using Credible.CLI.Api;
using Credible.CLI.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace Credible.CLI.Tests.Infrastructure;

public class CliCommandActionTests
{
    public static IEnumerable<Func<(Exception, int)>> Errors()
    {
        yield return () =>
            (new CliException(Globals.ExitCodes.AuthenticationFailed), Globals.ExitCodes.AuthenticationFailed);
        yield return () =>
            (new ApiRequestException(HttpStatusCode.Unauthorized, null), Globals.ExitCodes.AuthenticationFailed);
        yield return () =>
            (new ApiRequestException(HttpStatusCode.Forbidden, null), Globals.ExitCodes.PermissionDenied);
        yield return () => (new ApiRequestException(HttpStatusCode.NotFound, "gone"), NotFoundExitCode);
        yield return () =>
            (new ApiRequestException(HttpStatusCode.BadRequest, "invalid"), Globals.ExitCodes.RequestFailed);
        yield return () =>
            (new ApiRequestException(HttpStatusCode.InternalServerError, null), Globals.ExitCodes.RequestFailed);
        yield return () => (new HttpRequestException("refused"), Globals.ExitCodes.ConnectionFailed);
        yield return () => (new TaskCanceledException("timeout"), Globals.ExitCodes.ConnectionFailed);
        yield return () => (new InvalidOperationException("bug"), Globals.ExitCodes.UnknownError);
    }

    private const int NotFoundExitCode = 99;

    [Test]
    [MethodDataSource(nameof(Errors))]
    public async Task MapsErrorsToExitCodes(Exception exception, int expected)
    {
        var action = new ThrowingAction(exception);

        var result = await action.InvokeAsync(new RootCommand().Parse(""), CancellationToken.None);

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task Cancellation_IsNotSwallowed()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var action = new ThrowingAction(new TaskCanceledException());

        await Assert
            .That(() => action.InvokeAsync(new RootCommand().Parse(""), cts.Token))
            .Throws<TaskCanceledException>();
    }

    private sealed class ThrowingAction : CliCommandAction
    {
        private readonly Exception _exception;

        public ThrowingAction(Exception exception)
            : base(NullLogger.Instance)
        {
            _exception = exception;
        }

        protected override int NotFoundExitCode => CliCommandActionTests.NotFoundExitCode;

        protected override Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken cancellationToken) =>
            throw _exception;
    }
}
