using System.Text.Json;

namespace Credible.Server.Features.Transforms;

public static class Shared
{
    public static Dictionary<string, string?>? DeserializeOptions(string? options)
    {
        if (options == null)
        {
            return null;
        }

        return JsonSerializer.Deserialize<Dictionary<string, string?>?>(options);
    }

    public static string? SerializeOptions(IDictionary<string, string?>? options)
    {
        if (options == null)
        {
            return null;
        }

        return JsonSerializer.Serialize(options);
    }
}
