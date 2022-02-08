using System.CommandLine;
using System.CommandLine.Invocation;
using System.Net.Http.Json;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using IdentityModel.Client;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Credible.CLI.Commands;

public class TestConnectionCommand : Command
{
    public TestConnectionCommand()
        : base("test-connection", "Tests the connection to the server")
    {
        AddAlias("tc");
    }

    public class CommandHandler : ICommandHandler
    {
        private readonly ILogger<CommandHandler> _logger;
        private readonly ServerOptions _serverOptions;

        public CommandHandler(IOptions<ServerOptions> serverOptions, ILogger<CommandHandler> logger)
        {
            _logger = logger;
            _serverOptions = serverOptions.Value;
        }

        public async Task<int> InvokeAsync(InvocationContext context)
        {
            _logger.LogInformation("Testing connection to {url}", _serverOptions.Url);
            using var client = new HttpClient();
            var discoveryResponse = await client.GetDiscoveryDocumentAsync(_serverOptions.Url);
            if (discoveryResponse.IsError)
            {
                _logger.LogError("Error connecting to the discovery URL. Response: {@response}", discoveryResponse);
                return 1;
            }

            var tokenRequest = new ClientCredentialsTokenRequest
            {
                Address = discoveryResponse.TokenEndpoint,
                ClientId = "6ff68ae5-2342-4ce3-be0f-188c290f95cb",
                ClientSecret = "ed629dc6-978f-4dab-a8cc-23d4eddf7df7",
                Scope = $"{Globals.Scopes.Api}"
            };
            var tokenResponse = await client.RequestClientCredentialsTokenAsync(tokenRequest);

            if (tokenResponse.IsError)
            {
                _logger.LogError("Error while getting the access token. Response: {@response}", tokenResponse);
                return 1;
            }

            using var apiClient = new HttpClient
            {
                BaseAddress = new Uri(_serverOptions.Url + "/api/v1/"),
            };
            apiClient.SetBearerToken(tokenResponse.AccessToken);

            // TODO
            var apiResponse = await apiClient.GetAsync("Secrets");

            if (!apiResponse.IsSuccessStatusCode)
            {
                _logger.LogError("Could not connect to the server. Response: {@response}", apiResponse);
                return 1;
            }

            var response = await apiResponse.Content.ReadFromJsonAsync<ListResponse<ClientListItem>>();
            foreach (var weatherForecast in response!.Items)
            {
                Console.WriteLine(weatherForecast.Name);
            }
            return 0;
        }
    }
}
