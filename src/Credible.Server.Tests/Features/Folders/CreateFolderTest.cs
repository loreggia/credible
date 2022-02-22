using Credible.Shared.Models.Folders;
using FluentValidation;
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
        public async Task CreateFolder_Name()
        {
            var request = new CreateFolderRequest("Name", null, null);

            var response = await SendAsync(request);

            Assert.Equal("Name", response.Name);
            Assert.NotEqual(Guid.Empty, response.Uid);
            Assert.Null(response.ParentUid);
            Assert.Null(response.Icon);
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
