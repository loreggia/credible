using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Secrets;

public class UpdateSecretTest : FeatureTest<UpdateSecret.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task Update_NameValueAndFiles()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var secret = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret", withFile: true);
        // like a new request: the files created above aren't tracked anymore
        DbContext.ChangeTracker.Clear();

        await Handler.HandleAsync(
            new UpdateSecretRequest(secret.Uid, "Renamed", "New value", secret.FileUids)
            {
                Files = Utils.CreateTestFileCollection(),
            }
        );

        var entity = await DbContext
            .Secrets.Include(s => s.Values)
            .AsNoTracking()
            .SingleAsync(s => s.Uid == secret.Uid);
        await Assert.That(entity.Name).IsEqualTo("Renamed");
        await Assert.That(entity.Values.Single(v => v.EnvironmentId == null).Value).IsEqualTo("New value");

        var fileUids = await DbContext
            .SecretFiles.Where(f => f.Secret.Uid == secret.Uid)
            .Select(f => f.Uid)
            .ToListAsync();
        await Assert.That(fileUids).Count().IsEqualTo(1);
        await Assert.That(fileUids.Single()).IsNotEqualTo(secret.FileUids.Single());
    }

    [Test]
    public async Task Update_DoesNotDeleteFilesOfOtherSecrets()
    {
        // the user can write to its own folder but not read the other one
        var otherFolder = await ServiceProvider.CreateFolderAsync("Other");
        var otherSecret = await ServiceProvider.CreateSecretAsync(otherFolder.Uid, "Other", withFile: true);

        UseNormalUser(Guid.NewGuid());
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var secret = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret");

        await Handler.HandleAsync(new UpdateSecretRequest(secret.Uid, "Secret", "Value", otherSecret.FileUids));

        await Assert.That(await DbContext.SecretFiles.AnyAsync(f => f.Uid == otherSecret.FileUids[0])).IsTrue();
    }

    [Test]
    public async Task Update_WithoutPermission_IsForbidden()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var secret = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(secret.Uid, "Secret", "Changed", null))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Update_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(Guid.NewGuid(), "Secret", "Value", null))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(Guid.Empty, "Secret", "Value", null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(Guid.NewGuid(), "", "Value", null))
        );
    }
}
