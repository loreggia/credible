using System.Net;
using Credible.Shared.Models;

namespace Credible.Server.Infrastructure;

public class UnhandledExceptionMiddleware : IMiddleware
{
    private readonly ILogger<UnhandledExceptionMiddleware> _logger;

    public UnhandledExceptionMiddleware(ILogger<UnhandledExceptionMiddleware> logger)
    {
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
            when (LogApiException(ex))
        {
            var errorResponse = new ErrorResponse(ex.StatusCode, ex.Message);
            context.Response.StatusCode = (int)ex.StatusCode;
            await context.Response.WriteAsJsonAsync(errorResponse);
        }
        catch (Exception ex)
            when (LogException(ex))
        {
            var errorResponse = new ErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            await context.Response.WriteAsJsonAsync(errorResponse);
        }
    }

    private bool LogApiException(ApiException apiException)
    {
        _logger.LogDebug(apiException, "API exception.");
        return true;
    }

    private bool LogException(Exception exception)
    {
        _logger.LogError(exception, "Unhandled exception.");
        return true;
    }
}
