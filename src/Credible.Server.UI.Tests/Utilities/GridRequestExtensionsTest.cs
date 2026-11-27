using Credible.Server.UI.Utilities;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Utilities;

public class GridRequestExtensionsTest
{
    [Test]
    [Arguments(0, 10, 0, 10)]
    [Arguments(20, 10, 2, 10)]
    [Arguments(50, 25, 2, 25)]
    public async Task MapsTheRowsToAPage(int startIndex, int count, int pageIndex, int pageSize)
    {
        var request = new GridItemsProviderRequest<string> { StartIndex = startIndex, Count = count };

        await Assert.That(request.GetPageIndex()).IsEqualTo(pageIndex);
        await Assert.That(request.GetPageSize()).IsEqualTo(pageSize);
    }

    [Test]
    public async Task WithoutCount_UsesTheDefaultPageSize()
    {
        var request = new GridItemsProviderRequest<string> { StartIndex = 30 };

        await Assert.That(request.GetPageSize()).IsEqualTo(GridRequestExtensions.DefaultPageSize);
        await Assert.That(request.GetPageIndex()).IsEqualTo(3);
    }

    [Test]
    public async Task ToGridResult_KeepsTheTotalCount()
    {
        var result = new[] { "a", "b" }.ToGridResult(42);

        await Assert.That(result.Items).IsEquivalentTo(["a", "b"]);
        await Assert.That(result.TotalItemCount).IsEqualTo(42);
    }
}
