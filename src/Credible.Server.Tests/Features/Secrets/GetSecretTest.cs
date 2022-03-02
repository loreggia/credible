using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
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
    public async Task GetSecret()
    {
        var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));
        var secret = await SendAsync(new CreateSecretRequest(folder.Uid, "Secret", "Value"));
        await SendAsync(new UpdateSecretRequest(secret.Uid, secret.Name, "Value", null) { Files = Utils.CreateTestFileCollection() });

        var request = new GetSecretRequest(secret.Uid);
        var response = await SendAsync(request);

        Assert.NotNull(response);
        Assert.Equal(secret.Uid, response.Uid);
        Assert.Equal(folder.Uid, response.FolderUid);
        Assert.Equal("Secret", response.Name);
        Assert.Equal("Value", response.Value);
        Assert.Single(response.Files);
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new GetSecretRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new GetSecretRequest(Guid.Empty)));
    }
}
