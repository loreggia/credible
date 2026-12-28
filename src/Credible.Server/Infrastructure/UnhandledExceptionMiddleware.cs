using System.Net;
using Credible.Server.Resources;
using Credible.Shared.Models;
using ValidationException = FluentValidation.ValidationException;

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
        catch (ApiException ex) when (LogApiException(ex))
        {
            var errorResponse = new ErrorResponse(ex.Message, ex.Errors.Select(e => new ErrorDetail(e)).ToArray());
            context.Response.StatusCode = (int)ex.StatusCode;
            await context.Response.WriteAsJsonAsync(errorResponse);
        }
        catch (ValidationException ex) when (LogValidationException(ex))
        {
            var errorResponse = new ErrorResponse(
                ApiTexts.InvalidRequest,
                ex.Errors.Select(e => new ErrorDetail(e.ErrorMessage, e.PropertyName)).ToArray()
            );
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            await context.Response.WriteAsJsonAsync(errorResponse);
        }
        catch (Exception ex) when (LogException(ex))
        {
            var errorResponse = new ErrorResponse(ex.Message);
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

    private bool LogValidationException(ValidationException validationException)
    {
        _logger.LogTrace(validationException, "Request validation failed.");
        return true;
    }
}
