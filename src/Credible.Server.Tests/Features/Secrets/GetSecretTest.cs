using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class GetSecretTest : FeatureTest<GetSecret.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task GetSecret()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));
        var createSecretHandler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        var secret = await createSecretHandler.HandleAsync(new CreateSecretRequest(folder.Uid, "Secret", "Value"));
        var updateSecretHandler = ServiceProvider.GetRequiredService<UpdateSecret.Handler>();
        await updateSecretHandler.HandleAsync(new UpdateSecretRequest(secret.Uid, secret.Name, "Value"));

        var request = new GetSecretRequest(secret.Uid);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Uid).IsEqualTo(secret.Uid);
        await Assert.That(response.FolderUid).IsEqualTo(folder.Uid);
        await Assert.That(response.Name).IsEqualTo("Secret");
        await Assert.That(response.Kind).IsEqualTo(SecretKind.Value);
        await Assert.That(response.Value).IsEqualTo("Value");
        await Assert.That(response.File).IsNull();
    }

    [Test]
    public async Task FileSecret_HasItsFileWithoutTheContent()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Files");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Cert", withFile: true);

        var response = await Handler.HandleAsync(new GetSecretRequest(uid));

        await Assert.That(response.Kind).IsEqualTo(SecretKind.File);
        await Assert.That(response.Value).IsNull();
        await Assert.That(response.File).IsEqualTo(new SecretFileInfo("test.txt", "text/plain", 4));
    }

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new GetSecretRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new GetSecretRequest(Guid.Empty)));
    }
}
