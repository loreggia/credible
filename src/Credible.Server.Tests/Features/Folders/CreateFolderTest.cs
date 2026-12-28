using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Folders;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Folders;

public class CreateFolderTest : FeatureTest<CreateFolder.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task CreatedFolder_IsInTheCachedFolderTree(bool subfolder)
    {
        UseAdminUser();
        var folders = ServiceProvider.GetRequiredService<IFolderService>();
        var parent = subfolder ? await Handler.HandleAsync(new CreateFolderRequest("Parent", null, null)) : null;
        // the tree is cached before the folder exists, e.g. by an earlier request
        await folders.GetFolderTreeAsync(Guid.Empty);

        var response = await Handler.HandleAsync(new CreateFolderRequest("New", parent?.Uid, null));

        var tree = await folders.GetFolderTreeAsync(Guid.Empty);
        var children = subfolder ? tree!.Children.Single(f => f.Uid == parent!.Uid).Children : tree!.Children;
        await Assert.That(children.Select(f => f.Uid)).Contains(response.Uid);
    }

    [Test]
    public async Task ExistingName_IsRefusedInEveryLanguage()
    {
        UseAdminUser();
        await Handler.HandleAsync(new CreateFolderRequest("Info", null, null));
        // where the lower case of I is a dotless i
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

        await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new CreateFolderRequest("INFO", null, null)));
    }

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

    [Test]
    [Arguments("Test")]
    [Arguments("test")]
    [Arguments(" TEST ")]
    public async Task CreateFolder_NameTakenAtTheRoot_IsRefused(string name)
    {
        await Handler.HandleAsync(new CreateFolderRequest("Test", null, null));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new CreateFolderRequest(name, null, null))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(exception.Message).IsEqualTo($"A folder named '{name.Trim()}' already exists here.");
        await Assert.That(await DbContext.Folders.CountAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task CreateFolder_NameTakenUnderTheParent_IsRefused_ButNotUnderAnother()
    {
        var parent1 = await Handler.HandleAsync(new CreateFolderRequest("Parent 1", null, null));
        var parent2 = await Handler.HandleAsync(new CreateFolderRequest("Parent 2", null, null));
        await Handler.HandleAsync(new CreateFolderRequest("Db", parent1.Uid, null));

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new CreateFolderRequest("DB", parent1.Uid, null)))
            .And.HasProperty(x => x.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);

        await Handler.HandleAsync(new CreateFolderRequest("Db", parent2.Uid, null));
        // a root folder may have the name of a subfolder
        await Handler.HandleAsync(new CreateFolderRequest("Db", null, null));
        await Assert.That(await DbContext.Folders.CountAsync(f => f.Name == "Db")).IsEqualTo(3);
    }

    [Test]
    public async Task CreateFolder_TrimsTheName()
    {
        var response = await Handler.HandleAsync(new CreateFolderRequest("  Apps ", null, null));

        await Assert.That(response.Name).IsEqualTo("Apps");
        var entity = await DbContext.Folders.FindByUidAsync(response.Uid);
        await Assert.That(entity!.Name).IsEqualTo("Apps");
    }

    [Test]
    [Arguments("Apps/Db")]
    [Arguments("Apps\\Db")]
    [Arguments("/")]
    [Arguments("   ")]
    public async Task CreateFolder_InvalidName_IsRefused(string name)
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateFolderRequest(name, null, null))
        );
        await Assert.That(await DbContext.Folders.CountAsync()).IsEqualTo(0);
    }
}
