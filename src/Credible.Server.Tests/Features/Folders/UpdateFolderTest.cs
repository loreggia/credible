using Credible.Server.DataAccess;
using Credible.Server.Features.Folders;
using Credible.Shared.Models.Folders;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Folders;

public class UpdateFolderTest : FeatureTest<UpdateFolder.Handler>
{
    public UpdateFolderTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task ChangeParent()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 1", null, null));
        var parent2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 2", null, null));
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", parent1.Uid, null));

        await Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", parent2.Uid, null, 0));

        var entity = await DbContext
            .Folders
            .Where(f => f.Uid == folder.Uid)
            .Select(f => new { f.Uid, f.Name, ParentUid = f.Parent!.Uid })
            .FirstOrDefaultAsync();

        Assert.NotNull(entity);
        Assert.Equal(parent2.Uid, entity.ParentUid);
        Assert.Equal("Test", entity.Name);
    }

    [Fact]
    public async Task ChangeParent_CheckSortOrder()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 1", null, null));
        var child1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child 1", parent1.Uid, null));
        var child2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child 2", parent1.Uid, null));
        var parent2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent 2", null, null));
        var child3 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child 3", parent2.Uid, null));

        await Handler.HandleAsync(new UpdateFolderRequest(child1.Uid, "Test", parent2.Uid, null, 0));

        var entity1 = await DbContext
            .Folders
            .Include(f => f.Parent)
            .FindByUidAsync(child1.Uid);

        Assert.NotNull(entity1);
        Assert.Equal(parent2.Uid, entity1.Parent?.Uid);
        Assert.Equal("Test", entity1.Name);
        Assert.Equal(0, entity1.SortOrder);

        var entity2 = await DbContext
            .Folders
            .Include(f => f.Parent)
            .FindByUidAsync(child2.Uid);

        Assert.NotNull(entity2);
        Assert.Equal(parent1.Uid, entity2.Parent?.Uid);
        Assert.Equal("Child 2", entity2.Name);
        Assert.Equal(0, entity2.SortOrder);

        var entity3 = await DbContext
            .Folders
            .Include(f => f.Parent)
            .FindByUidAsync(child3.Uid);

        Assert.NotNull(entity3);
        Assert.Equal(parent2.Uid, entity3.Parent?.Uid);
        Assert.Equal("Child 3", entity3.Name);
        Assert.Equal(1, entity3.SortOrder);
    }

    [Fact]
    public async Task InvalidParent()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", Guid.NewGuid(), null, 0)));
    }

    [Fact]
    public async Task NotExisting()
    {
        await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UpdateFolderRequest(Guid.NewGuid(), "Test", Guid.NewGuid(), null, 0)));
    }

    [Fact]
    public async Task UpdateFolder()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        var request = new UpdateFolderRequest(folder.Uid, "New Name", null, "Icon", 0);
        await Handler.HandleAsync(request);

        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        Assert.NotNull(entity);
        Assert.Equal("New Name", entity.Name);
        Assert.Equal("Icon", entity.Icon);
    }

    [Fact]
    public async Task UpdateFolder_EnsurePermissions()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        UseNormalUser(Guid.NewGuid());

        var request = new UpdateFolderRequest(folder.Uid, "Test 2", null, "Icon", 0);
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(request));

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);

        var entity = await DbContext.Folders.FindByUidAsync(folder.Uid);
        Assert.NotNull(entity);
        Assert.Equal("Test", entity.Name);
        Assert.Null(entity.Icon);
    }

    [Fact]
    public async Task UpdateFolder_Validation()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "", null, null, 0)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, null!, null, null, 0)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UpdateFolderRequest(folder.Uid, "Test", Guid.Empty, null, 0)));
    }
}
