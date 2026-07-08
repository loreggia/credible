using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.UserGroups;

public class DeleteUserGroupTest : FeatureTest<DeleteUserGroup.Handler>
{
    public DeleteUserGroupTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task DeleteUserGroup_DeletesData()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@domain", false, null));
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var userGroup = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group", [user.Uid]));

        var entity = await DbContext.UserGroups.FindByUidAsync(userGroup.Uid);
        Assert.NotNull(entity);

        var request = new DeleteUserGroupRequest(userGroup.Uid);
        await Handler.HandleAsync(request);

        entity = await DbContext.UserGroups.FindByUidAsync(userGroup.Uid);
        Assert.Null(entity);
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteUserGroupRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validate()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteUserGroupRequest(Guid.Empty)));
    }
}
