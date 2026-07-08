using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class DeleteClientTest : FeatureTest<DeleteClient.Handler>
{
    public DeleteClientTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task Delete()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client = await createClientHandler.HandleAsync(new CreateClientRequest("Test"));

        var request = new DeleteClientRequest(client.Id);
        await Handler.HandleAsync(request);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var app = await applicationManager.FindByClientIdAsync(client.Id);
        Assert.Null(app);
    }

    [Fact]
    public async Task DeleteNonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteClientRequest("test")));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteClientRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteClientRequest(null!)));
    }
}
