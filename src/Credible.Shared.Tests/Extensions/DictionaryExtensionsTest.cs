using Credible.Shared.Extensions;
using Xunit;

namespace Credible.Shared.Tests.Extensions
{
    public class DictionaryExtensionsTest
    {
        [Fact]
        public void GetOrAdd()
        {
            var factoryCalled = false;
            string ValueFactory()
            {
                factoryCalled = true;
                return "value";
            }

            var dictionary = new Dictionary<string, string>();
            var value = dictionary.GetOrAdd("test", ValueFactory);

            Assert.True(factoryCalled);
            Assert.Equal("value", value);

            factoryCalled = false;
            value = dictionary.GetOrAdd("test", ValueFactory);
            Assert.False(factoryCalled);
            Assert.Equal("value", value);
        }

        [Fact]
        public async Task GetOrAddAsync()
        {
            var factoryCalled = false;
            async Task<string> ValueFactory()
            {
                await Task.Delay(1);
                factoryCalled = true;
                return "value";
            }

            var dictionary = new Dictionary<string, string>();
            var value = await dictionary.GetOrAddAsync("test", ValueFactory);

            Assert.True(factoryCalled);
            Assert.Equal("value", value);

            factoryCalled = false;
            value = await dictionary.GetOrAddAsync("test", ValueFactory);
            Assert.False(factoryCalled);
            Assert.Equal("value", value);
        }
    }
}
