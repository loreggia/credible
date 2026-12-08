using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Credible.Shared.Models;
using Credible.Shared.Models.Connection;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Api;

/// <summary>
/// Calls the server's API. Error responses are thrown as <see cref="ApiRequestException"/> with the server's error
/// message, failed connections as <see cref="HttpRequestException"/>; <see cref="CliCommandAction"/> turns both into
/// exit codes.
/// </summary>
public class ApiClient : IApiClient
{
    private readonly HttpClient _httpClient;

    public ApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Uri? BaseAddress => _httpClient.BaseAddress;

    public async Task DownloadSecretFileAsync(
        Guid secretUid,
        string? environment,
        int? version,
        Stream destination,
        CancellationToken ct = default
    )
    {
        // authenticated with the bearer token like every other API call; the one-time token alternative is for browsers
        using var response = await _httpClient.GetAsync(
            $"/api/v1/Secrets/File/{secretUid}" + Query(environment, version),
            HttpCompletionOption.ResponseHeadersRead,
            ct
        );
        await EnsureSuccessAsync(response, ct);

        await using var content = await response.Content.ReadAsStreamAsync(ct);
        await content.CopyToAsync(destination, ct);
    }

    public async Task<ExecuteTransformResponse> ExecuteTransformAsync(
        ExecuteTransformRequest request,
        CancellationToken ct = default
    )
    {
        // a uid has its own route; a path is passed as segments, since an escaped '/' isn't decoded in a route value
        var url = Guid.TryParse(request.UidOrName, out var uid)
            ? $"/api/v1/Transforms/{uid}/Execute"
            : "/api/v1/Transforms/Execute/"
                + string.Join('/', request.UidOrName.Trim('/').Split('/').Select(Uri.EscapeDataString));
        using var response = await _httpClient.PostAsJsonAsync(
            url,
            request,
            GeneratedJsonContext.Default.ExecuteTransformRequest,
            ct
        );
        return await ReadAsync(response, GeneratedJsonContext.Default.ExecuteTransformResponse, ct);
    }

    public async Task<IReadOnlyList<EnvironmentListItem>> GetEnvironmentsAsync(CancellationToken ct = default) =>
        (
            await GetAsync("/api/v1/Environments", GeneratedJsonContext.Default.ListResponseEnvironmentListItem, ct)
        ).Items;

    public async Task<SearchResponse> SearchAsync(string query, int take, CancellationToken ct = default) =>
        await GetAsync(
            $"/api/v1/Search?q={Uri.EscapeDataString(query)}&take={take}",
            GeneratedJsonContext.Default.SearchResponse,
            ct
        );

    public async Task<IReadOnlyList<FolderListItem>> GetFoldersAsync(CancellationToken ct = default) =>
        (await GetAsync("/api/v1/Folders", GeneratedJsonContext.Default.ListResponseFolderListItem, ct)).Items;

    public async Task<IReadOnlyList<SecretListItem>> GetSecretsAsync(Guid folderUid, CancellationToken ct = default) =>
        (
            await GetAsync(
                $"/api/v1/Secrets?FolderUid={folderUid}",
                GeneratedJsonContext.Default.ListResponseSecretListItem,
                ct
            )
        ).Items;

    public async Task<IReadOnlyList<TransformListItem>> GetTransformsAsync(
        string? folder = null,
        CancellationToken ct = default
    ) =>
        (
            await GetAsync(
                folder == null ? "/api/v1/Transforms" : $"/api/v1/Transforms?Folder={Uri.EscapeDataString(folder)}",
                GeneratedJsonContext.Default.ListResponseTransformListItem,
                ct
            )
        ).Items;

    private static string Query(string? environment, int? version = null)
    {
        var parts = new List<string>();
        if (environment is { Length: > 0 })
        {
            parts.Add($"environment={Uri.EscapeDataString(environment)}");
        }

        if (version != null)
        {
            parts.Add($"version={version}");
        }

        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }

    public Task<GetSecretValueResponse> GetSecretValueAsync(
        string path,
        string? environment,
        int? version = null,
        CancellationToken ct = default
    ) =>
        GetAsync(
            $"/api/v1/Secrets/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}"
                + Query(environment, version),
            GeneratedJsonContext.Default.GetSecretValueResponse,
            ct
        );

    public async Task<GetSecretValuesResponse> GetSecretValuesAsync(
        GetSecretValuesRequest request,
        CancellationToken ct = default
    )
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "/api/v1/Secrets/Values",
            request,
            GeneratedJsonContext.Default.GetSecretValuesRequest,
            ct
        );
        return await ReadAsync(response, GeneratedJsonContext.Default.GetSecretValuesResponse, ct);
    }

    public async Task<IReadOnlyList<SecretVersionListItem>> GetSecretVersionsAsync(
        Guid secretUid,
        string? environment,
        CancellationToken ct = default
    ) =>
        (
            await GetAsync(
                $"/api/v1/Secrets/{secretUid}/Versions" + Query(environment),
                GeneratedJsonContext.Default.ListResponseSecretVersionListItem,
                ct
            )
        ).Items;

    public Task<bool> TestConnectionAsync(CancellationToken ct = default) =>
        GetAsync("/api/v1/Connection/Api", GeneratedJsonContext.Default.Boolean, ct);

    public Task<ConnectionIdentityResponse> GetIdentityAsync(CancellationToken ct = default) =>
        GetAsync("/api/v1/Connection/Identity", GeneratedJsonContext.Default.ConnectionIdentityResponse, ct);

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw new ApiRequestException(response.StatusCode, await ReadErrorMessageAsync(response, ct));
    }

    private static async Task<string?> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Content.Headers.ContentType?.MediaType?.EndsWith("json", StringComparison.Ordinal) != true)
        {
            return null;
        }

        try
        {
            var error = await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ErrorResponse, ct);
            if (string.IsNullOrEmpty(error?.Message))
            {
                return null;
            }

            // e.g. validation errors
            var details = error.Details.Select(d =>
                d.PropertyName is null ? d.Description : $"{d.PropertyName}: {d.Description}"
            );
            return string.Join(Environment.NewLine + "  ", details.Prepend(error.Message));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<T> GetAsync<T>(string url, JsonTypeInfo<T> typeInfo, CancellationToken ct)
    {
        using var response = await _httpClient.GetAsync(url, ct);
        return await ReadAsync(response, typeInfo, ct);
    }

    private static async Task<T> ReadAsync<T>(
        HttpResponseMessage response,
        JsonTypeInfo<T> typeInfo,
        CancellationToken ct
    )
    {
        await EnsureSuccessAsync(response, ct);

        return await response.Content.ReadFromJsonAsync(typeInfo, ct)
            ?? throw new ApiRequestException(response.StatusCode, "The server sent an empty response.");
    }
}
