using System.Text.Json;
using System.Text.Json.Serialization;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Api;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(GetSecretValueResponse))]
[JsonSerializable(typeof(ExecuteTransformRequest))]
[JsonSerializable(typeof(ExecuteTransformResponse))]
public partial class JsonTypes : JsonSerializerContext
{
}
