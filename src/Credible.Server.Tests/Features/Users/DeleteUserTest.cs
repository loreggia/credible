using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Users;

public class DeleteUserTest : FeatureTest<DeleteUser.Handler>
{
    public DeleteUserTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task DeleteUser_DeletesData()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var userGroup = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group", null));
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@domain", false, [userGroup.Uid]));

        var entity = await DbContext.Users.FindByUidAsync(user.Uid);
        Assert.NotNull(entity);

        var request = new DeleteUserRequest(user.Uid);
        await Handler.HandleAsync(request);

        entity = await DbContext.Users.FindByUidAsync(user.Uid);
        Assert.Null(entity);
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteUserRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validate()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteUserRequest(Guid.Empty)));
    }
}
