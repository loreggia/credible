using Credible.Server.Features.Users;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Users;

public class ResetUserPasswordTest : FeatureTest<ResetUserPassword.Handler>
{
    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new ResetUserPasswordRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ResetPassword()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("password@test", false, null));

        var request = new ResetUserPasswordRequest(user.Uid);
        var response = await Handler.HandleAsync(request);

        await Assert.That(response.Uid).IsEqualTo(user.Uid);
        Assert.NotNull(response.Password);
        await Assert.That(response.Password).IsNotEqualTo(user.Password);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new ResetUserPasswordRequest(Guid.Empty))
        );
    }
}
