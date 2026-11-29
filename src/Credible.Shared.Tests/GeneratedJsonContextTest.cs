using System.Text.Json;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;

namespace Credible.Shared.Tests;

public class GeneratedJsonContextTest
{
    [Test]
    public async Task Default_UsesApiJsonNaming()
    {
        var uid = Guid.NewGuid();
        var json =
            $$"""{"uid":"{{uid}}","name":"Secret","value":"Value","source":2,"kind":0,"file":null,"version":3,"expiry":null}""";

        var response = JsonSerializer.Deserialize(json, GeneratedJsonContext.Default.GetSecretValueResponse);

        await Assert
            .That(response)
            .IsEqualTo(new GetSecretValueResponse(uid, "Secret", "Value", SecretValueSource.Override) { Version = 3 });
        await Assert
            .That(JsonSerializer.Serialize(response!, GeneratedJsonContext.Default.GetSecretValueResponse))
            .IsEqualTo(json);
    }

    [Test]
    public async Task SecretValueWithoutSource_IsTheDefault()
    {
        // e.g. from a server without environments
        var json = """{"uid":"00000000-0000-0000-0000-000000000001","name":"Secret","value":"Value"}""";

        var response = JsonSerializer.Deserialize(json, GeneratedJsonContext.Default.GetSecretValueResponse);

        await Assert.That(response!.Source).IsEqualTo(SecretValueSource.Default);
    }
}
