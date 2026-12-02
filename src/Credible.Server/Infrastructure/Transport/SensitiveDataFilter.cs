using System.Collections.Concurrent;
using System.Reflection;
using Credible.Shared.Models;
using Credible.Shared.Transport;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Credible.Server.Infrastructure.Transport;

/// <summary>
/// Marks an action that sends or receives sensitive data outside of JSON, e.g. a secret's file, so
/// <see cref="SensitiveDataFilter"/> refuses it without a transport session in
/// <see cref="TransportEncryptionMode.Required"/> mode. Actions with <see cref="SensitiveAttribute"/> properties in
/// their request or response types are found without it.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SensitiveDataAttribute : Attribute;

/// <summary>
/// In <see cref="TransportEncryptionMode.Required"/> mode, refuses the API calls without a transport session that
/// would send or receive sensitive values in plain text: actions whose request or response types have
/// <see cref="SensitiveAttribute"/> properties (also nested, e.g. in a list), or that have
/// <see cref="SensitiveDataAttribute"/>. The other calls, e.g. listing folders, work without a session.
/// </summary>
public sealed class SensitiveDataFilter : IAsyncActionFilter
{
    private static readonly ConcurrentDictionary<MethodInfo, bool> SensitiveActions = new();

    private readonly IOptions<TransportEncryptionOptions> _options;

    public SensitiveDataFilter(IOptions<TransportEncryptionOptions> options)
    {
        _options = options;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (
            _options.Value.Mode == TransportEncryptionMode.Required
            && TransportSessions.CurrentKey == null
            && context.ActionDescriptor is ControllerActionDescriptor action
            && SensitiveActions.GetOrAdd(action.MethodInfo, IsSensitive)
        )
        {
            context.HttpContext.Response.Headers[TransportProtocol.ErrorHeader] = TransportProtocol.Errors.Required;
            context.Result = new ObjectResult(
                new ErrorResponse(
                    "This request sends or receives sensitive values, which this server only accepts encrypted: use "
                        + "the Credible CLI or admin UI."
                )
            )
            {
                StatusCode = StatusCodes.Status400BadRequest,
            };
            return;
        }

        await next();
    }

    /// <summary>
    /// Whether an action sends or receives sensitive values.
    /// </summary>
    /// <param name="method">The action's method.</param>
    public static bool IsSensitive(MethodInfo method)
    {
        if (method.IsDefined(typeof(SensitiveDataAttribute), inherit: true))
        {
            return true;
        }

        var visited = new HashSet<Type>();
        return method.GetParameters().Any(p => HasSensitiveProperties(p.ParameterType, visited))
            || HasSensitiveProperties(method.ReturnType, visited);
    }

    private static bool HasSensitiveProperties(Type type, HashSet<Type> visited)
    {
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || !visited.Add(type))
        {
            return false;
        }

        if (type.IsArray)
        {
            return HasSensitiveProperties(type.GetElementType()!, visited);
        }

        // Task<T>, ActionResult<T>, IEnumerable<T>, ListResponse<T>, ...
        if (type.IsGenericType && type.GetGenericArguments().Any(t => HasSensitiveProperties(t, visited)))
        {
            return true;
        }

        // only the DTOs have sensitive properties, not the framework types (e.g. CancellationToken, IFormFile)
        if (type.Namespace?.StartsWith("Credible.", StringComparison.Ordinal) != true)
        {
            return false;
        }

        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Any(p =>
                p.IsDefined(typeof(SensitiveAttribute), inherit: true)
                || HasSensitiveProperties(p.PropertyType, visited)
            );
    }
}
