using System.CommandLine;
using System.CommandLine.Invocation;
using System.Net.Http.Json;

namespace Credible.CLI.Commands;

public class TestConnectionCommand : Command
{
    public TestConnectionCommand()
        : base("test-connection", "Tests the connection to the server")
    {
        AddAlias("tc");
    }

    public class CommandHandler : ICommandHandler<TestConnectionCommand>
    {
        private readonly HttpClientProvider _clientProvider;
        private readonly ILogger<CommandHandler> _logger;

        public CommandHandler(HttpClientProvider clientProvider, ILogger<CommandHandler> logger)
        {
            _clientProvider = clientProvider;
            _logger = logger;
        }

        public async Task<int> InvokeAsync(InvocationContext context)
        {
            var client = await _clientProvider.CreateAuthenticatedAsync();

            _logger.LogInformation("Testing connection to {url}", client.BaseAddress);

            var apiResponse = await client.GetAsync("/api/v1/Connection/Api");

            if (!apiResponse.IsSuccessStatusCode)
            {
                _logger.LogError("Could not connect to the server. Error: {error}, Response: {@response}", apiResponse.ReasonPhrase, apiResponse);
                return 1;
            }

            var result = await apiResponse.Content.ReadFromJsonAsync<bool>();

            if (result)
            {
                _logger.LogInformation("Connection successful.");
                return 0;
            }
            
            _logger.LogError("Connection succeeded but returned false.");
            return 1;
        }
    }
}
