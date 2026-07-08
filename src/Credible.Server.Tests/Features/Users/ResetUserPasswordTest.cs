using Credible.Server.Features.Users;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Users;

public class ResetUserPasswordTest : FeatureTest<ResetUserPassword.Handler>
{
    public ResetUserPasswordTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new ResetUserPasswordRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task ResetPassword()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("password@test", false, null));

        var request = new ResetUserPasswordRequest(user.Uid);
        var response = await Handler.HandleAsync(request);

        Assert.Equal(user.Uid, response.Uid);
        Assert.NotNull(response.Password);
        Assert.NotEqual(user.Password, response.Password);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new ResetUserPasswordRequest(Guid.Empty)));
    }
}
