using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class CreateClientTest : FeatureTest<CreateClient.Handler>
{
    public CreateClientTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task CreateClient()
    {
        var request = new CreateClientRequest("Test");

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Test", response.Name);
        Assert.NotEmpty(response.Id);
        Assert.NotEmpty(response.Secret);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var clientApplication = await applicationManager.FindByClientIdAsync(response.Id);
        Assert.NotNull(clientApplication);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateClientRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateClientRequest(null!)));
    }
}
