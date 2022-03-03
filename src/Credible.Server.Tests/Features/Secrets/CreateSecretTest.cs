using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Secrets;

public class CreateSecretTest : FeatureTest
{
    public CreateSecretTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task CreateSecret()
    {
        var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));

        var request = new CreateSecretRequest(folder.Uid, "Secret", "Value");
        var response = await SendAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Secret", response.Name);
        Assert.NotEqual(Guid.Empty, response.Uid);
    }

    [Fact]
    public async Task CreateSecret_WithFile()
    {
        var folder = await SendAsync(new CreateFolderRequest("Folder", null, null));

        var request = new CreateSecretRequest(folder.Uid, "Secret", "Value") { Files = Utils.CreateTestFileCollection() };
        var response = await SendAsync(request);

        Assert.NotNull(response);
        Assert.Equal("Secret", response.Name);
        Assert.NotEqual(Guid.Empty, response.Uid);

        var files = await DbContext
            .SecretFiles
            .Where(f => f.Secret.Uid == response.Uid)
            .ToListAsync();

        Assert.NotEmpty(files);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateSecretRequest(Guid.Empty, "Test", "Value")));
        await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateSecretRequest(Guid.NewGuid(), "", "Value")));
        await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateSecretRequest(Guid.NewGuid(), null!, "Value")));
    }
}
