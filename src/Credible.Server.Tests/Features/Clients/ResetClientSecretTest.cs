using Credible.Shared.Models.Clients;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Clients
{
    public class ResetClientSecretTest : FeatureTest
    {
        public ResetClientSecretTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ResetClientSecretRequest("")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ResetClientSecretRequest(null!)));
        }
    }
}
