using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.UserGroups;

public class CreateUserGroupTest : FeatureTest<CreateUserGroup.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task CreateUserGroup()
    {
        var request = new CreateUserGroupRequest("test", null);

        var response = await Handler.HandleAsync(request);

        await Assert.That(response.Name).IsEqualTo("test");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);

        var entity = await DbContext.UserGroups.FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Name).IsEqualTo("test");
    }

    [Test]
    public async Task CreateUserGroup_WithUser()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("test@user", false, null));
        var request = new CreateUserGroupRequest("asdf", [user.Uid]);

        var response = await Handler.HandleAsync(request);

        await Assert.That(response.Name).IsEqualTo("asdf");

        var entity = await DbContext.UserGroups.Include(u => u.Users).FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Name).IsEqualTo("asdf");
        await Assert.That(entity.Users).Contains(u => u.Uid == user.Uid);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserGroupRequest("", null)));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateUserGroupRequest(null!, null))
        );
    }
}
