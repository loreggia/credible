using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Folders
{
    public class UpdateFolderTest : FeatureTest
    {
        public UpdateFolderTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task ChangeParent()
        {
            var parent1 = await SendAsync(new CreateFolderRequest("Parent 1", null, null));
            var parent2 = await SendAsync(new CreateFolderRequest("Parent 2", null, null));
            var folder = await SendAsync(new CreateFolderRequest("Folder", parent1.Uid, null));

            await SendAsync(new UpdateFolderRequest(folder.Uid, "Test", parent2.Uid, null));

            var entity = await DbContext
                .Folders
                .Where(f => f.Uid == folder.Uid)
                .Select(f => new { f.Uid, f.Name, ParentUid = f.Parent!.Uid })
                .FirstOrDefaultAsync();

            Assert.NotNull(entity);
            Assert.Equal(parent2.Uid, entity!.ParentUid);
            Assert.Equal("Test", entity.Name);
        }

        [Fact]
        public async Task InvalidParent()
        {
            var folder = await SendAsync(new CreateFolderRequest("Test", null, null));

            await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UpdateFolderRequest(folder.Uid, "Test", Guid.NewGuid(), null)));
        }

        [Fact]
        public async Task NotExisting()
        {
            await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UpdateFolderRequest(Guid.NewGuid(), "Test", Guid.NewGuid(), null)));
        }

        [Fact]
        public async Task UpdateFolder()
        {
            var folder = await SendAsync(new CreateFolderRequest("Test", null, null));

            var request = new UpdateFolderRequest(folder.Uid, "New Name", null, "Icon");
            await SendAsync(request);

            var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
            Assert.NotNull(entity);
            Assert.Equal("New Name", entity!.Name);
            Assert.Equal("Icon", entity.Icon);
        }

        [Fact]
        public async Task UpdateFolder_EnsurePermissions()
        {
            var folder = await SendAsync(new CreateFolderRequest("Test", null, null));

            UseNormalUser(Guid.NewGuid());

            var request = new UpdateFolderRequest(folder.Uid, "Test 2", null, "Icon");
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(request));

            Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);

            var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
            Assert.NotNull(entity);
            Assert.Equal("Test", entity!.Name);
            Assert.Null(entity.Icon);
        }

        [Fact]
        public async Task UpdateFolder_Validation()
        {
            var folder = await SendAsync(new CreateFolderRequest("Test", null, null));

            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateFolderRequest(folder.Uid, "", null, null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateFolderRequest(folder.Uid, null!, null, null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateFolderRequest(folder.Uid, "Test", Guid.Empty, null)));
        }
    }
}
