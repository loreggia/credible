using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Secrets;

public class SecretListTest : FeatureTest<SecretList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task List_OnlyTheFolder_SortedFilteredAndPaged()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var other = await ServiceProvider.CreateFolderAsync("Other");
        foreach (var name in new[] { "Db-Password", "Api-Key", "Db-User" })
        {
            await ServiceProvider.CreateSecretAsync(folder.Uid, name);
        }
        await ServiceProvider.CreateSecretAsync(other.Uid, "Db-Other");

        var all = await Handler.HandleAsync(new SecretListRequest(folder.Uid));
        await Assert.That(all.TotalCount).IsEqualTo(3);
        await Assert
            .That(all.Items.Select(s => s.Name))
            .IsEquivalentTo(["Api-Key", "Db-Password", "Db-User"], CollectionOrdering.Matching);
        await Assert.That(all.Items[0].Name).IsEqualTo("Api-Key");

        var filtered = await Handler.HandleAsync(new SecretListRequest(folder.Uid) { Filter = "DB" });
        await Assert.That(filtered.TotalCount).IsEqualTo(2);
        await Assert
            .That(filtered.Items.Select(s => s.Name))
            .IsEquivalentTo(["Db-Password", "Db-User"], CollectionOrdering.Matching);

        var page = await Handler.HandleAsync(new SecretListRequest(folder.Uid) { PageIndex = 1, PageSize = 2 });
        await Assert.That(page.Items.Single().Name).IsEqualTo("Db-User");
    }

    [Test]
    public async Task List_WithoutPermission_IsForbidden()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new SecretListRequest(folder.Uid))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task List_MissingFolder_IsNotFound()
    {
        UseAdminUser();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new SecretListRequest(Guid.NewGuid()))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
