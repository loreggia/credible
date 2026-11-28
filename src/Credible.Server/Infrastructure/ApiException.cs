using System.Net;

namespace Credible.Server.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "RCS1194:Implement exception constructors.",
    Justification = "Exception is instantiated by factory methods."
)]
public sealed class ApiException : Exception
{
    public ApiException(HttpStatusCode statusCode, string message, params string[] errors)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors;
    }

    public string[] Errors { get; }

    public HttpStatusCode StatusCode { get; }

    public static ApiException BadRequest(string message = "Bad request", params string[] errors) =>
        new(HttpStatusCode.BadRequest, message, errors);

    public static ApiException Conflict(string message = "Conflict", params string[] errors) =>
        new(HttpStatusCode.Conflict, message, errors);

    public static ApiException Error(string message = "Unknown error", params string[] errors) =>
        new(HttpStatusCode.InternalServerError, message, errors);

    /// <summary>
    /// What was asked for existed but is gone for good, e.g. a revoked secret value.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="errors">More details.</param>
    public static ApiException Gone(string message = "Gone", params string[] errors) =>
        new(HttpStatusCode.Gone, message, errors);

    public static ApiException Forbidden(string message = "Forbidden", params string[] errors) =>
        new(HttpStatusCode.Forbidden, message, errors);

    public static ApiException NotFound(string message = "Not found", params string[] errors) =>
        new(HttpStatusCode.NotFound, message, errors);

    public static ApiException Unauthorized(string message = "Unauthorized", params string[] errors) =>
        new(HttpStatusCode.Unauthorized, message, errors);
}
