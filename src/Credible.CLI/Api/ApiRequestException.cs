using System.Net;

namespace Credible.CLI.Api;

/// <summary>
/// The server answered a request with an error status code.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Roslynator",
    "RCS1194:Implement exception constructors.",
    Justification = "Only created by the API client, always with a status code."
)]
public class ApiRequestException : Exception
{
    public ApiRequestException(HttpStatusCode statusCode, string? serverMessage)
        : base(serverMessage ?? $"The server responded with {(int)statusCode} ({statusCode}).")
    {
        StatusCode = statusCode;
        ServerMessage = serverMessage;
    }

    public HttpStatusCode StatusCode { get; }

    /// <summary>
    /// The error message from the server's response body, if there was one.
    /// </summary>
    public string? ServerMessage { get; }
}
