using Credible.CLI.Api;

namespace Credible.CLI.Commands;

public sealed class TestConnectionCommand : Command
{
    public TestConnectionCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.TestConnection, "Tests the connection to the server")
    {
        Aliases.Add(Globals.Commands.TestConnectionAlias);
        SetAction(serviceProvider.GetCommandAction<TestConnectionAction>());
    }

    public sealed class TestConnectionAction : AsynchronousCommandLineAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<TestConnectionAction> _logger;

        public TestConnectionAction(IApiClient apiClient, ILogger<TestConnectionAction> logger)
        {
            _apiClient = apiClient;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken ct)
        {
            try
            {
                _logger.LogInformation("Testing connection to {url}", _apiClient.BaseAddress);

                var result = await _apiClient.TestConnectionAsync(ct);
                if (result)
                {
                    _logger.LogInformation("Connection successful.");
                    return Globals.ExitCodes.Success;
                }

                _logger.LogError("Connection succeeded but returned false.");
                return Globals.ExitCodes.UnknownError;
            }
            catch (CliException ex)
            {
                return ex.ExitCode;
            }
            catch (Exception ex)
            {
                _logger.LogError("Could not connect to the server. Error: {error}", ex.Message);
                _logger.LogDebug(ex, "Connection exception.");
                return Globals.ExitCodes.ConnectionFailed;
            }
        }
    }
}
