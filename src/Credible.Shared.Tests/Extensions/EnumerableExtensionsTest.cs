using Credible.Shared.Extensions;
using Xunit;

namespace Credible.Shared.Tests.Extensions
{
    public class EnumerableExtensionsTest
    {
        [Fact]
        public void TryFindIndex()
        {
            var source = Enumerable.Range(1, 9);

            var found = source.TryFindIndex(x => x == 1, out var index);
            Assert.True(found);
            Assert.Equal(0, index);

            found = source.TryFindIndex(x => x == 9, out index);
            Assert.True(found);
            Assert.Equal(8, index);

            found = source.TryFindIndex(x => x == 0, out index);
            Assert.False(found);
            Assert.Equal(-1, index);
        }

        [Fact]
        public async Task WhereAsync()
        {
            var source = Enumerable.Range(10, 10);

            var result = await source.WhereAsync(async x =>
            {
                await Task.Delay(1);
                return x > 15;
            });

            Assert.Equal(Enumerable.Range(16, 4), result);
        }

        [Fact]
        public async Task WhereAsync_CancelInner()
        {
            var source = Enumerable.Range(0, 10);
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsAsync<TaskCanceledException>(async () =>
            {
                await source.WhereAsync(async (x, ct) =>
                {
                    await Task.Delay(1000, ct);
                    return x == 5;
                }, cts.Token);
            });
        }

        [Fact]
        public async Task WhereAsync_CancelOuter()
        {
            var source = Enumerable.Range(0, 10);
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            {
                await source.WhereAsync(async x =>
                {
                    await Task.Delay(1000, CancellationToken.None);
                    return x == 5;
                }, cts.Token);
            });
        }
    }
}
