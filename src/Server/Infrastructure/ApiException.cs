using System.Net;

namespace Credible.Server.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "RCS1194:Implement exception constructors.", Justification = "Exception is instantiated by factory methods.")]
public sealed class ApiException : Exception
{
    public ApiException(HttpStatusCode statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public HttpStatusCode StatusCode { get; }

    public static ApiException BadRequest(string message = "Bad request") => new ApiException(HttpStatusCode.BadRequest, message);

    public static ApiException Error(string message = "Unknown error") => new ApiException(HttpStatusCode.InternalServerError, message);

    public static ApiException NotFound(string message = "Not found") => new ApiException(HttpStatusCode.NotFound, message);
}