using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;

namespace Credible.Server.Tests.Features.Clients;

public class ResetClientSecretTest : FeatureTest<ResetClientSecret.Handler>
{
    public ResetClientSecretTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new ResetClientSecretRequest("asdf")));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task ResetSecret()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client = await createClientHandler.HandleAsync(new CreateClientRequest("Test"));
        var initialSecret = client.Secret;

        var request = new ResetClientSecretRequest(client.Id);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response.Secret);
        Assert.NotEqual(initialSecret, response.Secret);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new ResetClientSecretRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new ResetClientSecretRequest(null!)));
    }
}
