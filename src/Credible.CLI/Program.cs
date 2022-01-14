using System.Net.Http.Json;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using IdentityModel.Client;

const string baseUrl = "https://localhost:5063";

await Test();

Console.ReadLine();

static async Task Test()
{
    using var client = new HttpClient();
    var discoveryResult = await client.GetDiscoveryDocumentAsync(baseUrl);
    if (discoveryResult.IsError)
    {
        Console.WriteLine(discoveryResult.Error);
        return;
    }

    var tokenRequest = new ClientCredentialsTokenRequest
    {
        Address = discoveryResult.TokenEndpoint,
        ClientId = "Credible.CLI",
        ClientSecret = "7A15D2E7-2440-4F07-909C-CB4C22B6D415",
        Scope = "api"
    };
    var tokenResponse = await client.RequestClientCredentialsTokenAsync(tokenRequest);

    if (tokenResponse.IsError)
    {
        Console.WriteLine(tokenResponse.Error);
        return;
    }

    using var apiClient = new HttpClient
    {
        BaseAddress = new Uri(baseUrl + "/api/v1"),
    };
    apiClient.SetBearerToken(tokenResponse.AccessToken);

    var apiResponse = await apiClient.GetAsync("Clients");

    if (!apiResponse.IsSuccessStatusCode)
    {
        Console.WriteLine(apiResponse.StatusCode);
        return;
    }

    var response = await apiResponse.Content.ReadFromJsonAsync<ListResponse<ClientListItem>>();
    foreach (var weatherForecast in response!.Items)
    {
        Console.WriteLine(weatherForecast.Name);
    }
}
