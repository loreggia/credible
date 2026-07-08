using Credible.Server.Features.Folders;
using Credible.Shared.Models.Folders;

namespace Credible.Server.Tests.Features.Folders;

public class FolderListTest : FeatureTest<FolderList.Handler>
{
    public FolderListTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task EmptyList()
    {
        var request = new FolderListRequest();

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal(0, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.Empty(response.Items);
    }

    [Fact]
    public async Task Filter()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 1", null, null));
        await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 2", null, null));
        var folder3 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        var request = new FolderListRequest { Filter = "test" };
        var response = await Handler.HandleAsync(request);

        Assert.Equal(1, response.TotalCount);
        var folder = response.Items.First();
        Assert.Equal("Test", folder.Name);
        Assert.Equal(folder3.Uid, folder.Uid);
    }

    [Fact]
    public async Task ListFolders()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder1", null, null));
        var folder2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder2", null, null));

        var request = new FolderListRequest();
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal(2, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.Contains(response.Items, x => x.Uid == folder1.Uid);
        Assert.Contains(response.Items, x => x.Uid == folder2.Uid);
    }

    [Fact]
    public async Task OnlyPermitted()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder1", null, null));

        UseNormalUser(Guid.NewGuid());
        var folder2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder2", null, null));

        var request = new FolderListRequest();
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal(1, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.DoesNotContain(response.Items, x => x.Uid == folder1.Uid);
        Assert.Contains(response.Items, x => x.Uid == folder2.Uid);
    }

    [Fact]
    public async Task Paging()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 1", null, null));
        var folder2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 2", null, null));
        var folder3 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 3", null, null));

        var request = new FolderListRequest { PageIndex = 0, PageSize = 2 };
        var response = await Handler.HandleAsync(request);

        Assert.Equal(3, response.TotalCount);
        Assert.Equal(2, response.Items.Count());
        Assert.Contains(response.Items, x => x.Uid == folder1.Uid);
        Assert.Contains(response.Items, x => x.Uid == folder2.Uid);
        Assert.DoesNotContain(response.Items, x => x.Uid == folder3.Uid);

        request = new FolderListRequest { PageIndex = 1, PageSize = 2 };
        response = await Handler.HandleAsync(request);

        Assert.Equal(3, response.TotalCount);
        Assert.Single(response.Items);
        Assert.DoesNotContain(response.Items, x => x.Uid == folder1.Uid);
        Assert.DoesNotContain(response.Items, x => x.Uid == folder2.Uid);
        Assert.Contains(response.Items, x => x.Uid == folder3.Uid);
    }
}
