using System.Globalization;
using System.Text.RegularExpressions;
using Credible.Transforms.Resources;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Transforms.Handlers;

public class TextTransformHandler : TransformHandler<TextTransformOptions>
{
    /// <summary>
    /// How long a regular expression may run on one input before it's stopped. The expressions come from transform
    /// definitions, so this stops a pattern with catastrophic backtracking (ReDoS) from blocking a server thread.
    /// </summary>
    public static readonly TimeSpan DefaultMatchTimeout = TimeSpan.FromSeconds(2);

    private readonly TimeSpan _matchTimeout;

    [ActivatorUtilitiesConstructor]
    public TextTransformHandler()
        : this(DefaultMatchTimeout) { }

    /// <summary>
    /// Creates a handler with a different regular expression timeout than <see cref="DefaultMatchTimeout"/>.
    /// </summary>
    /// <param name="matchTimeout">How long a regular expression may run before it's stopped.</param>
    public TextTransformHandler(TimeSpan matchTimeout)
    {
        _matchTimeout = matchTimeout;
    }

    public override Task<string> ExecuteAsync(
        string input,
        TextTransformOptions? options,
        CancellationToken cancellationToken = default
    )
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
            var regexOptions = options.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
            var regex = new Regex(options.Expression, regexOptions, _matchTimeout);
            try
            {
                result = regex.Replace(input, options.Value ?? string.Empty);
            }
            catch (RegexMatchTimeoutException ex)
            {
                throw new InvalidOperationException(
                    string.Format(
                        CultureInfo.CurrentCulture,
                        TransformErrorTexts.RegexTimeout,
                        options.Expression,
                        _matchTimeout.TotalSeconds.ToString("0.###", CultureInfo.CurrentCulture)
                    ),
                    ex
                );
            }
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
    RegEx = 1,
}
