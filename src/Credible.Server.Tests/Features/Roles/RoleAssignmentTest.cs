using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Roles;

/// <summary>
/// Users who manage users or groups but aren't administrators can't grant more than they have.
/// </summary>
public class RoleAssignmentTest : FeatureTest
{
    private CreateUser.Handler CreateUser => ServiceProvider.GetRequiredService<CreateUser.Handler>();
    private UpdateUserGroup.Handler UpdateUserGroup => ServiceProvider.GetRequiredService<UpdateUserGroup.Handler>();
    private UpdateUser.Handler UpdateUser => ServiceProvider.GetRequiredService<UpdateUser.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var roleManager = ServiceProvider.GetRequiredService<RoleManager<RoleEntity>>();
        await roleManager.CreateAsync(new RoleEntity { Name = SharedGlobals.Roles.Admin });
    }

    [Test]
    public async Task Admin_AssignsAnyRole()
    {
        UseAdminUser();
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Users, PermissionLevel.Write)]);

        var user = await CreateUser.HandleAsync(new CreateUserRequest("user@localhost", false, null, [role.Uid]));

        var entity = await DbContext.Users.Include(u => u.Roles).SingleAsync(u => u.Uid == user.Uid);
        await Assert.That(entity.Roles.Select(r => r.Uid)).IsEquivalentTo([role.Uid]);
    }

    [Test]
    public async Task NonAdmin_AssignsRoleWithinOwnLevels()
    {
        await GrantAreasAsync([
            new AreaPermission(PermissionArea.Users, PermissionLevel.Write),
            new AreaPermission(PermissionArea.Transforms, PermissionLevel.Write),
        ]);
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Transforms, PermissionLevel.Read)]);

        var user = await CreateUser.HandleAsync(new CreateUserRequest("user@localhost", false, null, [role.Uid]));

        var entity = await DbContext.Users.Include(u => u.Roles).SingleAsync(u => u.Uid == user.Uid);
        await Assert.That(entity.Roles.Select(r => r.Uid)).IsEquivalentTo([role.Uid]);
    }

    [Test]
    public async Task NonAdmin_CantAssignHigherRole()
    {
        await GrantAreaAsync(PermissionArea.Users, PermissionLevel.Write);
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Clients, PermissionLevel.Write)]);

        await AssertForbiddenAsync(() =>
            CreateUser.HandleAsync(new CreateUserRequest("user@localhost", false, null, [role.Uid]))
        );
        await Assert.That(await DbContext.Users.AnyAsync(u => u.Email == "user@localhost")).IsFalse();
    }

    [Test]
    public async Task NonAdmin_CantGiveThemselvesAHigherRole()
    {
        await GrantAreaAsync(PermissionArea.Users, PermissionLevel.Write);
        var me = await EnsureUserAsync();
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Audit, PermissionLevel.Read)]);
        var ownRoles = me.Roles.Select(r => r.Uid).ToList();

        await AssertForbiddenAsync(() =>
            UpdateUser.HandleAsync(new UpdateUserRequest(me.Uid, me.Email!, false, null, [.. ownRoles, role.Uid]))
        );
    }

    [Test]
    public async Task NonAdmin_CantCreateAdmin()
    {
        await GrantAreaAsync(PermissionArea.Users, PermissionLevel.Write);

        await AssertForbiddenAsync(() => CreateUser.HandleAsync(new CreateUserRequest("user@localhost", true, null)));
    }

    [Test]
    public async Task NonAdmin_CantChangeAdmin()
    {
        UseAdminUser();
        var admin = await CreateUser.HandleAsync(new CreateUserRequest("admin@localhost", true, null));
        UseNormalUser();
        await GrantAreaAsync(PermissionArea.Users, PermissionLevel.Write);

        await AssertForbiddenAsync(() =>
            UpdateUser.HandleAsync(new UpdateUserRequest(admin.Uid, "other@localhost", true, null))
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider.GetRequiredService<DeleteUser.Handler>().HandleAsync(new DeleteUserRequest(admin.Uid))
        );
        await AssertForbiddenAsync(() =>
            ServiceProvider
                .GetRequiredService<ResetUserPassword.Handler>()
                .HandleAsync(new ResetUserPasswordRequest(admin.Uid, true))
        );
    }

    [Test]
    public async Task NonAdmin_CantMakeUserAdmin()
    {
        UseAdminUser();
        var user = await CreateUser.HandleAsync(new CreateUserRequest("user@localhost", false, null));
        UseNormalUser();
        await GrantAreaAsync(PermissionArea.Users, PermissionLevel.Write);

        await AssertForbiddenAsync(() =>
            UpdateUser.HandleAsync(new UpdateUserRequest(user.Uid, user.Email, true, null))
        );
    }

    [Test]
    public async Task LastAdmin_CantBeRemoved()
    {
        UseAdminUser();
        var admin = await CreateUser.HandleAsync(new CreateUserRequest("admin@localhost", true, null));

        await Assert
            .ThrowsAsync<ApiException>(() =>
                UpdateUser.HandleAsync(new UpdateUserRequest(admin.Uid, admin.Email, false, null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                ServiceProvider.GetRequiredService<DeleteUser.Handler>().HandleAsync(new DeleteUserRequest(admin.Uid))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task SecondAdmin_CanBeRemoved()
    {
        UseAdminUser();
        await CreateUser.HandleAsync(new CreateUserRequest("admin1@localhost", true, null));
        var admin2 = await CreateUser.HandleAsync(new CreateUserRequest("admin2@localhost", true, null));

        await UpdateUser.HandleAsync(new UpdateUserRequest(admin2.Uid, admin2.Email, false, null));

        var entity = await DbContext.Users.Include(u => u.Roles).SingleAsync(u => u.Uid == admin2.Uid);
        await Assert.That(entity.Roles).IsEmpty();
    }

    [Test]
    public async Task NonAdmin_CantJoinGroupWithHigherRole()
    {
        await GrantAreasAsync([
            new AreaPermission(PermissionArea.Users, PermissionLevel.Write),
            new AreaPermission(PermissionArea.UserGroups, PermissionLevel.Write),
        ]);
        var me = await EnsureUserAsync();
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Clients, PermissionLevel.Write)]);
        var group = new UserGroupEntity { Name = "Client admins", Roles = [role] };
        DbContext.UserGroups.Add(group);
        await DbContext.SaveChangesAsync();

        await AssertForbiddenAsync(() =>
            UpdateUser.HandleAsync(new UpdateUserRequest(me.Uid, me.Email!, false, [group.Uid]))
        );
        await AssertForbiddenAsync(() =>
            UpdateUserGroup.HandleAsync(new UpdateUserGroupRequest(group.Uid, group.Name, [me.Uid]))
        );
    }

    [Test]
    public async Task GroupRoles_AreAssignedAndListed()
    {
        UseAdminUser();
        var role = await CreateRoleAsync([new AreaPermission(PermissionArea.Audit, PermissionLevel.Read)]);
        var group = await ServiceProvider
            .GetRequiredService<CreateUserGroup.Handler>()
            .HandleAsync(new CreateUserGroupRequest("Auditors", null, [role.Uid]));

        var detail = await ServiceProvider
            .GetRequiredService<UserGroupDetail.Handler>()
            .HandleAsync(new UserGroupDetailRequest(group.Uid));
        await Assert.That(detail.Roles).IsEquivalentTo([role.Uid]);

        await UpdateUserGroup.HandleAsync(new UpdateUserGroupRequest(group.Uid, "Auditors", null, []));
        detail = await ServiceProvider
            .GetRequiredService<UserGroupDetail.Handler>()
            .HandleAsync(new UserGroupDetailRequest(group.Uid));
        await Assert.That(detail.Roles).IsEmpty();
    }

    [Test]
    public async Task AdminRole_CantBeAssignedAsCustomRole()
    {
        UseAdminUser();
        var adminRole = await DbContext.Roles.SingleAsync(r => r.Name == SharedGlobals.Roles.Admin);

        await Assert
            .ThrowsAsync<ApiException>(() =>
                CreateUser.HandleAsync(new CreateUserRequest("user@localhost", false, null, [adminRole.Uid]))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    private static async Task AssertForbiddenAsync(Func<Task> action)
    {
        await Assert
            .ThrowsAsync<ApiException>(action)
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }
}
