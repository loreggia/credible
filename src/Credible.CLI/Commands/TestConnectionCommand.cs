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

    public sealed class TestConnectionAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<TestConnectionAction> _logger;

        public TestConnectionAction(IApiClient apiClient, ILogger<TestConnectionAction> logger)
            : base(logger)
        {
            _apiClient = apiClient;
            _logger = logger;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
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
    }
}
