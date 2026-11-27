using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Audit;
using Credible.Server.Features.Clients;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Transforms;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Server.Services;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Roles;

/// <summary>
/// The levels users get on the areas through their roles, and the handlers that check them.
/// </summary>
public class AreaPermissionTest : FeatureTest
{
    private IPermissionService PermissionService => ServiceProvider.GetRequiredService<IPermissionService>();

    [Test]
    public async Task NewUser_HasNoAreaPermissions()
    {
        var permissions = await PermissionService.GetAreaPermissionsAsync();

        await Assert.That(permissions.Values).All().Satisfy(l => l.IsEqualTo(PermissionLevel.None));
    }

    [Test]
    public async Task Admin_HasWriteEverywhere()
    {
        UseAdminUser();

        var permissions = await PermissionService.GetAreaPermissionsAsync();

        await Assert.That(permissions.Values).All().Satisfy(l => l.IsEqualTo(PermissionLevel.Write));
    }

    [Test]
    public async Task Client_HasNoAreaPermissions()
    {
        UseClient();

        var permissions = await PermissionService.GetAreaPermissionsAsync();

        await Assert.That(permissions.Values).All().Satisfy(l => l.IsEqualTo(PermissionLevel.None));
    }

    [Test]
    public async Task DirectRole_GrantsItsLevels()
    {
        await GrantAreasAsync([
            new AreaPermission(PermissionArea.Transforms, PermissionLevel.Write),
            new AreaPermission(PermissionArea.Clients, PermissionLevel.Read),
        ]);

        await Assert
            .That(await PermissionService.GetAreaPermissionAsync(PermissionArea.Transforms))
            .IsEqualTo(PermissionLevel.Write);
        await Assert
            .That(await PermissionService.GetAreaPermissionAsync(PermissionArea.Clients))
            .IsEqualTo(PermissionLevel.Read);
        await Assert
            .That(await PermissionService.GetAreaPermissionAsync(PermissionArea.Users))
            .IsEqualTo(PermissionLevel.None);
    }

    [Test]
    public async Task GroupRole_GrantsItsLevels()
    {
        var user = await EnsureUserAsync();
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Audit, PermissionLevel.Read)]);
        DbContext.UserGroups.Add(
            new UserGroupEntity
            {
                Name = "Auditors",
                Users = [user],
                Roles = [role],
            }
        );
        await DbContext.SaveChangesAsync();

        await Assert
            .That(await PermissionService.GetAreaPermissionAsync(PermissionArea.Audit))
            .IsEqualTo(PermissionLevel.Read);
    }

    [Test]
    public async Task SeveralRoles_HighestLevelWins()
    {
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Read);
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Write);

        await Assert
            .That(await PermissionService.GetAreaPermissionAsync(PermissionArea.Clients))
            .IsEqualTo(PermissionLevel.Write);
    }

    [Test]
    public async Task OtherUsersRoles_DontCount()
    {
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Write, Guid.NewGuid());

        await Assert
            .That(await PermissionService.GetAreaPermissionAsync(PermissionArea.Clients))
            .IsEqualTo(PermissionLevel.None);
    }

    [Test]
    public async Task WithoutRole_AreaHandlersAreForbidden()
    {
        await AssertForbiddenAsync(() =>
            ServiceProvider.GetRequiredService<TransformList.Handler>().HandleAsync(new TransformListRequest())
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider.GetRequiredService<ClientList.Handler>().HandleAsync(new ClientListRequest())
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider.GetRequiredService<UserList.Handler>().HandleAsync(new UserListRequest())
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider.GetRequiredService<UserGroupList.Handler>().HandleAsync(new UserGroupListRequest())
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider
                .GetRequiredService<AuditList.Handler>()
                .HandleAsync(new AuditListRequest(), CancellationToken.None)
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider
                .GetRequiredService<CreateFolder.Handler>()
                .HandleAsync(new CreateFolderRequest("Root", null, null))
        );
    }

    [Test]
    public async Task ReadRole_CanListButNotChange()
    {
        await GrantAreasAsync([
            new AreaPermission(PermissionArea.Transforms, PermissionLevel.Read),
            new AreaPermission(PermissionArea.Clients, PermissionLevel.Read),
        ]);

        var transforms = await ServiceProvider
            .GetRequiredService<TransformList.Handler>()
            .HandleAsync(new TransformListRequest());
        await Assert.That(transforms.TotalCount).IsEqualTo(0);
        var clients = await ServiceProvider
            .GetRequiredService<ClientList.Handler>()
            .HandleAsync(new ClientListRequest());
        await Assert.That(clients.TotalCount).IsEqualTo(0);

        await AssertForbiddenAsync(() =>
            ServiceProvider
                .GetRequiredService<CreateTransform.Handler>()
                .HandleAsync(new CreateTransformRequest("Transform", []))
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider.GetRequiredService<CreateClient.Handler>().HandleAsync(new CreateClientRequest("Client"))
        );
    }

    [Test]
    public async Task WriteRole_CanChange()
    {
        await GrantAreasAsync([
            new AreaPermission(PermissionArea.Clients, PermissionLevel.Write),
            new AreaPermission(PermissionArea.Folders, PermissionLevel.Write),
        ]);

        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Client"));
        await Assert.That(client.Name).IsEqualTo("Client");

        var folder = await ServiceProvider
            .GetRequiredService<CreateFolder.Handler>()
            .HandleAsync(new CreateFolderRequest("Root", null, null));
        await Assert.That(folder.ParentUid).IsNull();
    }

    [Test]
    public async Task Client_CanListTransformsButNotCreateRootFolders()
    {
        UseClient();

        var transforms = await ServiceProvider
            .GetRequiredService<TransformList.Handler>()
            .HandleAsync(new TransformListRequest());
        await Assert.That(transforms.TotalCount).IsEqualTo(0);

        await AssertForbiddenAsync(() =>
            ServiceProvider
                .GetRequiredService<CreateFolder.Handler>()
                .HandleAsync(new CreateFolderRequest("Root", null, null))
        );
    }

    private static async Task AssertForbiddenAsync(Func<Task> action)
    {
        await Assert
            .ThrowsAsync<ApiException>(action)
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }
}
