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
        var json = $$"""{"uid":"{{uid}}","name":"Secret","value":"Value"}""";

        var response = JsonSerializer.Deserialize(json, GeneratedJsonContext.Default.GetSecretValueResponse);

        await Assert.That(response).IsEqualTo(new GetSecretValueResponse(uid, "Secret", "Value"));
        await Assert
            .That(JsonSerializer.Serialize(response!, GeneratedJsonContext.Default.GetSecretValueResponse))
            .IsEqualTo(json);
    }
}
