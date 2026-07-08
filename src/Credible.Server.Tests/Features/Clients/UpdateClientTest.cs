using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class UpdateClientTest : FeatureTest<UpdateClient.Handler>
{
    public UpdateClientTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UpdateClientRequest("invalid-id", "Name")));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Update()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client = await createClientHandler.HandleAsync(new CreateClientRequest("Name"));

        var request = new UpdateClientRequest(client.Id, "NewName");
        await Handler.HandleAsync(request);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var updatedClient = await applicationManager.FindByClientIdAsync(client.Id);
        var name = await applicationManager.GetDisplayNameAsync(updatedClient!);
        Assert.Equal("NewName", name);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateClientRequest("", "Test")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateClientRequest(null!, "Test")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateClientRequest("id", "")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateClientRequest("id", null!)));
    }
}
