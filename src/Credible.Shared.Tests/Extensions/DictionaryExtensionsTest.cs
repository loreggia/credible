using Credible.Shared.Extensions;

namespace Credible.Shared.Tests.Extensions;

public class DictionaryExtensionsTest
{
    [Test]
    public async Task GetOrAdd()
    {
        var factoryCalled = false;
        string ValueTestory()
        {
            factoryCalled = true;
            return "value";
        }

        var dictionary = new Dictionary<string, string>();
        var value = dictionary.GetOrAdd("test", ValueTestory);

        await Assert.That(factoryCalled).IsTrue();
        await Assert.That(value).IsEqualTo("value");

        factoryCalled = false;
        value = dictionary.GetOrAdd("test", ValueTestory);
        await Assert.That(factoryCalled).IsFalse();
        await Assert.That(value).IsEqualTo("value");
    }

    [Test]
    public async Task GetOrAddAsync()
    {
        var factoryCalled = false;
        async Task<string> ValueTestory()
        {
            await Task.Delay(1);
            factoryCalled = true;
            return "value";
        }

        var dictionary = new Dictionary<string, string>();
        var value = await dictionary.GetOrAddAsync("test", ValueTestory);

        await Assert.That(factoryCalled).IsTrue();
        await Assert.That(value).IsEqualTo("value");

        factoryCalled = false;
        value = await dictionary.GetOrAddAsync("test", ValueTestory);
        await Assert.That(factoryCalled).IsFalse();
        await Assert.That(value).IsEqualTo("value");
    }
}
