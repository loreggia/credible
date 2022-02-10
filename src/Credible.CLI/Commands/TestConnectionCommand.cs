namespace Credible.CLI.Commands;

public sealed class TestConnectionCommand : Command
{
    public TestConnectionCommand()
        : base(Globals.Commands.TestConnection, "Tests the connection to the server")
    {
        AddAlias(Globals.Commands.TestConnectionAlias);
    }

    public sealed class CommandHandler : CommandHandler<TestConnectionCommand>
    {
        private readonly IHttpClientProvider _clientProvider;
        private readonly ILogger<CommandHandler> _logger;

        public CommandHandler(IHttpClientProvider clientProvider, ILogger<CommandHandler> logger)
        {
            _clientProvider = clientProvider;
            _logger = logger;
        }

        protected override async Task<ExitCode> InvokeCommandAsync(InvocationContext context)
        {
            var client = await _clientProvider.Client.Value;

            _logger.LogInformation("Testing connection to {url}", client.BaseAddress);

            try
            {
                var result = await client.GetFromJsonAsync<bool>("/api/v1/Connection/Api");
                if (result)
                {
                    _logger.LogInformation("Connection successful.");
                    return ExitCode.Success;
                }

                _logger.LogError("Connection succeeded but returned false.");
                return ExitCode.UnknownError;
            }
            catch (Exception ex)
            {
                _logger.LogError("Could not connect to the server. Error: {error}", ex.Message);
                _logger.LogDebug(ex, "Connection exception.");
                return ExitCode.ConnectionFailed;
            }
        }
    }
}
