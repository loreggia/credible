using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Folders;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Folders;

public class CreateFolderTest : FeatureTest<CreateFolder.Handler>
{
    public CreateFolderTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task CreateFolder_CheckSortOrder()
    {
        UseAdminUser();

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var parent = new FolderEntity { Name = "Parent" };
        await dbContext.Folders.AddAsync(parent);
        await dbContext.SaveChangesAsync();

        var request = new CreateFolderRequest("Name 1", parent.Uid, null);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Name 1", response.Name);
        Assert.NotEqual(Guid.Empty, response.Uid);
        Assert.Equal(parent.Uid, response.ParentUid);
        Assert.Null(response.Icon);
        Assert.Equal(0, response.SortOrder);

        request = new CreateFolderRequest("Name 2", parent.Uid, null);
        response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Name 2", response.Name);
        Assert.NotEqual(Guid.Empty, response.Uid);
        Assert.Equal(parent.Uid, response.ParentUid);
        Assert.Null(response.Icon);
        Assert.Equal(1, response.SortOrder);
    }

    [Fact]
    public async Task CreateFolder_EnsurePermissions()
    {
        var request = new CreateFolderRequest("Test", null, null);
        var response = await Handler.HandleAsync(request);

        var permissionService = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await permissionService.GetFolderPermissionAsync(response.Uid);
        Assert.Equal(PermissionLevel.Write, permission);

        UseNormalUser(Guid.NewGuid());
        permission = await permissionService.GetFolderPermissionAsync(response.Uid);
        Assert.Equal(PermissionLevel.Deny, permission);
    }

    [Fact]
    public async Task CreateFolder_InvalidParent()
    {
        var request = new CreateFolderRequest("asdf", Guid.NewGuid(), null);
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(request));
        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task CreateFolder_NoParent()
    {
        var request = new CreateFolderRequest("Name", null, "Icon");

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Name", response.Name);
        Assert.Equal("Icon", response.Icon);
        Assert.NotEqual(Guid.Empty, response.Uid);
        Assert.Null(response.ParentUid);

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var folder = await dbContext.Folders.FindByUidAsync(response.Uid);
        Assert.NotNull(folder);
        Assert.Equal("Name", folder.Name);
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

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Name", response.Name);
        Assert.NotEqual(Guid.Empty, response.Uid);
        Assert.Equal(parent.Uid, response.ParentUid);
        Assert.Null(response.Icon);

        var folder = await dbContext.Folders.FindByUidAsync(response.Uid);
        Assert.NotNull(folder);
        Assert.Equal("Name", folder.Name);
        Assert.Equal(response.Uid, folder.Uid);
        Assert.Equal(parent.Id, folder.ParentId);
        Assert.Null(folder.Icon);
    }

    [Fact]
    public async Task CreateFolder_Validation()
    {
        var request = new CreateFolderRequest("", null, null);
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(request));

        request = new CreateFolderRequest("Test", Guid.Empty, null);
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(request));
    }

    [Fact]
    public async Task CreateSubfolder_NoPermissions()
    {
        var userUid1 = Guid.NewGuid();
        UseNormalUser(userUid1);

        var request = new CreateFolderRequest("Parent", null, null);
        var parent = await Handler.HandleAsync(request);

        var userUid2 = Guid.NewGuid();
        UseNormalUser(userUid2);

        request = new CreateFolderRequest("Child", parent.Uid, null);
        var exception = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(request));
        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);
    }
}
