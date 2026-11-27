using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Clients;

public class ResetClientSecretTest : FeatureTest<ResetClientSecret.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new ResetClientSecretRequest("asdf")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ResetSecret()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client = await createClientHandler.HandleAsync(new CreateClientRequest("Test"));
        var initialSecret = client.Secret;

        var request = new ResetClientSecretRequest(client.Id);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response.Secret);
        await Assert.That(response.Secret).IsNotEqualTo(initialSecret);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new ResetClientSecretRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new ResetClientSecretRequest(null!)));
    }
}
