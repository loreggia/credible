using System.Net;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class GetSecretFileTest : FeatureTest<GetSecretFile.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task GetFile_ReturnsContent()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var secret = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret", withFile: true);

        var response = await Handler.HandleAsync(new GetSecretFileRequest(secret.FileUids.Single()));

        await Assert.That(response.Name).IsEqualTo("test.txt");
        await Assert.That(response.ContentType).IsEqualTo("text/plain");
        await Assert.That(await new StreamReader(response.Stream).ReadToEndAsync()).IsEqualTo("Test");
    }

    [Test]
    public async Task GetFile_WithoutPermission_IsForbidden()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var secret = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret", withFile: true);

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretFileRequest(secret.FileUids.Single()))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task GetFile_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretFileRequest(Guid.NewGuid()))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
