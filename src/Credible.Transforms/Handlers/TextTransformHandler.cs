using System.Text.RegularExpressions;

namespace Credible.Transforms.Handlers;

public class TextTransformHandler : TransformHandler<TextTransformOptions>
{
    public override Task<string> ExecuteAsync(string input, TextTransformOptions? options, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(options?.Expression))
        {
            return Task.FromResult(input);
        }

        var result = input;

        if (options.Mode == TextTransformMode.Replace)
        {
            var comparisonOptions = options.IgnoreCase
                ? StringComparison.InvariantCultureIgnoreCase
                : StringComparison.InvariantCulture;
            result = input.Replace(options.Expression, options.Value, comparisonOptions);
        }
        else if (options.Mode == TextTransformMode.RegEx)
        {
            var regexOptions = options.IgnoreCase
                ? RegexOptions.IgnoreCase
                : RegexOptions.None;
            var regex = new Regex(options.Expression, regexOptions);
            result = regex.Replace(input, options.Value ?? string.Empty);
        }

        return Task.FromResult(result);
    }
}

public class TextTransformOptions
{
    public string? Expression { get; set; }
    public bool IgnoreCase { get; set; }
    public TextTransformMode Mode { get; set; }
    public string? Value { get; set; }
}

public enum TextTransformMode
{
    Replace = 0,
    RegEx = 1
}
