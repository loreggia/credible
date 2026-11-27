using Credible.Server.DataAccess;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class DeleteSecretTest : FeatureTest<DeleteSecret.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task DeleteSecret()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));
        var createSecretHandler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        var secret = await createSecretHandler.HandleAsync(new CreateSecretRequest(folder.Uid, "Secret", "Value"));
        var updateSecretHandler = ServiceProvider.GetRequiredService<UpdateSecret.Handler>();
        await updateSecretHandler.HandleAsync(
            new UpdateSecretRequest(secret.Uid, secret.Name, "Value", null) { Files = Utils.CreateTestFileCollection() }
        );

        var request = new DeleteSecretRequest(secret.Uid);
        await Handler.HandleAsync(request);

        var entity = await DbContext.Secrets.FindByUidAsync(secret.Uid);
        Assert.Null(entity);
    }

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteSecretRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteSecretRequest(Guid.Empty)));
    }
}
