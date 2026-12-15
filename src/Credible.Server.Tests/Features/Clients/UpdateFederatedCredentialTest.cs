using Credible.Server.Features.Clients;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using static Credible.Server.Tests.Features.Clients.FederatedCredentialTestData;

namespace Credible.Server.Tests.Features.Clients;

public class UpdateFederatedCredentialTest : FeatureTest<UpdateFederatedCredential.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    private AddFederatedCredential.Handler AddHandler =>
        ServiceProvider.GetRequiredService<AddFederatedCredential.Handler>();

    [Test]
    public async Task Update_ChangesTheValues()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        var added = await AddHandler.HandleAsync(GitHub(clientId));

        var updated = await Handler.HandleAsync(
            GitHub(clientId, subject: "repo:org/repo:environment:prod", uid: added.Uid, name: "Production")
        );

        await Assert.That(updated.Uid).IsEqualTo(added.Uid);
        var stored = await DbContext.FederatedCredentials.AsNoTracking().SingleAsync();
        await Assert.That(stored.Name).IsEqualTo("Production");
        await Assert.That(stored.Subject).IsEqualTo("repo:org/repo:environment:prod");
    }

    [Test]
    public async Task Update_KeepingItsOwnValues_IsNoConflict()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        var added = await AddHandler.HandleAsync(GitHub(clientId));

        var updated = await Handler.HandleAsync(GitHub(clientId, uid: added.Uid, name: "Renamed"));

        await Assert.That(updated.Name).IsEqualTo("Renamed");
    }

    [Test]
    public async Task Update_ToTheValuesOfAnother_IsAConflict()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        await AddHandler.HandleAsync(GitHub(clientId));
        var other = await AddHandler.HandleAsync(GitHub(clientId, subject: "repo:org/repo:pull_request"));

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(GitHub(clientId, uid: other.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Update_ACredentialOfAnotherClient_IsNotFound()
    {
        var first = await CreateClientAsync(ServiceProvider, "First");
        var second = await CreateClientAsync(ServiceProvider, "Second");
        var added = await AddHandler.HandleAsync(GitHub(first));

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(GitHub(second, uid: added.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId, uid: Guid.Empty)));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(GitHub(clientId, uid: Guid.NewGuid(), issuer: "https://evil.example.com"))
        );
    }
}
