using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Credible.Shared.Transport;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// The admin UI's transport handler: opens the sealed values of the responses (<see cref="TransportHandler"/>) and
/// seals the sensitive values of the requests: the <see cref="SensitiveAttribute"/> properties of JSON content (also
/// the JSON part of a multipart request) and the uploaded files.
/// </summary>
public sealed class UiTransportHandler : TransportHandler
{
    public UiTransportHandler(ITransportSessionProvider sessions)
        : base(sessions) { }

    protected override async Task<HttpContent> PrepareRequestAsync(
        HttpContent content,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        switch (content)
        {
            case JsonContent json:
                return await SealJsonAsync(json, session, cancellationToken);

            case MultipartFormDataContent multipart:
                var sealedMultipart = new MultipartFormDataContent();
                foreach (var part in multipart)
                {
                    sealedMultipart.Add(await SealPartAsync(part, session, cancellationToken));
                }

                return sealedMultipart;

            default:
                return content;
        }
    }

    private static async Task<HttpContent> SealPartAsync(
        HttpContent part,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        if (part is JsonContent json)
        {
            return await SealJsonAsync(json, session, cancellationToken);
        }

        var bytes = await part.ReadAsByteArrayAsync(cancellationToken);
        if (part.Headers.ContentDisposition?.FileName == null)
        {
            return CopyHeaders(part, new ByteArrayContent(bytes), part.Headers.ContentType);
        }

        // a file: sealed with its content type
        var contentType = part.Headers.ContentType?.ToString() ?? "application/octet-stream";
        var sealedFile = await session.SealAsync(
            TransportProtocol.PackFile(contentType, bytes),
            TransportDirection.Request,
            cancellationToken
        );
        return CopyHeaders(
            part,
            new ByteArrayContent(sealedFile),
            new MediaTypeHeaderValue(TransportProtocol.SealedContentType)
        );
    }

    private static async Task<HttpContent> SealJsonAsync(
        JsonContent json,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        var node = JsonNode.Parse(await json.ReadAsStringAsync(cancellationToken));
        await SealValuesAsync(node, json.ObjectType, session, cancellationToken);
        return CopyHeaders(
            json,
            new StringContent(node?.ToJsonString() ?? "null", Encoding.UTF8),
            json.Headers.ContentType
        );
    }

    /// <summary>
    /// Replaces the values of the <see cref="SensitiveAttribute"/> properties of <paramref name="type"/> (also nested,
    /// e.g. in a list or a dictionary) in its JSON with sealed values.
    /// </summary>
    /// <exception cref="NotSupportedException">The JSON has an object or a list where the type doesn't say what it
    /// holds (e.g. <see cref="object"/> or an interface), so its sensitive values can't be found. Failing is safer
    /// than sending them in plain text.</exception>
    private static async Task SealValuesAsync(
        JsonNode? node,
        Type type,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        switch (node)
        {
            case JsonArray array:
                var elementType = ElementType(type) ?? throw Unsupported(type);
                foreach (var item in array)
                {
                    await SealValuesAsync(item, elementType, session, cancellationToken);
                }

                break;

            case JsonObject obj when DictionaryValueType(type) is { } valueType:
                foreach (var (_, value) in obj)
                {
                    await SealValuesAsync(value, valueType, session, cancellationToken);
                }

                break;

            case JsonObject when type == typeof(object) || type.IsInterface || type.IsAbstract:
                throw Unsupported(type);

            case JsonObject obj:
                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    var name = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
                        ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                    var value = obj[name];
                    if (
                        property.IsDefined(typeof(SensitiveAttribute))
                        && value is JsonValue jsonValue
                        && jsonValue.TryGetValue<string>(out var text)
                    )
                    {
                        var sealedValue = await session.SealAsync(
                            Encoding.UTF8.GetBytes(text),
                            TransportDirection.Request,
                            cancellationToken
                        );
                        obj[name] = TransportJson.CreateSealedValue(sealedValue);
                    }
                    else
                    {
                        await SealValuesAsync(value, property.PropertyType, session, cancellationToken);
                    }
                }

                break;
        }
    }

    private static NotSupportedException Unsupported(Type type) =>
        new($"The sensitive values in a {type.Name} can't be found to seal them: use a concrete type.");

    private static Type? ElementType(Type type) =>
        type.IsArray ? type.GetElementType() : GenericInterface(type, typeof(IEnumerable<>))?.GetGenericArguments()[0];

    private static Type? DictionaryValueType(Type type) =>
        (
            GenericInterface(type, typeof(IDictionary<,>)) ?? GenericInterface(type, typeof(IReadOnlyDictionary<,>))
        )?.GetGenericArguments()[1];

    private static Type? GenericInterface(Type type, Type definition) =>
        Array.Find([type, .. type.GetInterfaces()], t => t.IsGenericType && t.GetGenericTypeDefinition() == definition);

    private static HttpContent CopyHeaders(HttpContent from, HttpContent to, MediaTypeHeaderValue? contentType)
    {
        foreach (var header in from.Headers)
        {
            if (
                !header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)
                && !header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
            )
            {
                to.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        to.Headers.ContentType = contentType;
        return to;
    }
}
