using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using System.Reflection;
using Credible.Shared.Models;

namespace Credible.Shared.Extensions;

public static class HttpClientExtensions
{
    [RequiresDynamicCode("Uses reflection for JSON serialization")]
    [RequiresUnreferencedCode("Uses reflection to get the object's property values")]
    public static async Task<T?> GetFromJsonAsync<T>(
        this HttpClient client,
        string path,
        object parameters,
        CancellationToken cancellationToken = default
    )
    {
        var query = ToQueryString(parameters);
        var url = $"{path}?{query}";
        return await HttpClientJsonExtensions.GetFromJsonAsync<T>(client, url, cancellationToken);
    }

    public static async Task<string?> GetOneTimeTokenAsync(
        this HttpClient client,
        CancellationToken cancellationToken = default
    )
    {
        var baseAddressRoot = client.BaseAddress?.GetLeftPart(UriPartial.Authority);
        using var response = await client.PostAsync($"{baseAddressRoot}/connect/ott", null, cancellationToken);
        return await response.Content.ReadFromJsonAsync(
            GeneratedJsonContext.Default.String,
            cancellationToken: cancellationToken
        );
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
