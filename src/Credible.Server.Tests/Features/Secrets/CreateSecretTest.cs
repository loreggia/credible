using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Secrets;

public class CreateSecretTest : FeatureTest<CreateSecret.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task CreateSecret()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));

        var request = new CreateSecretRequest(folder.Uid, "Secret", "Value");
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Name).IsEqualTo("Secret");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);
    }

    [Test]
    public async Task CreateSecret_WithFile()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));

        var request = new CreateSecretRequest(folder.Uid, "Secret", "Value")
        {
            Files = Utils.CreateTestFileCollection(),
        };
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Name).IsEqualTo("Secret");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);

        var files = await DbContext.SecretFiles.Where(f => f.Secret.Uid == response.Uid).ToListAsync();

        await Assert.That(files).IsNotEmpty();
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateSecretRequest(Guid.Empty, "Test", "Value"))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateSecretRequest(Guid.NewGuid(), "", "Value"))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateSecretRequest(Guid.NewGuid(), null!, "Value"))
        );
    }
}
