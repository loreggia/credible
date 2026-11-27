using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.UserGroups;

public class UpdateUserGroupTest : FeatureTest<UpdateUserGroup.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new UpdateUserGroupRequest(Guid.NewGuid(), "Test", null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task UpdateUserGroup()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var userGroup = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Usergroup", null));
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@localhost", false, null));

        var request = new UpdateUserGroupRequest(userGroup.Uid, "Newname", [user.Uid]);
        await Handler.HandleAsync(request);

        var entity = await DbContext.UserGroups.Include(g => g.Users).FindByUidAsync(userGroup.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Name).IsEqualTo("Newname");
        await Assert.That(entity.Users).Contains(x => x.Uid == user.Uid);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserGroupRequest(Guid.Empty, "test", null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserGroupRequest(Guid.NewGuid(), "", null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserGroupRequest(Guid.NewGuid(), null!, null))
        );
    }
}
