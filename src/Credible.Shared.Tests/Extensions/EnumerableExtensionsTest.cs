using Credible.Shared.Extensions;
using TUnit.Assertions.Enums;

namespace Credible.Shared.Tests.Extensions;

public class EnumerableExtensionsTest
{
    [Test]
    public async Task TryFindIndex()
    {
        var source = Enumerable.Range(1, 9);

        // ReSharper disable PossibleMultipleEnumeration
        var found = source.TryFindIndex(x => x == 1, out var index);
        await Assert.That(found).IsTrue();
        await Assert.That(index).IsEqualTo(0);

        found = source.TryFindIndex(x => x == 9, out index);
        await Assert.That(found).IsTrue();
        await Assert.That(index).IsEqualTo(8);

        found = source.TryFindIndex(x => x == 0, out index);
        await Assert.That(found).IsFalse();
        await Assert.That(index).IsEqualTo(-1);
        // ReSharper enable PossibleMultipleEnumeration
    }

    [Test]
    public async Task WhereAsync()
    {
        var source = Enumerable.Range(10, 10);

        var result = await source.WhereAsync(async x =>
        {
            await Task.Delay(1);
            return x > 15;
        });

        await Assert.That(result).IsEquivalentTo(Enumerable.Range(16, 4), CollectionOrdering.Matching);
    }

    [Test]
    public async Task WhereAsync_CancelInner()
    {
        var source = Enumerable.Range(0, 10);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await source.WhereAsync(
                async (x, ct) =>
                {
                    await Task.Delay(1000, ct);
                    return x == 5;
                },
                cts.Token
            );
        });
    }

    [Test]
    public async Task WhereAsync_CancelOuter()
    {
        var source = Enumerable.Range(0, 10);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await source.WhereAsync(
                async x =>
                {
                    await Task.Delay(1000, CancellationToken.None);
                    return x == 5;
                },
                cts.Token
            );
        });
    }
}
