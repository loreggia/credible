using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Folders;

public class FolderListTest : FeatureTest
{
    public FolderListTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task EmptyList()
    {
        var request = new ListRequest<FolderListItem>();

        var response = await SendAsync(request);

        Assert.NotNull(response);
        Assert.Equal(0, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.Empty(response.Items);
    }

    [Fact]
    public async Task ListFolders()
    {
        var folder1 = await SendAsync(new CreateFolderRequest("Folder1", null, null));
        var folder2 = await SendAsync(new CreateFolderRequest("Folder2", null, null));

        var request = new ListRequest<FolderListItem>();
        var response = await SendAsync(request);

        Assert.NotNull(response);
        Assert.Equal(2, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.Contains(response.Items, x => x.Uid == folder1.Uid);
        Assert.Contains(response.Items, x => x.Uid == folder2.Uid);
    }

    [Fact]
    public async Task OnlyPermitted()
    {
        var folder1 = await SendAsync(new CreateFolderRequest("Folder1", null, null));

        UseNormalUser(Guid.NewGuid());
        var folder2 = await SendAsync(new CreateFolderRequest("Folder2", null, null));

        var request = new ListRequest<FolderListItem>();
        var response = await SendAsync(request);

        Assert.NotNull(response);
        Assert.Equal(1, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.DoesNotContain(response.Items, x => x.Uid == folder1.Uid);
        Assert.Contains(response.Items, x => x.Uid == folder2.Uid);
    }
}
