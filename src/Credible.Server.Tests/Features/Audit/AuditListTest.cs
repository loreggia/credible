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

    [Test]
    public async Task List_ShowsTheEntityName_OrTheTableIfItHasNone()
    {
        await AddAuditAsync(1, "OpenIddictAuthorizations", "Create", "alice", Now.AddMinutes(-2));
        await AddAuditAsync(2, "AspNetUsers", "Update", "alice", Now.AddMinutes(-1));
        await AddAuditAsync(3, "SomethingNew", "Delete", "alice", Now);

        var response = await Handler.HandleAsync(new AuditListRequest(), CancellationToken.None);

        await Assert
            .That(response.Items.Select(a => a.Entity!))
            .IsEquivalentTo(["SomethingNew", "User", "Authorization"], CollectionOrdering.Matching);
        await Assert.That(response.Items[2].Table).IsEqualTo("OpenIddictAuthorizations");
    }

    [Test]
    public async Task List_ShowsSystem_ForChangesOfTheServer()
    {
        await AddAuditAsync(1, "OpenIddictApplications", "Update", AuditEntities.SystemUserId, Now);

        var response = await Handler.HandleAsync(new AuditListRequest(), CancellationToken.None);

        await Assert.That(response.Items.Single().UserName).IsEqualTo("System");
    }

    [Test]
    [Arguments("authoriz", "OpenIddictAuthorizations")]
    [Arguments("CLIENT", "OpenIddictApplications")]
    [Arguments("system", "Folder")]
    public async Task List_FindsEntries_ByEntityNameOrSystem(string filter, string expectedTable)
    {
        await AddAuditAsync(1, "OpenIddictAuthorizations", "Create", "alice", Now);
        await AddAuditAsync(2, "OpenIddictApplications", "Create", "alice", Now);
        await AddAuditAsync(3, "Folder", "Create", AuditEntities.SystemUserId, Now);

        var response = await Handler.HandleAsync(new AuditListRequest { Filter = filter }, CancellationToken.None);

        await Assert.That(response.Items.Select(a => a.Table!)).IsEquivalentTo([expectedTable]);
    }

    [Test]
    public async Task List_FilteredByDate_FromIncluded_ToExcluded()
    {
        await AddAuditAsync(1, "Table1", "Create", "alice", Now.AddHours(-2));
        await AddAuditAsync(2, "Table2", "Create", "alice", Now.AddHours(-1));
        await AddAuditAsync(3, "Table3", "Create", "alice", Now);

        // the bounds may be in any time zone
        var response = await Handler.HandleAsync(
            new AuditListRequest { From = Now.AddHours(-1).ToOffset(TimeSpan.FromHours(2)), To = Now },
            CancellationToken.None
        );

        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items.Single().Table).IsEqualTo("Table2");
    }

    [Test]
    public async Task List_FilteredByType()
    {
        await AddAuditAsync(1, "Secret", "Create", "alice", Now);
        await AddAuditAsync(2, "Secret", "Update", "alice", Now);
        await AddAuditAsync(3, "Secret", "Delete", "alice", Now);

        var response = await Handler.HandleAsync(
            new AuditListRequest { Type = AuditType.Update },
            CancellationToken.None
        );

        await Assert.That(response.Items.Select(a => a.Type)).IsEquivalentTo(["Update"]);
    }

    [Test]
    public async Task List_FilteredByUser()
    {
        await AddAuditAsync(1, "Secret", "Create", "alice", Now);
        await AddAuditAsync(2, "Secret", "Create", "alice2", Now);
        await AddAuditAsync(3, "Secret", "Create", AuditEntities.SystemUserId, Now);

        var response = await Handler.HandleAsync(new AuditListRequest { User = "alice" }, CancellationToken.None);

        await Assert.That(response.Items.Select(a => a.UserId)).IsEquivalentTo(["alice"]);
    }

    [Test]
    [Arguments("Client", "OpenIddictApplications")]
    [Arguments("secret value", "SecretValue")]
    [Arguments("Folder", "Folder")]
    public async Task List_FilteredByEntity_ByNameOrTable(string entity, string expectedTable)
    {
        await AddAuditAsync(1, "OpenIddictApplications", "Create", "alice", Now);
        await AddAuditAsync(2, "SecretValue", "Create", "alice", Now);
        await AddAuditAsync(3, "Folder", "Create", "alice", Now);
        await AddAuditAsync(4, "Secret", "Create", "alice", Now);

        var response = await Handler.HandleAsync(new AuditListRequest { Entity = entity }, CancellationToken.None);

        await Assert.That(response.Items.Select(a => a.Table!)).IsEquivalentTo([expectedTable]);
    }

    [Test]
    public async Task List_FiltersAndSearchCombine_WithPaging()
    {
        for (var i = 1; i <= 4; i++)
        {
            await AddAuditAsync(i, "Secret", "Create", "alice", Now.AddMinutes(i));
        }

        await AddAuditAsync(5, "Folder", "Create", "alice", Now);
        await AddAuditAsync(6, "Secret", "Create", "bob", Now);

        var response = await Handler.HandleAsync(
            new AuditListRequest
            {
                Entity = "Secret",
                Type = AuditType.Create,
                Filter = "ali",
                PageIndex = 1,
                PageSize = 3,
            },
            CancellationToken.None
        );

        await Assert.That(response.TotalCount).IsEqualTo(4);
        await Assert.That(response.Items.Count).IsEqualTo(1);
    }

    [Test]
    public async Task List_RefusesInvalidFilters()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new AuditListRequest { From = Now, To = Now }, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new AuditListRequest { Type = AuditType.None }, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new AuditListRequest { Type = (AuditType)99 }, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new AuditListRequest { Entity = new string('a', 257) }, CancellationToken.None)
        );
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
