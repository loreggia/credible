using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Extensions;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Users
{
    public class CreateUserTest : FeatureTest
    {
        public CreateUserTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task CreateUser()
        {
            var request = new CreateUserRequest("test@localhost", null);

            var response = await SendAsync(request);

            Assert.Equal("test@localhost", response.Email);
            Assert.NotEqual(Guid.Empty, response.Uid);
            Assert.NotNull(response.Password);

            var entity = await DbContext.Users.FindByUidAsync(response.Uid);
            Assert.NotNull(entity);
            Assert.Equal("test@localhost", entity!.Email);
            Assert.Equal(entity.Email, entity.UserName);
            Assert.NotNull(entity.PasswordHash);
        }

        [Fact]
        public async Task CreateUser_WithGroup()
        {
            var userGroup = await SendAsync(new CreateUserGroupRequest("Testgroup", null));
            var request = new CreateUserRequest("asdf@localhost", new[] { userGroup.Uid });

            var response = await SendAsync(request);

            Assert.Equal("asdf@localhost", response.Email);

            var entity = await DbContext.Users.Include(u => u.Groups).FindByUidAsync(response.Uid);
            Assert.NotNull(entity);
            Assert.Equal("asdf@localhost", entity!.Email);
            Assert.Equal(entity.Email, entity.UserName);
            Assert.NotNull(entity.PasswordHash);
            Assert.Contains(entity!.Groups, g => g.Uid == userGroup.Uid);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest("", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest(null!, null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest("email", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest("email@", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest("@email", null)));
        }

        protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
        {
            base.ConfigureServices(services, config);

            services.AddIdentity<UserEntity, RoleEntity>(options => options.ConfigureDefaults())
                .AddEntityFrameworkStores<ApplicationDbContext>();
        }
    }
}
