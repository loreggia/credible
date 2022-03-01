using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Users
{
    public class UpdateUserTest : FeatureTest
    {
        private readonly TestEmailSender _emailSender;

        public UpdateUserTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
            _emailSender = new TestEmailSender();
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UpdateUserRequest(Guid.NewGuid(), "test@email", null)));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task UpdateUser()
        {
            var user = await SendAsync(new CreateUserRequest("user@localhost", null));
            var userGroup = await SendAsync(new CreateUserGroupRequest("Usergroup", null));

            _emailSender.EmailRecipients.Clear();

            var request = new UpdateUserRequest(user.Uid, "new@email", new[] { userGroup.Uid });
            await SendAsync(request);

            var entity = await DbContext.Users.Include(u => u.Groups).FindByUidAsync(user.Uid);
            Assert.NotNull(entity);
            Assert.Equal("new@email", entity!.Email);
            Assert.Equal("new@email", entity.UserName);
            Assert.Contains(entity.Groups, x => x.Uid == userGroup.Uid);
            Assert.Contains("new@email", _emailSender.EmailRecipients);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.Empty, "test@email", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.NewGuid(), "email", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.NewGuid(), "@email", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.NewGuid(), "email@", null)));
        }

        protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
        {
            base.ConfigureServices(services, config);
            services.AddTransient<IEmailSender>(_ => _emailSender);
        }

        private class TestEmailSender : IEmailSender
        {
            public List<string> EmailRecipients { get; } = new();

            public Task SendEmailAsync(string email, string subject, string htmlMessage)
            {
                EmailRecipients.Add(email);
                return Task.CompletedTask;
            }
        }
    }
}
