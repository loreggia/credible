using Credible.Shared.Extensions;
using TUnit.Assertions.Enums;

namespace Credible.Shared.Tests.Extensions;

public class AsyncEnumerableExtensionsTest
{
    [Test]
    public async Task ToListAsync()
    {
        var source = AsyncValueFactory();

        var result = await source.ToListAsync();

        await Assert.That(result).IsEquivalentTo(Enumerable.Range(0, 10), CollectionOrdering.Matching);
    }

    private static async IAsyncEnumerable<int> AsyncValueFactory()
    {
        for (var i = 0; i < 10; i++)
        {
            await Task.Delay(1);
            yield return i;
        }
    }
}
