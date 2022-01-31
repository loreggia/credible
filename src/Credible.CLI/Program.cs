using System.Net.Http.Json;
using Credible.Shared;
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
        ClientId = "6ff68ae5-2342-4ce3-be0f-188c290f95cb",
        ClientSecret = "ed629dc6-978f-4dab-a8cc-23d4eddf7df7",
        Scope = $"{Globals.Scopes.Api}"
    };
    var tokenResponse = await client.RequestClientCredentialsTokenAsync(tokenRequest);

    if (tokenResponse.IsError)
    {
        Console.WriteLine(tokenResponse.Error);
        return;
    }

    using var apiClient = new HttpClient
    {
        BaseAddress = new Uri(baseUrl + "/api/v1/"),
    };
    apiClient.SetBearerToken(tokenResponse.AccessToken);

    var apiResponse = await apiClient.GetAsync("Secrets");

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
