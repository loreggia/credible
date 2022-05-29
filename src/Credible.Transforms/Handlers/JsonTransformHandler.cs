using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Credible.Transforms.Handlers;

public class JsonTransformHandler : TransformHandler<JsonTransformOptions>
{
    public override Task<string> ExecuteAsync(string input, JsonTransformOptions? options)
    {
        if (string.IsNullOrEmpty(options?.Path))
        {
            return Task.FromResult(input);
        }

        var document = JObject.Parse(input);
        var token = document.SelectToken(options.Path);

        if (token == null)
        {
            throw new InvalidOperationException("");
        }

        var newValue = JToken.Parse("null");

        if (options.Value != null)
        {
            switch (options.Type)
            {
                case JsonValueType.String:
                    newValue = options.Value;
                    break;

                case JsonValueType.Number:
                    newValue = double.Parse(options.Value);
                    break;

                case JsonValueType.Boolean:
                    newValue = bool.Parse(options.Value);
                    break;

                case JsonValueType.Array:
                    newValue = JArray.Parse(options.Value);
                    break;

                case JsonValueType.Object:
                    newValue = JObject.Parse(options.Value);
                    break;

                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        if (token.Parent is JProperty property)
        {
            property.Value = newValue;
        }
        else if (token is JValue tokenValue)
        {
            tokenValue.Value = newValue;
        }

        var result = document.ToString(options.Indented ? Formatting.Indented : Formatting.None);

        return Task.FromResult(result);
    }
}

public class JsonTransformOptions
{
    public JsonTransformOptions()
    {
        Indented = true;
    }

    public bool Indented { get; set; }
    public string? Path { get; set; }
    public JsonValueType Type { get; set; }
    public string? Value { get; set; }
}

public enum JsonValueType
{
    String = 0,
    Number = 1,
    Boolean = 2,
    Array = 3,
    Object = 4
}
