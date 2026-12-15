using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using static Credible.Server.Tests.Features.Clients.FederatedCredentialTestData;

namespace Credible.Server.Tests.Features.Clients;

public class RemoveFederatedCredentialTest : FeatureTest<RemoveFederatedCredential.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    protected override bool UseAuditInterceptor => true;

    private AddFederatedCredential.Handler AddHandler =>
        ServiceProvider.GetRequiredService<AddFederatedCredential.Handler>();

    [Test]
    public async Task Remove_DeletesOnlyThatCredential()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        var removed = await AddHandler.HandleAsync(GitHub(clientId));
        var kept = await AddHandler.HandleAsync(GitHub(clientId, subject: "repo:org/repo:pull_request"));

        await Handler.HandleAsync(new RemoveFederatedCredentialRequest(clientId, removed.Uid));

        var uids = await DbContext.FederatedCredentials.Select(c => c.Uid).ToListAsync();
        await Assert.That(uids).IsEquivalentTo([kept.Uid]);
        await Assert
            .That(await DbContext.Audit.AnyAsync(a => a.Table == "FederatedCredential" && a.Type == "Delete"))
            .IsTrue();
    }

    [Test]
    public async Task Remove_NonExisting_IsNotFound()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        var added = await AddHandler.HandleAsync(GitHub(clientId));

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new RemoveFederatedCredentialRequest(clientId, Guid.NewGuid()))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new RemoveFederatedCredentialRequest("x", added.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new RemoveFederatedCredentialRequest("", Guid.NewGuid()))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new RemoveFederatedCredentialRequest("a", Guid.Empty))
        );
    }
}
