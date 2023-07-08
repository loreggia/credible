using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Folders;

public class DeleteFolderTest : FeatureTest
{
    public DeleteFolderTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task DeleteFolder_CheckSortOrder()
    {
        var folder1 = await SendAsync(new CreateFolderRequest("Folder 1", null, null));
        var folder2 = await SendAsync(new CreateFolderRequest("Folder 2", null, null));
        var folder3 = await SendAsync(new CreateFolderRequest("Folder 3", null, null));

        await SendAsync(new DeleteFolderRequest(folder1.Uid));

        var folder2Order = await DbContext.Folders.Where(f => f.Uid == folder2.Uid).Select(f => f.SortOrder).FirstOrDefaultAsync();
        Assert.Equal(0, folder2Order);
        var folder3Order = await DbContext.Folders.Where(f => f.Uid == folder3.Uid).Select(f => f.SortOrder).FirstOrDefaultAsync();
        Assert.Equal(1, folder3Order);
    }

    [Fact]
    public async Task DeleteFolder_DeletesData()
    {
        var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));
        var secret = await SendAsync(new CreateSecretRequest(folder.Uid, "Secret", null));
        var subFolder = await SendAsync(new CreateFolderRequest("Subfolder", folder.Uid, null));

        await SendAsync(new DeleteFolderRequest(folder.Uid));

        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        Assert.Null(entity);

        var subFolderExists = await DbContext.Folders.AnyAsync(f => f.Uid == subFolder.Uid);
        Assert.False(subFolderExists);

        var secretExists = await DbContext.Secrets.AnyAsync(s => s.Uid == secret.Uid);
        Assert.False(secretExists);

        var permissionsExist = await DbContext.Permissions.AnyAsync(p => p.Folder.Uid == folder.Uid);
        Assert.False(permissionsExist);
    }

    [Fact]
    public async Task DeleteFolder_EnsurePermissions()
    {
        var folder = await SendAsync(new CreateFolderRequest("Test", null, null));

        UseNormalUser(Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteFolderRequest(folder.Uid)));
        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
    }

    [Fact]
    public async Task DeleteFolder_NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteFolderRequest(Guid.Empty)));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);

        ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteFolderRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }
}
