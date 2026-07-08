using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.UserGroups;

public class CreateUserGroupTest : FeatureTest<CreateUserGroup.Handler>
{
    public CreateUserGroupTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task CreateUserGroup()
    {
        var request = new CreateUserGroupRequest("test", null);

        var response = await Handler.HandleAsync(request);

        Assert.Equal("test", response.Name);
        Assert.NotEqual(Guid.Empty, response.Uid);

        var entity = await DbContext.UserGroups.FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        Assert.Equal("test", entity.Name);
    }

    [Fact]
    public async Task CreateUserGroup_WithUser()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("test@user", false, null));
        var request = new CreateUserGroupRequest("asdf", [user.Uid]);

        var response = await Handler.HandleAsync(request);

        Assert.Equal("asdf", response.Name);

        var entity = await DbContext.UserGroups.Include(u => u.Users).FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        Assert.Equal("asdf", entity.Name);
        Assert.Contains(entity.Users, u => u.Uid == user.Uid);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserGroupRequest("", null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserGroupRequest(null!, null)));
    }
}
