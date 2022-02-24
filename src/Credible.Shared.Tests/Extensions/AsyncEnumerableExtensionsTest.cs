using Credible.Shared.Extensions;
using Xunit;

namespace Credible.Shared.Tests.Extensions
{
    public class AsyncEnumerableExtensionsTest
    {
        [Fact]
        public async Task ToListAsync()
        {
            var source = AsyncValueFactory();

            var result = await source.ToListAsync();

            Assert.Equal(Enumerable.Range(0, 10), result);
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
}
