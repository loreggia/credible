using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Credible.Server.Tests.Features.Users;

public class DeleteUserTest : FeatureTest<DeleteUser.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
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

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteUserRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validate()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteUserRequest(Guid.Empty)));
    }
}
