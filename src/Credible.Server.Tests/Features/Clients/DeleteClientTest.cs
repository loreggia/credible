using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class DeleteClientTest : FeatureTest<DeleteClient.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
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

    [Test]
    public async Task DeleteNonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteClientRequest("test")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteClientRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteClientRequest(null!)));
    }
}
