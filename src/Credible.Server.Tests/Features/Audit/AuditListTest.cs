using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Audit;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using OpenIddict.EntityFrameworkCore.Models;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Audit;

public class AuditListTest : FeatureTest<AuditList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Audit, PermissionLevel.Read)];

    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task List_NewestFirst_WithoutTokenTable()
    {
        await AddAuditAsync(1, "Secret", "Create", "alice", Now.AddMinutes(-2));
        await AddAuditAsync(2, "OpenIddictTokens", "Create", "client", Now.AddMinutes(-1));
        await AddAuditAsync(3, "Folder", "Update", "bob", Now);

        var response = await Handler.HandleAsync(new AuditListRequest(), CancellationToken.None);

        await Assert.That(response.TotalCount).IsEqualTo(2);
        await Assert
            .That(response.Items.Select(a => a.Table!))
            .IsEquivalentTo(["Folder", "Secret"], CollectionOrdering.Matching);
        await Assert.That(response.Items[0].Table).IsEqualTo("Folder");
    }

    [Test]
    [Arguments("secret")]
    [Arguments("ALICE")]
    [Arguments("creat")]
    public async Task List_FilterIgnoresCase(string filter)
    {
        await AddAuditAsync(1, "Secret", "Create", "alice", Now);
        await AddAuditAsync(2, "Folder", "Update", "bob", Now);

        var response = await Handler.HandleAsync(new AuditListRequest { Filter = filter }, CancellationToken.None);

        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items.Single().Table).IsEqualTo("Secret");
    }

    [Test]
    public async Task List_Paged()
    {
        for (var i = 1; i <= 5; i++)
        {
            await AddAuditAsync(i, $"Table{i}", "Create", "alice", Now.AddMinutes(i));
        }

        var response = await Handler.HandleAsync(
            new AuditListRequest { PageIndex = 1, PageSize = 2 },
            CancellationToken.None
        );

        await Assert.That(response.TotalCount).IsEqualTo(5);
        await Assert
            .That(response.Items.Select(a => a.Table!))
            .IsEquivalentTo(["Table3", "Table2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task List_ShowsTheNamesOfUsersAndClients()
    {
        var user = await AddUserAsync("alice@example.com");
        var clientId = await AddClientAsync("Build pipeline");
        await AddAuditAsync(1, "Secret", "Create", user.ToString(), Now.AddMinutes(-2));
        await AddAuditAsync(2, "Folder", "Update", clientId, Now.AddMinutes(-1));
        await AddAuditAsync(3, "Folder", "Delete", Guid.NewGuid().ToString(), Now);

        var response = await Handler.HandleAsync(new AuditListRequest(), CancellationToken.None);

        // a user or client that no longer exists has no name
        await Assert
            .That(response.Items.Select(a => a.UserName))
            .IsEquivalentTo([null, "Build pipeline", "alice@example.com"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("ALICE@")]
    [Arguments("pipeline")]
    public async Task List_FindsEntries_ByTheNameOfTheirUserOrClient(string filter)
    {
        var user = await AddUserAsync("alice@example.com");
        var clientId = await AddClientAsync("Build pipeline");
        await AddAuditAsync(1, "Secret", "Create", user.ToString(), Now);
        await AddAuditAsync(2, "Folder", "Update", clientId, Now);
        await AddAuditAsync(3, "Folder", "Delete", "bob", Now);

        var response = await Handler.HandleAsync(new AuditListRequest { Filter = filter }, CancellationToken.None);

        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items.Single().UserId).IsEqualTo(filter == "pipeline" ? clientId : user.ToString());
    }

    private async Task<Guid> AddUserAsync(string email)
    {
        var user = new UserEntity { UserName = email, Email = email };
        DbContext.Users.Add(user);
        await DbContext.SaveChangesAsync();
        return user.Uid;
    }

    private async Task<string> AddClientAsync(string name)
    {
        var clientId = Guid.NewGuid().ToString();
        DbContext
            .Set<OpenIddictEntityFrameworkCoreApplication>()
            .Add(new OpenIddictEntityFrameworkCoreApplication { ClientId = clientId, DisplayName = name });
        await DbContext.SaveChangesAsync();
        return clientId;
    }

    private async Task AddAuditAsync(long id, string table, string type, string userId, DateTimeOffset date)
    {
        DbContext.Audit.Add(
            new AuditEntity
            {
                Id = id,
                Table = table,
                Type = type,
                UserId = userId,
                Date = date,
            }
        );
        await DbContext.SaveChangesAsync();
    }
}
