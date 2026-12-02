using System.Text.Json.Nodes;

namespace Credible.Shared.Transport;

/// <summary>
/// The JSON form of a sealed value: <c>{"$sealed": "&lt;base64&gt;"}</c>, an object, so it can't be mistaken for a
/// plain string.
/// </summary>
public static class TransportJson
{
    /// <summary>
    /// Creates the JSON form of a sealed value.
    /// </summary>
    /// <param name="sealedValue">The sealed value.</param>
    public static JsonObject CreateSealedValue(byte[] sealedValue) =>
        new() { [TransportProtocol.SealedProperty] = Convert.ToBase64String(sealedValue) };

    /// <summary>
    /// Gets the sealed value of its JSON form.
    /// </summary>
    /// <param name="obj">The JSON object.</param>
    /// <returns>The sealed value, base64 encoded, or null if <paramref name="obj"/> isn't a sealed value.</returns>
    public static string? GetSealedValue(JsonObject obj) =>
        obj.Count == 1
        && obj[TransportProtocol.SealedProperty] is JsonValue value
        && value.TryGetValue<string>(out var sealedValue)
            ? sealedValue
            : null;
}
