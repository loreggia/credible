using System.Globalization;
using Credible.Transforms.Resources;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Credible.Transforms.Handlers;

public class JsonTransformHandler : TransformHandler<JsonTransformOptions>
{
    public override Task<string> ExecuteAsync(
        string input,
        JsonTransformOptions? options,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrEmpty(options?.Path))
        {
            return Task.FromResult(input);
        }

        var document = JObject.Parse(input);
        var token = document.SelectToken(options.Path);

        if (token == null && !options.IgnoreInvalidPath)
        {
            throw new InvalidOperationException(
                string.Format(CultureInfo.CurrentCulture, TransformErrorTexts.PathInvalid, options.Path)
            );
        }

        if (token != null)
        {
            var newValue = JToken.Parse("null");

            if (options.Value != null)
            {
                newValue = options.Type switch
                {
                    JsonValueType.String => options.Value,
                    JsonValueType.Number => double.Parse(options.Value, CultureInfo.InvariantCulture),
                    JsonValueType.Boolean => bool.Parse(options.Value),
                    JsonValueType.Array => JArray.Parse(options.Value),
                    JsonValueType.Object => JObject.Parse(options.Value),
                    _ => throw new ArgumentOutOfRangeException(nameof(options), "Invalid type."),
                };
            }

            if (token.Parent is JProperty property)
            {
                property.Value = newValue;
            }
            else if (token is JValue tokenValue)
            {
                tokenValue.Value = newValue;
            }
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

    public bool IgnoreInvalidPath { get; set; }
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
    Object = 4,
}
