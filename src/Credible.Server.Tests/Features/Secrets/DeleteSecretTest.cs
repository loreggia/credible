using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Secrets;

public class DeleteSecretTest : FeatureTest
{
    public DeleteSecretTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task DeleteSecret()
    {
        var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));
        var secret = await SendAsync(new CreateSecretRequest(folder.Uid, "Secret", "Value"));
        await SendAsync(new UpdateSecretRequest(secret.Uid, secret.Name, "Value", null) { Files = Utils.CreateTestFileCollection() });

        var request = new DeleteSecretRequest(secret.Uid);
        await SendAsync(request);

        var entity = await DbContext.Secrets.FindByUidAsync(secret.Uid);
        Assert.Null(entity);
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteSecretRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteSecretRequest(Guid.Empty)));
    }
}
