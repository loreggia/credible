using System.Globalization;
using System.Text.Json;
using Credible.Server.Resources;
using Credible.Shared.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Credible.Server.Infrastructure;

/// <summary>
/// Turns the errors of model binding, e.g. a request body that can't be deserialized, into a 400 with the same
/// <see cref="ErrorResponse"/> as the requests refused by a validator.
/// </summary>
public static class InvalidModelStateResponse
{
    /// <summary>
    /// The response for an API request whose model state is invalid.
    /// </summary>
    /// <param name="context">The action whose request was refused.</param>
    public static IActionResult Create(ActionContext context)
    {
        var errors = context
            .ModelState.Where(x => x.Value is { ValidationState: ModelValidationState.Invalid })
            .SelectMany(x => x.Value!.Errors.Select(e => (x.Key, Error: e)))
            .ToList();
        // a body that can't be deserialized leaves the parameter null, which adds a "field is required" error too
        if (errors.Any(x => x.Error.Exception is JsonException))
        {
            errors.RemoveAll(x => x.Error.Exception is not JsonException);
        }
        var details = errors.Select(x => Describe(x.Key, x.Error)).ToArray();
        return new BadRequestObjectResult(new ErrorResponse(ApiTexts.InvalidRequest, details));
    }

    private static ErrorDetail Describe(string key, ModelError error)
    {
        if (error.Exception is not JsonException exception)
        {
            var message = string.IsNullOrEmpty(error.ErrorMessage) ? ApiTexts.ValueInvalid : error.ErrorMessage;
            return new ErrorDetail(message, PropertyName(key));
        }

        // the JSON path where the deserialization stopped, e.g. $.changes[0].key
        var (path, jsonException) = NestedJsonException.Resolve(exception);
        var propertyName = PropertyName(path ?? key);
        var description = jsonException switch
        {
            // the reader's own exception: the JSON isn't well-formed
            { InnerException: JsonException } => ApiTexts.BodyInvalidJson,
            NullItemJsonException => string.Format(CultureInfo.CurrentCulture, ApiTexts.NullItem, propertyName),
            _ when propertyName == null => ApiTexts.BodyMismatch,
            _ => string.Format(CultureInfo.CurrentCulture, ApiTexts.ValueNullOrWrongType, propertyName),
        };
        return new ErrorDetail(description, propertyName);
    }

    /// <summary>
    /// The property's name as the validators name it, e.g. <c>Changes[0].Key</c> for <c>$.changes[0].key</c>.
    /// </summary>
    private static string? PropertyName(string key)
    {
        var path = key.StartsWith('$') ? key[1..].TrimStart('.') : key;
        if (path.Length == 0)
        {
            return null;
        }

        return string.Join(
            '.',
            path.Split('.')
                .Select(segment => segment.Length == 0 ? segment : char.ToUpperInvariant(segment[0]) + segment[1..])
        );
    }
}
