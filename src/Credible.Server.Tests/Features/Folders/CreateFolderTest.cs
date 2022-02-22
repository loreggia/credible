using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Folders;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Folders
{
    public class CreateFolderTest : FeatureTest
    {
        public CreateFolderTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task CreateFolder_NoParent()
        {
            var request = new CreateFolderRequest("Name", null, "Icon");

            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal("Name", response.Name);
            Assert.Equal("Icon", response.Icon);
            Assert.NotEqual(Guid.Empty, response.Uid);
            Assert.Null(response.ParentUid);

            var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var folder = await dbContext.Folders.FindByIdAsync(response.Uid);
            Assert.NotNull(folder);
            Assert.Equal("Name", folder!.Name);
            Assert.Equal("Icon", folder.Icon);
            Assert.Equal(response.Uid, folder.Uid);
            Assert.Null(folder.ParentId);
        }

        [Fact]
        public async Task CreateFolder_Parent()
        {
            UseAdminUser();

            var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var parent = new FolderEntity { Name = "Parent" };
            await dbContext.Folders.AddAsync(parent);
            await dbContext.SaveChangesAsync();

            var request = new CreateFolderRequest("Name", parent.Uid, null);

            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal("Name", response.Name);
            Assert.NotEqual(Guid.Empty, response.Uid);
            Assert.Equal(parent.Uid, response.ParentUid);
            Assert.Null(response.Icon);

            var folder = await dbContext.Folders.FindByIdAsync(response.Uid);
            Assert.NotNull(folder);
            Assert.Equal("Name", folder!.Name);
            Assert.Equal(response.Uid, folder.Uid);
            Assert.Equal(parent.Id, folder.ParentId);
            Assert.Null(folder.Icon);
        }

        [Fact]
        public async Task CreateFolder_Validation()
        {
            var request = new CreateFolderRequest("", null, null);
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(request));

            request = new CreateFolderRequest("Test", Guid.Empty, null);
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(request));
        }
    }
}
