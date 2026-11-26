using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Api;

public class ApiClient : IApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ApiClient> _logger;

    public ApiClient(HttpClient httpClient, ILogger<ApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public Uri? BaseAddress => _httpClient.BaseAddress;

    public async Task<ExecuteTransformResponse?> ExecuteTransformAsync(
        ExecuteTransformRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var response = await _httpClient.PostAsJsonAsync(
            $"/api/v1.0/Transforms/{request.UidOrName}/Execute",
            request,
            GeneratedJsonContext.Default.ExecuteTransformRequest,
            cancellationToken
        );

        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogError("The transform {transform} could not be found.", request.UidOrName);
            }
            else
            {
                _logger.LogError(
                    "The transform {transform} could not be executed: {response}.",
                    request.UidOrName,
                    response.ToString()
                );
            }
            return null;
        }

        return await response.Content.ReadFromJsonAsync(
            GeneratedJsonContext.Default.ExecuteTransformResponse,
            cancellationToken
        );
    }

    public async Task DownloadSecretFileAsync(Guid fileUid, Stream destination, CancellationToken ct = default)
    {
        // authenticated with the bearer token like every other API call; the one-time token alternative is for browsers
        using var response = await _httpClient.GetAsync(
            $"/api/v1/Secrets/File/{fileUid}",
            HttpCompletionOption.ResponseHeadersRead,
            ct
        );
        response.EnsureSuccessStatusCode();

        await using var content = await response.Content.ReadAsStreamAsync(ct);
        await content.CopyToAsync(destination, ct);
    }

    public async Task<GetSecretResponse?> GetSecretAsync(Guid uid, CancellationToken ct = default)
    {
        return await _httpClient.GetFromJsonAsync(
            $"/api/v1/Secrets/{uid}",
            GeneratedJsonContext.Default.GetSecretResponse,
            ct
        );
    }

    public async Task<GetSecretValueResponse?> GetSecretValueAsync(string path, CancellationToken ct = default)
    {
        return await _httpClient.GetFromJsonAsync(
            $"/api/v1/Secrets/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}",
            GeneratedJsonContext.Default.GetSecretValueResponse,
            ct
        );
    }

    public async Task<bool> TestConnectionAsync(CancellationToken ct = default)
    {
        return await _httpClient.GetFromJsonAsync("/api/v1/Connection/Api", GeneratedJsonContext.Default.Boolean, ct);
    }
}
