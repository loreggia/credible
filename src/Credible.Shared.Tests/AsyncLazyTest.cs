using Xunit;

namespace Credible.Shared.Tests
{
    public class AsyncLazyTest
    {
        [Fact]
        public async Task AsyncValueFactory()
        {
            var wasCalled = false;
            var asyncLazy = new AsyncLazy<bool>(async () =>
            {
                await Task.Yield();
                return wasCalled = true;
            });

            Assert.False(asyncLazy.IsValueCreated);

            var value = await asyncLazy.Value;
            Assert.True(wasCalled);
            Assert.True(value);
        }

        [Fact]
        public async Task SyncValueFactory()
        {
            var wasCalled = false;
            var asyncLazy = new AsyncLazy<bool>(() =>
            {
                return wasCalled = true;
            });

            Assert.False(asyncLazy.IsValueCreated);

            var value = await asyncLazy.Value;
            Assert.True(wasCalled);
            Assert.True(value);
        }
    }
}
