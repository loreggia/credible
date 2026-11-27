using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Roles;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Roles;

public class RolesTest : FeatureTest
{
    private CreateRole.Handler CreateRole => ServiceProvider.GetRequiredService<CreateRole.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var roleManager = ServiceProvider.GetRequiredService<RoleManager<RoleEntity>>();
        await roleManager.CreateAsync(new RoleEntity { Name = SharedGlobals.Roles.Admin });
    }

    [Test]
    public async Task Create_Update_Delete()
    {
        UseAdminUser();

        var created = await CreateRole.HandleAsync(
            new CreateRoleRequest(
                "Transform editors",
                "Edit transforms",
                [
                    new AreaPermission(PermissionArea.Transforms, PermissionLevel.Write),
                    new AreaPermission(PermissionArea.Clients, PermissionLevel.Read),
                ]
            )
        );

        var detail = await ServiceProvider
            .GetRequiredService<RoleDetail.Handler>()
            .HandleAsync(new RoleDetailRequest(created.Uid));
        await Assert.That(detail.Name).IsEqualTo("Transform editors");
        await Assert.That(detail.Description).IsEqualTo("Edit transforms");
        await Assert
            .That(detail.Permissions)
            .IsEquivalentTo([
                new AreaPermission(PermissionArea.Transforms, PermissionLevel.Write),
                new AreaPermission(PermissionArea.Clients, PermissionLevel.Read),
            ]);

        await ServiceProvider
            .GetRequiredService<UpdateRole.Handler>()
            .HandleAsync(
                new UpdateRoleRequest(
                    created.Uid,
                    "Transform readers",
                    null,
                    [
                        new AreaPermission(PermissionArea.Transforms, PermissionLevel.Read),
                        new AreaPermission(PermissionArea.Clients, PermissionLevel.None),
                    ]
                )
            );

        detail = await ServiceProvider
            .GetRequiredService<RoleDetail.Handler>()
            .HandleAsync(new RoleDetailRequest(created.Uid));
        await Assert.That(detail.Name).IsEqualTo("Transform readers");
        await Assert.That(detail.Description).IsNull();
        await Assert
            .That(detail.Permissions)
            .IsEquivalentTo([new AreaPermission(PermissionArea.Transforms, PermissionLevel.Read)]);

        await ServiceProvider.GetRequiredService<DeleteRole.Handler>().HandleAsync(new DeleteRoleRequest(created.Uid));

        await Assert.That(await DbContext.Roles.AnyAsync(r => r.Uid == created.Uid)).IsFalse();
        await Assert.That(await DbContext.RolePermissions.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task List_MarksAdminRoleAsBuiltIn()
    {
        UseAdminUser();
        await CreateRole.HandleAsync(new CreateRoleRequest("Auditors", null, null));

        var list = await ServiceProvider.GetRequiredService<RoleList.Handler>().HandleAsync(new RoleListRequest());

        await Assert.That(list.TotalCount).IsEqualTo(2);
        await Assert.That(list.Items.Single(r => r.Name == SharedGlobals.Roles.Admin).IsBuiltIn).IsTrue();
        await Assert.That(list.Items.Single(r => r.Name == "Auditors").IsBuiltIn).IsFalse();
    }

    [Test]
    public async Task List_NeedsReadOnUsersOrGroups()
    {
        await Assert
            .ThrowsAsync<ApiException>(() =>
                ServiceProvider.GetRequiredService<RoleList.Handler>().HandleAsync(new RoleListRequest())
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);

        await GrantAreaAsync(PermissionArea.UserGroups, PermissionLevel.Read);

        var list = await ServiceProvider.GetRequiredService<RoleList.Handler>().HandleAsync(new RoleListRequest());
        await Assert.That(list.TotalCount).IsGreaterThan(0);
    }

    [Test]
    public async Task NonAdmin_CantManageRoles()
    {
        await GrantAreasAsync(
            Enum.GetValues<PermissionArea>().Select(a => new AreaPermission(a, PermissionLevel.Write))
        );

        await Assert
            .ThrowsAsync<ApiException>(() => CreateRole.HandleAsync(new CreateRoleRequest("Role", null, null)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AdminRole_IsProtected()
    {
        UseAdminUser();
        var adminRole = await DbContext.Roles.SingleAsync(r => r.Name == SharedGlobals.Roles.Admin);

        await Assert
            .ThrowsAsync<ApiException>(() =>
                ServiceProvider
                    .GetRequiredService<UpdateRole.Handler>()
                    .HandleAsync(new UpdateRoleRequest(adminRole.Uid, "Renamed", null, null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                ServiceProvider
                    .GetRequiredService<DeleteRole.Handler>()
                    .HandleAsync(new DeleteRoleRequest(adminRole.Uid))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateRole.HandleAsync(new CreateRoleRequest(SharedGlobals.Roles.Admin, null, null))
        );
    }

    [Test]
    public async Task Create_DuplicateArea_IsInvalid()
    {
        UseAdminUser();

        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateRole.HandleAsync(
                new CreateRoleRequest(
                    "Role",
                    null,
                    [
                        new AreaPermission(PermissionArea.Audit, PermissionLevel.Read),
                        new AreaPermission(PermissionArea.Audit, PermissionLevel.Write),
                    ]
                )
            )
        );
    }

    [Test]
    [Arguments(PermissionArea.Audit, PermissionLevel.Write)]
    [Arguments(PermissionArea.Folders, PermissionLevel.Read)]
    public async Task Create_LevelWithoutMeaningForTheArea_IsInvalid(PermissionArea area, PermissionLevel level)
    {
        UseAdminUser();

        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateRole.HandleAsync(new CreateRoleRequest("Role", null, [new AreaPermission(area, level)]))
        );
    }
}
