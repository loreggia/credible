using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.UserGroups;

public class UpdateUserGroupTest : FeatureTest<UpdateUserGroup.Handler>
{
    public UpdateUserGroupTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UpdateUserGroupRequest(Guid.NewGuid(), "Test", null)));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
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
        Assert.Equal("Newname", entity.Name);
        Assert.Contains(entity.Users, x => x.Uid == user.Uid);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateUserGroupRequest(Guid.Empty, "test", null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateUserGroupRequest(Guid.NewGuid(), "", null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateUserGroupRequest(Guid.NewGuid(), null!, null)));
    }
}
