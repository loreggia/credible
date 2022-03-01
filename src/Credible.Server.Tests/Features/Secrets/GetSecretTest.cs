using Credible.Shared.Models.Secrets;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Secrets;

public class GetSecretTest : FeatureTest
{
    public GetSecretTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new GetSecretRequest(Guid.Empty)));
    }
}
