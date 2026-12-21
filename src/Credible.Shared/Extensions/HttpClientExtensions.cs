using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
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
                    parts.Add($"{property.Name}={Format(enumerableValue)}");
                }
            }
            else
            {
                parts.Add($"{property.Name}={Format(value)}");
            }
        }

        return string.Join('&', parts);
    }

    /// <summary>
    /// Formats <paramref name="value"/> for the query string: escaped, and in the invariant culture (dates in the
    /// round-trip format) so that the server reads it whatever the client's culture.
    /// </summary>
    private static string Format(object? value)
    {
        var text = value switch
        {
            null => string.Empty,
            DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
            DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
        return Uri.EscapeDataString(text);
    }
}
