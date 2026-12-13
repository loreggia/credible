using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json.Serialization.Metadata;

namespace Credible.Shared.Extensions;

public static class HttpClientExtensions
{
    /// <summary>
    /// Sends a GET request with <paramref name="parameters"/> as the query string and reads the JSON response.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="path">The path, without a query string.</param>
    /// <param name="parameters">An object whose public properties become the query string.</param>
    /// <param name="typeInfo">
    /// The response's JSON metadata, from the source-generated <c>GeneratedJsonContext</c>: reading it by reflection fails
    /// in the trimmed UI, whose trimming removes the constructors of the shared models.
    /// </param>
    /// <param name="cancellationToken">The cancellation token.</param>
    [RequiresUnreferencedCode("Uses reflection to get the object's property values")]
    public static Task<T?> GetFromJsonAsync<T>(
        this HttpClient client,
        string path,
        object parameters,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken = default
    )
    {
        var query = ToQueryString(parameters);
        var url = $"{path}?{query}";
        return HttpClientJsonExtensions.GetFromJsonAsync(client, url, typeInfo, cancellationToken);
    }

    [RequiresUnreferencedCode("Uses reflection to get the object's property values")]
    public static string ToQueryString(this object? parameters)
    {
        if (parameters == null)
        {
            return string.Empty;
        }

        var type = parameters.GetType();
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        var parts = new List<string>(properties.Length);

        foreach (var property in properties)
        {
            var value = property.GetValue(parameters);

            if (value is IEnumerable enumerable and not string)
            {
                foreach (var enumerableValue in enumerable)
                {
                    parts.Add($"{property.Name}={enumerableValue}");
                }
            }
            else
            {
                parts.Add($"{property.Name}={value}");
            }
        }

        return string.Join('&', parts);
    }
}
