using Credible.Server.UI.Extensions;
using Credible.Shared.Models;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// Downloads the files of file secrets: through the API's HttpClient, so the file is sealed on the way and opened by the
/// transport handler, then saved by the browser.
/// </summary>
public static class SecretFiles
{
    /// <summary>
    /// The JavaScript module that saves the files.
    /// </summary>
    public const string ModulePath = "./js/FileDownload.js";

    /// <summary>
    /// Downloads a file and saves it.
    /// </summary>
    /// <param name="httpClient">The API's client.</param>
    /// <param name="module">The <see cref="ModulePath"/> module.</param>
    /// <param name="secretUid">The secret.</param>
    /// <param name="environment">The environment whose file is downloaded, or null for the default.</param>
    /// <param name="version">The version, or null for the current file.</param>
    /// <param name="fileName">The file's name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ErrorResponseException">The download failed.</exception>
    public static async Task DownloadAsync(
        HttpClient httpClient,
        IJSObjectReference module,
        Guid secretUid,
        string? environment,
        int? version,
        string fileName,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(Url(secretUid, environment, version), cancellationToken);
        if (await response.GetErrorResponseAsync() is { } error)
        {
            throw new ErrorResponseException(error);
        }

        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
        try
        {
            await module.InvokeVoidAsync("saveFile", cancellationToken, fileName, contentType, content);
        }
        catch (JSException ex)
        {
            throw new ErrorResponseException(
                new ErrorResponse(string.Format(CultureInfo.CurrentCulture, CommonTexts.FileSaveFailed, ex.Message))
            );
        }
    }

    /// <summary>
    /// The API's URL of a file, relative to the API's base address.
    /// </summary>
    /// <param name="secretUid">The secret.</param>
    /// <param name="environment">The environment whose file is downloaded, or null for the default.</param>
    /// <param name="version">The version, or null for the current file.</param>
    public static string Url(Guid secretUid, string? environment, int? version)
    {
        var query = new List<string>();
        if (!string.IsNullOrEmpty(environment))
        {
            query.Add($"environment={Uri.EscapeDataString(environment)}");
        }

        if (version != null)
        {
            query.Add($"version={version}");
        }

        return $"Secrets/File/{secretUid}" + (query.Count == 0 ? "" : "?" + string.Join('&', query));
    }
}

/// <summary>
/// A request failed with an error from the server.
/// </summary>
/// <param name="error">The error.</param>
public sealed class ErrorResponseException(ErrorResponse error) : Exception(error.Message)
{
    /// <summary>
    /// The error.
    /// </summary>
    public ErrorResponse Error { get; } = error;
}
