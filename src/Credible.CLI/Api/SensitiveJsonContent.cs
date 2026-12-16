using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Credible.CLI.Api;

/// <summary>
/// JSON request content with sensitive values (<see cref="Credible.Shared.Transport.SensitiveAttribute"/>) at the top
/// level, which <see cref="CliTransportHandler"/> seals with the transport session. Sent as it is, it's plain JSON.
/// The sensitive properties are named by the caller rather than found by reflection, which native AOT can't do.
/// </summary>
public sealed class SensitiveJsonContent : HttpContent
{
    private readonly byte[] _json;

    private SensitiveJsonContent(JsonObject json, IReadOnlyCollection<string> sensitiveProperties)
    {
        Json = json;
        SensitiveProperties = sensitiveProperties;
        _json = Encoding.UTF8.GetBytes(json.ToJsonString());
        Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
    }

    /// <summary>
    /// The request as JSON, with its sensitive values in plain text.
    /// </summary>
    public JsonObject Json { get; }

    /// <summary>
    /// The JSON names of the sensitive properties, e.g. <c>value</c>.
    /// </summary>
    public IReadOnlyCollection<string> SensitiveProperties { get; }

    /// <summary>
    /// Creates the content of a request.
    /// </summary>
    /// <typeparam name="T">The request type.</typeparam>
    /// <param name="request">The request.</param>
    /// <param name="typeInfo">The request type's source-generated JSON metadata.</param>
    /// <param name="sensitiveProperties">The JSON names of its sensitive properties.</param>
    public static SensitiveJsonContent Create<T>(
        T request,
        JsonTypeInfo<T> typeInfo,
        params IReadOnlyCollection<string> sensitiveProperties
    ) =>
        new(
            JsonSerializer.SerializeToNode(request, typeInfo)?.AsObject()
                ?? throw new ArgumentException("The request isn't a JSON object.", nameof(request)),
            sensitiveProperties
        );

    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
        stream.WriteAsync(_json).AsTask();

    protected override bool TryComputeLength(out long length)
    {
        length = _json.Length;
        return true;
    }
}
