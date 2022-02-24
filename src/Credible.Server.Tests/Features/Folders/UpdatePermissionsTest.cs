using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Folders
{
    public class UpdatePermissionsTest : FeatureTest
    {
        public UpdatePermissionsTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task AddAndRemoveUserPermission()
        {
            var userUid1 = Guid.NewGuid();
            UseNormalUser(userUid1);
            var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));

            var userUid2 = Guid.NewGuid();
            var request = new UpdateFolderPermissionsRequest(folder.Uid, new[] { new PermissionUpdateItem(null, userUid2, PermissionType.User, PermissionLevel.Read) });
            await SendAsync(request);

            UseNormalUser(userUid2);
            var getFolderResponse = await SendAsync(new FolderListRequest());
            Assert.NotNull(getFolderResponse);
            Assert.Contains(getFolderResponse.Items, x => x.Uid == folder.Uid);

            UseNormalUser(userUid1);
            getFolderResponse = await SendAsync(new FolderListRequest());
            Assert.NotNull(getFolderResponse);
            Assert.DoesNotContain(getFolderResponse.Items, x => x.Uid == folder.Uid);
        }

        [Fact]
        public async Task RemovePermission()
        {
            UseAdminUser();
            var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));

            var userUid = Guid.NewGuid();
            var request = new UpdateFolderPermissionsRequest(folder.Uid, new[] { new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Read) });
            await SendAsync(request);

            UseNormalUser(userUid);
            var getFolderResponse = await SendAsync(new FolderListRequest());
            Assert.NotNull(getFolderResponse);
            Assert.Contains(getFolderResponse.Items, x => x.Uid == folder.Uid);

            UseAdminUser();
            request = new UpdateFolderPermissionsRequest(folder.Uid, Array.Empty<PermissionUpdateItem>());
            await SendAsync(request);

            UseNormalUser(userUid);
            getFolderResponse = await SendAsync(new FolderListRequest());
            Assert.NotNull(getFolderResponse);
            Assert.DoesNotContain(getFolderResponse.Items, x => x.Uid == folder.Uid);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateFolderPermissionsRequest(Guid.Empty, null!)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateFolderPermissionsRequest(Guid.Empty, new List<PermissionUpdateItem>())));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateFolderPermissionsRequest(Guid.NewGuid(), null!)));
        }
    }
}
