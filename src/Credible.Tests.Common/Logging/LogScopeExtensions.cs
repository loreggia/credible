using System.Text.Json;

namespace Credible.Tests.Common.Logging;

public static class LogScopeExtensions
{
    public static string ToLogString(this IEnumerable<KeyValuePair<string, object?>> dict)
    {
        var result = new List<string>();

        foreach (var item in dict)
        {
            string? value;

            try
            {
                value = JsonSerializer.Serialize(item.Value);
            }
            catch
            {
                value = item.Value?.ToString();
            }

            result.Add($"'{item.Key}' = '{value}'");
        }

        return string.Join("; ", result);
    }
}
