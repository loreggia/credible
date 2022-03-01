using System.Net;
using System.Text;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Xunit;
using Xunit.Abstractions;
using static Credible.Server.Features.Secrets.UpdateSecret;

namespace Credible.Server.Tests.Features.Secrets;

public class DeleteSecretTest : FeatureTest
{
    public DeleteSecretTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task DeleteSecret_DeletesData()
    {
        var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));
        var secret = await SendAsync(new CreateSecretRequest(folder.Uid, "Secret", "Value"));
        await using var fileStream = new MemoryStream();
        fileStream.Write(Encoding.UTF8.GetBytes("Test"));
        fileStream.Position = 0;
        var formFile = new FormFile(fileStream, 0, fileStream.Length, "files", "test.txt") { Headers = new HeaderDictionary { { "Content-Type", "text/plain" } } };
        var formFiles = new FormFileCollection { formFile };
        await SendAsync(new UpdateSecretInternalRequest(new UpdateSecretRequest(secret.Uid, secret.Name, "Value", null), formFiles));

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
