using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Credible.Shared.Transport;

namespace Credible.CLI.Api;

/// <summary>
/// The CLI's transport handler: opens the sealed values of the responses (<see cref="TransportHandler"/>) and seals
/// the sensitive values of the requests: those of <see cref="SensitiveJsonContent"/> (also as a part of a multipart
/// request) and the uploaded files. Other content is sent as it is.
/// </summary>
public sealed class CliTransportHandler : TransportHandler
{
    public CliTransportHandler(ITransportSessionProvider sessions)
        : base(sessions) { }

    protected override async Task<HttpContent> PrepareRequestAsync(
        HttpContent content,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        switch (content)
        {
            case SensitiveJsonContent json:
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
        if (part is SensitiveJsonContent json)
        {
            return CopyHeaders(part, await SealJsonAsync(json, session, cancellationToken), part.Headers.ContentType);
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
        SensitiveJsonContent content,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        var json = content.Json.DeepClone().AsObject();
        foreach (var name in content.SensitiveProperties)
        {
            if (json[name] is JsonValue value && value.TryGetValue<string>(out var text))
            {
                var sealedValue = await session.SealAsync(
                    Encoding.UTF8.GetBytes(text),
                    TransportDirection.Request,
                    cancellationToken
                );
                json[name] = TransportJson.CreateSealedValue(sealedValue);
            }
        }

        return new StringContent(json.ToJsonString(), Encoding.UTF8, "application/json");
    }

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
