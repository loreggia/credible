using Credible.Shared.Models;

namespace Credible.Server.UI.Extensions;

public static class ExceptionExtensions
{
    /// <summary>
    /// Whether the exception only says that a request was aborted, e.g. by a data grid that loads newer data, a
    /// navigation or a reload. That's expected, so it isn't shown. A timeout is still an error.
    /// </summary>
    /// <param name="ex">The exception.</param>
    public static bool IsCancellation(this Exception ex) =>
        ex is OperationCanceledException && ex.InnerException is not TimeoutException;

    /// <summary>
    /// Turns an exception thrown while sending a request into an error to show.
    /// </summary>
    /// <param name="ex">The exception.</param>
    /// <returns>The error, or null when the request was only aborted.</returns>
    public static ErrorResponse? ToErrorResponse(this Exception ex) =>
        ex switch
        {
            _ when ex.IsCancellation() => null,
            ErrorResponseException errorResponse => errorResponse.Error,
            _ => new ErrorResponse(string.Format(CultureInfo.CurrentCulture, CommonTexts.Error, ex.Message)),
        };
}
