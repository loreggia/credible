using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class CreateClientTest : FeatureTest<CreateClient.Handler>
{
    [Test]
    public async Task CreateClient()
    {
        var request = new CreateClientRequest("Test");

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Name).IsEqualTo("Test");
        await Assert.That(response.Id).IsNotNullOrEmpty();
        await Assert.That(response.Secret).IsNotNullOrEmpty();

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var clientApplication = await applicationManager.FindByClientIdAsync(response.Id);
        Assert.NotNull(clientApplication);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateClientRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateClientRequest(null!)));
    }
}
