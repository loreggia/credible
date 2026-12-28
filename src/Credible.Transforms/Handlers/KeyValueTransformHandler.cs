using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Credible.Transforms.Resources;

namespace Credible.Transforms.Handlers;

/// <summary>
/// Sets the value of a key in a <c>key=value</c> file such as <c>.env</c> or <c>.properties</c>. Blank lines, comments
/// (<c>#</c> and <c>!</c>), the other keys, an <c>export</c> prefix and the spacing around the separator are kept.
/// </summary>
public partial class KeyValueTransformHandler : TransformHandler<KeyValueTransformOptions>
{
    public override Task<string> ExecuteAsync(
        string input,
        KeyValueTransformOptions? options,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrEmpty(options?.Key))
        {
            return Task.FromResult(input);
        }

        var separator = string.IsNullOrEmpty(options.Separator) ? "=" : options.Separator;
        var value = Format(options.Value ?? string.Empty, options.Quote);

        // split into lines, keeping each line ending
        var lines = LineRegex().Matches(input).Select(m => (Text: m.Groups["text"].Value, End: m.Groups["end"].Value));
        var result = new StringBuilder();
        var found = false;
        var lastEnd = "\n";

        foreach (var (text, end) in lines)
        {
            if (end.Length > 0)
            {
                lastEnd = end;
            }

            if (TryGetValueStart(text, options.Key, separator, out var valueStart))
            {
                found = true;
                result.Append(text.AsSpan(0, valueStart)).Append(value).Append(end);
            }
            else
            {
                result.Append(text).Append(end);
            }
        }

        if (!found)
        {
            switch (options.MissingKey)
            {
                case MissingKeyBehavior.Fail:
                    throw new InvalidOperationException(
                        string.Format(CultureInfo.CurrentCulture, TransformErrorTexts.KeyNotFound, options.Key)
                    );
                case MissingKeyBehavior.Ignore:
                    return Task.FromResult(input);
                case MissingKeyBehavior.Add:
                    if (result.Length > 0 && !input.EndsWith('\n'))
                    {
                        result.Append(lastEnd);
                    }

                    result.Append(options.Key).Append(separator).Append(value).Append(lastEnd);
                    break;
            }
        }

        return Task.FromResult(result.ToString());
    }

    /// <summary>
    /// Finds where the value starts if <paramref name="line"/> sets <paramref name="key"/>.
    /// </summary>
    private static bool TryGetValueStart(string line, string key, string separator, out int valueStart)
    {
        valueStart = 0;

        var start = line.Length - line.TrimStart().Length;
        var rest = line.AsSpan(start);

        if (rest.IsEmpty || rest[0] is '#' or '!')
        {
            return false;
        }

        if (rest.StartsWith("export ", StringComparison.Ordinal))
        {
            var exportLength = "export ".Length;
            exportLength += rest[exportLength..].Length - rest[exportLength..].TrimStart().Length;
            start += exportLength;
            rest = rest[exportLength..];
        }

        var separatorIndex = rest.IndexOf(separator, StringComparison.Ordinal);
        if (separatorIndex < 0 || !rest[..separatorIndex].Trim().SequenceEqual(key))
        {
            return false;
        }

        // keep the spaces after the separator
        var afterSeparator = rest[(separatorIndex + separator.Length)..];
        valueStart =
            start + separatorIndex + separator.Length + afterSeparator.Length - afterSeparator.TrimStart().Length;
        return true;
    }

    private static string Format(string value, bool quote) =>
        quote ? $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"" : value;

    [GeneratedRegex(@"(?<text>[^\r\n]*)(?<end>\r\n|\n|\r|$)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LineRegex();
}

public class KeyValueTransformOptions
{
    /// <summary>
    /// The key to set, compared case-sensitively.
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// What to do if the key doesn't exist.
    /// </summary>
    public MissingKeyBehavior MissingKey { get; set; }

    /// <summary>
    /// Put the value in double quotes, escaping <c>"</c> and <c>\</c> (e.g. for values with spaces in <c>.env</c>
    /// files).
    /// </summary>
    public bool Quote { get; set; }

    /// <summary>
    /// The separator between key and value [default: <c>=</c>].
    /// </summary>
    public string? Separator { get; set; }

    /// <summary>
    /// The new value.
    /// </summary>
    public string? Value { get; set; }
}

public enum MissingKeyBehavior
{
    Fail = 0,
    Ignore = 1,
    Add = 2,
}
