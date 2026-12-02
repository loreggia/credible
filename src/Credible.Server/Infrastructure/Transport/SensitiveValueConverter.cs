using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Credible.Shared.Transport;

namespace Credible.Server.Infrastructure.Transport;

/// <summary>
/// Converts the sensitive values (<see cref="SensitiveAttribute"/>): with a transport session
/// (<see cref="TransportSessions.CurrentKey"/>) they're read and written sealed (<see cref="TransportJson"/>), without
/// one in plain text. Set on the properties by <see cref="RequestJson"/>.
/// </summary>
public sealed class SensitiveValueConverter : JsonConverter<string>
{
    /// <summary>
    /// The converter; it has no state.
    /// </summary>
    public static readonly SensitiveValueConverter Instance = new();

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var key = TransportSessions.CurrentKey;
        if (reader.TokenType == JsonTokenType.String)
        {
            // a client with a session seals every sensitive value: a plain one would have crossed the proxies in clear
            return key == null
                ? reader.GetString()
                : throw new JsonException("A sensitive value must be sealed with a transport session.");
        }

        if (
            reader.TokenType != JsonTokenType.StartObject
            || JsonNode.Parse(ref reader) is not JsonObject obj
            || TransportJson.GetSealedValue(obj) is not { } sealedValue
        )
        {
            throw new JsonException("A sensitive value must be a string or a sealed value.");
        }

        if (key == null)
        {
            throw new JsonException("A sealed value needs a transport session.");
        }

        try
        {
            var plaintext = TransportCrypto.Open(
                key,
                Convert.FromBase64String(sealedValue),
                TransportDirection.Request
            );
            return Encoding.UTF8.GetString(plaintext);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            throw new JsonException("The sealed value can't be opened.");
        }
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        if (TransportSessions.CurrentKey is not { } key)
        {
            writer.WriteStringValue(value);
            return;
        }

        var sealedValue = TransportCrypto.Seal(key, Encoding.UTF8.GetBytes(value), TransportDirection.Response);
        TransportJson.CreateSealedValue(sealedValue).WriteTo(writer);
    }
}
