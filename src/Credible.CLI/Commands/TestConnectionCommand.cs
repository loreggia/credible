namespace Credible.CLI.Commands;

public sealed class TestConnectionCommand : Command
{
    public TestConnectionCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.TestConnection, Globals.Commands.TestConnectionAlias)
    {
        Description = "Tests the connection to the server";
        SetAction(serviceProvider.GetCommandAction<TestConnectionAction>());
    }

    public sealed class TestConnectionAction : AsynchronousCommandLineAction
    {
        private readonly IHttpClientProvider _clientProvider;
        private readonly ILogger<TestConnectionAction> _logger;

        public TestConnectionAction(IHttpClientProvider clientProvider, ILogger<TestConnectionAction> logger)
        {
            _clientProvider = clientProvider;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken ct)
        {
            var client = await _clientProvider.Client.Value;

            _logger.LogInformation("Testing connection to {url}", client.BaseAddress);

            try
            {
                var result = await client.GetFromJsonAsync<bool>("/api/v1/Connection/Api", ct);
                if (result)
                {
                    _logger.LogInformation("Connection successful.");
                    return Globals.ExitCodes.Success;
                }

                _logger.LogError("Connection succeeded but returned false.");
                return Globals.ExitCodes.UnknownError;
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
