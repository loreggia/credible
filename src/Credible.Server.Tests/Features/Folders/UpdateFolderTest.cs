using Credible.Server.DataAccess;
using Credible.Server.Features.Folders;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Folders;

public class UpdateFolderTest : FeatureTest<UpdateFolder.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task ChangeParent()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 1", null, null));
        var parent2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 2", null, null));
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", parent1.Uid, null));

        await Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", parent2.Uid, null, 0));

        var entity = await DbContext
            .Folders.Where(f => f.Uid == folder.Uid)
            .Select(f => new
            {
                f.Uid,
                f.Name,
                ParentUid = f.Parent!.Uid,
            })
            .FirstOrDefaultAsync();

        Assert.NotNull(entity);
        await Assert.That(entity.ParentUid).IsEqualTo(parent2.Uid);
        await Assert.That(entity.Name).IsEqualTo("Test");
    }

    [Test]
    public async Task ChangeParent_CheckSortOrder()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 1", null, null));
        var child1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child 1", parent1.Uid, null));
        var child2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child 2", parent1.Uid, null));
        var parent2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 2", null, null));
        var child3 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child 3", parent2.Uid, null));

        await Handler.HandleAsync(new UpdateFolderRequest(child1.Uid, "Test", parent2.Uid, null, 0));

        var entity1 = await DbContext.Folders.Include(f => f.Parent).FindByUidAsync(child1.Uid);

        Assert.NotNull(entity1);
        await Assert.That(entity1.Parent?.Uid).IsEqualTo(parent2.Uid);
        await Assert.That(entity1.Name).IsEqualTo("Test");
        await Assert.That(entity1.SortOrder).IsEqualTo(0);

        var entity2 = await DbContext.Folders.Include(f => f.Parent).FindByUidAsync(child2.Uid);

        Assert.NotNull(entity2);
        await Assert.That(entity2.Parent?.Uid).IsEqualTo(parent1.Uid);
        await Assert.That(entity2.Name).IsEqualTo("Child 2");
        await Assert.That(entity2.SortOrder).IsEqualTo(0);

        var entity3 = await DbContext.Folders.Include(f => f.Parent).FindByUidAsync(child3.Uid);

        Assert.NotNull(entity3);
        await Assert.That(entity3.Parent?.Uid).IsEqualTo(parent2.Uid);
        await Assert.That(entity3.Name).IsEqualTo("Child 3");
        await Assert.That(entity3.SortOrder).IsEqualTo(1);
    }

    [Test]
    public async Task InvalidParent()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", Guid.NewGuid(), null, 0))
        );
    }

    [Test]
    public async Task NotExisting()
    {
        await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateFolderRequest(Guid.NewGuid(), "Test", Guid.NewGuid(), null, 0))
        );
    }

    [Test]
    public async Task UpdateFolder()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        var request = new UpdateFolderRequest(folder.Uid, "New Name", null, "Icon", 0);
        await Handler.HandleAsync(request);

        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Name).IsEqualTo("New Name");
        await Assert.That(entity.Icon).IsEqualTo("Icon");
    }

    [Test]
    public async Task UpdateFolder_EnsurePermissions()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        UseNormalUser(Guid.NewGuid());

        var request = new UpdateFolderRequest(folder.Uid, "Test 2", null, "Icon", 0);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(request))
            .And.HasProperty(x => x.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);

        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Name).IsEqualTo("Test");
        Assert.Null(entity.Icon);
    }

    [Test]
    public async Task UpdateFolder_Validation()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "", null, null, 0))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", Guid.Empty, null, 0))
        );
    }

    [Test]
    public async Task Rename_ToASiblingsName_IsRefused_InAnyCase()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Other", null, null));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "TEST", null, null, 1))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(exception.Message).IsEqualTo("A folder named 'TEST' already exists here.");
        DbContext.ChangeTracker.Clear();
        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        await Assert.That(entity!.Name).IsEqualTo("Other");
    }

    [Test]
    public async Task Rename_KeepingTheNameOrChangingItsCase_IsAllowed()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        await Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", null, "Icon", 0));
        await Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "TEST ", null, "Icon", 0));

        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        await Assert.That(entity!.Name).IsEqualTo("TEST");
    }

    [Test]
    public async Task Move_IntoAParentWithAFolderOfTheSameName_IsRefused()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 1", null, null));
        var parent2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 2", null, null));
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Db", parent1.Uid, null));
        await createFolderHandler.HandleAsync(new CreateFolderRequest("db", parent2.Uid, null));

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Db", parent2.Uid, null, 0))
            )
            .And.HasProperty(x => x.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);

        DbContext.ChangeTracker.Clear();
        var entity = await DbContext.Folders.Include(f => f.Parent).FindByUidAsync(folder.Uid);
        await Assert.That(entity!.Parent?.Uid).IsEqualTo(parent1.Uid);
    }

    [Test]
    [Arguments("a/b")]
    [Arguments("a\\b")]
    public async Task Rename_WithASeparator_IsRefused(string name)
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, name, null, null, 0))
        );
    }

    [Test]
    public async Task Move_NeedsWriteOnTheNewParent_OrOnTheFoldersAreaForTheTop()
    {
        var create = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent = await create.HandleAsync(new CreateFolderRequest("Parent", null, null));
        var other = await create.HandleAsync(new CreateFolderRequest("Other", null, null));
        var folder = await create.HandleAsync(new CreateFolderRequest("Folder", parent.Uid, null));

        // Write on the folder only
        var userUid = Guid.NewGuid();
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    folder.Uid,
                    [new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Write)]
                )
            );
        UseNormalUser(userUid);

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Folder", other.Uid, null, 0))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Folder", null, null, 0))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);

        // renaming in place needs Write on the folder only
        await Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Renamed", parent.Uid, null, 0));
    }
}
