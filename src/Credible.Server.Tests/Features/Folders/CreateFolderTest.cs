using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Folders;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Folders;

public class CreateFolderTest : FeatureTest<CreateFolder.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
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
        await Assert.That(response.Name).IsEqualTo("Name 1");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);
        await Assert.That(response.ParentUid).IsEqualTo(parent.Uid);
        Assert.Null(response.Icon);
        await Assert.That(response.SortOrder).IsEqualTo(0);

        request = new CreateFolderRequest("Name 2", parent.Uid, null);
        response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Name).IsEqualTo("Name 2");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);
        await Assert.That(response.ParentUid).IsEqualTo(parent.Uid);
        Assert.Null(response.Icon);
        await Assert.That(response.SortOrder).IsEqualTo(1);
    }

    [Test]
    public async Task CreateFolder_EnsurePermissions()
    {
        var request = new CreateFolderRequest("Test", null, null);
        var response = await Handler.HandleAsync(request);

        var permissionService = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await permissionService.GetFolderPermissionAsync(response.Uid);
        await Assert.That(permission).IsEqualTo(PermissionLevel.Write);

        UseNormalUser(Guid.NewGuid());
        permission = await permissionService.GetFolderPermissionAsync(response.Uid);
        await Assert.That(permission).IsEqualTo(PermissionLevel.None);
    }

    [Test]
    public async Task CreateFolder_InvalidParent()
    {
        var request = new CreateFolderRequest("asdf", Guid.NewGuid(), null);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(request))
            .And.HasProperty(x => x.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreateFolder_NoParent()
    {
        var request = new CreateFolderRequest("Name", null, "Icon");

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Name).IsEqualTo("Name");
        await Assert.That(response.Icon).IsEqualTo("Icon");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);
        Assert.Null(response.ParentUid);

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var folder = await dbContext.Folders.FindByUidAsync(response.Uid);
        Assert.NotNull(folder);
        await Assert.That(folder.Name).IsEqualTo("Name");
        await Assert.That(folder.Icon).IsEqualTo("Icon");
        await Assert.That(folder.Uid).IsEqualTo(response.Uid);
        Assert.Null(folder.ParentId);
    }

    [Test]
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
        await Assert.That(response.Name).IsEqualTo("Name");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);
        await Assert.That(response.ParentUid).IsEqualTo(parent.Uid);
        Assert.Null(response.Icon);

        var folder = await dbContext.Folders.FindByUidAsync(response.Uid);
        Assert.NotNull(folder);
        await Assert.That(folder.Name).IsEqualTo("Name");
        await Assert.That(folder.Uid).IsEqualTo(response.Uid);
        await Assert.That(folder.ParentId).IsEqualTo(parent.Id);
        Assert.Null(folder.Icon);
    }

    [Test]
    public async Task CreateFolder_Validation()
    {
        var request = new CreateFolderRequest("", null, null);
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(request));

        request = new CreateFolderRequest("Test", Guid.Empty, null);
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(request));
    }

    [Test]
    public async Task CreateSubfolder_NoPermissions()
    {
        var userUid1 = Guid.NewGuid();
        UseNormalUser(userUid1);
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);

        var request = new CreateFolderRequest("Parent", null, null);
        var parent = await Handler.HandleAsync(request);

        var userUid2 = Guid.NewGuid();
        UseNormalUser(userUid2);

        request = new CreateFolderRequest("Child", parent.Uid, null);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(request))
            .And.HasProperty(x => x.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }
}
