namespace Credible.Shared.Tests;

public class AsyncLazyTest
{
    [Test]
    public async Task AsyncValueFactory()
    {
        var wasCalled = false;
        var asyncLazy = new AsyncLazy<bool>(async () =>
        {
            await Task.Yield();
            return wasCalled = true;
        });

        await Assert.That(asyncLazy.IsValueCreated).IsFalse();

        var value = await asyncLazy.Value;
        await Assert.That(wasCalled).IsTrue();
        await Assert.That(value).IsTrue();
    }

    [Test]
    public async Task SyncValueFactory()
    {
        var wasCalled = false;
        var asyncLazy = new AsyncLazy<bool>(() =>
        {
            return wasCalled = true;
        });

        await Assert.That(asyncLazy.IsValueCreated).IsFalse();

        var value = await asyncLazy.Value;
        await Assert.That(wasCalled).IsTrue();
        await Assert.That(value).IsTrue();
    }
}
