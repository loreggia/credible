using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Users
{
    public class ResetUserPasswordTest : FeatureTest
    {
        public ResetUserPasswordTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new ResetUserPasswordRequest(Guid.NewGuid())));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task ResetPassword()
        {
            var user = await SendAsync(new CreateUserRequest("password@test", null));

            var request = new ResetUserPasswordRequest(user.Uid);
            var response = await SendAsync(request);

            Assert.Equal(user.Uid, response.Uid);
            Assert.NotNull(response.Password);
            Assert.NotEqual(user.Password, response.Password);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ResetUserPasswordRequest(Guid.Empty)));
        }
    }
}
