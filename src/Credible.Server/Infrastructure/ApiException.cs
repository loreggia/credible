using System.Net;
using Credible.Server.Resources;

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

    public static ApiException BadRequest(string? message = null, params string[] errors) =>
        new(HttpStatusCode.BadRequest, message ?? ApiTexts.BadRequest, errors);

    public static ApiException Conflict(string? message = null, params string[] errors) =>
        new(HttpStatusCode.Conflict, message ?? ApiTexts.Conflict, errors);

    public static ApiException Error(string? message = null, params string[] errors) =>
        new(HttpStatusCode.InternalServerError, message ?? ApiTexts.UnknownError, errors);

    /// <summary>
    /// What was asked for existed but is gone for good, e.g. a revoked secret value.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="errors">More details.</param>
    public static ApiException Gone(string? message = null, params string[] errors) =>
        new(HttpStatusCode.Gone, message ?? ApiTexts.Gone, errors);

    public static ApiException Forbidden(string? message = null, params string[] errors) =>
        new(HttpStatusCode.Forbidden, message ?? ApiTexts.Forbidden, errors);

    public static ApiException NotFound(string? message = null, params string[] errors) =>
        new(HttpStatusCode.NotFound, message ?? ApiTexts.NotFound, errors);

    public static ApiException Unauthorized(string? message = null, params string[] errors) =>
        new(HttpStatusCode.Unauthorized, message ?? ApiTexts.Unauthorized, errors);
}
