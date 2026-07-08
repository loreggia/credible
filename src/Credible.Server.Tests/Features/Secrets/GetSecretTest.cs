using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class GetSecretTest : FeatureTest<GetSecret.Handler>
{
    public GetSecretTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task GetSecret()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));
        var createSecretHandler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        var secret = await createSecretHandler.HandleAsync(new CreateSecretRequest(folder.Uid, "Secret", "Value"));
        var updateSecretHandler = ServiceProvider.GetRequiredService<UpdateSecret.Handler>();
        await updateSecretHandler.HandleAsync(new UpdateSecretRequest(secret.Uid, secret.Name, "Value", null) { Files = Utils.CreateTestFileCollection() });

        var request = new GetSecretRequest(secret.Uid);
        var response = await Handler.HandleAsync(request);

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
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new GetSecretRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new GetSecretRequest(Guid.Empty)));
    }
}
