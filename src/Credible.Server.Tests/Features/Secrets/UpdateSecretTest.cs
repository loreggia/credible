using System.Text;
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
    public async Task Update_NameAndValue()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret");
        DbContext.ChangeTracker.Clear();

        await Handler.HandleAsync(new UpdateSecretRequest(uid, "Renamed", "New value"));

        var entity = await DbContext.Secrets.Include(s => s.Values).AsNoTracking().SingleAsync(s => s.Uid == uid);
        await Assert.That(entity.Name).IsEqualTo("Renamed");
        await Assert.That(entity.Values.Single(v => v.EnvironmentId == null).Value).IsEqualTo("New value");
    }

    [Test]
    public async Task UpdateFileSecret_WithoutUpload_KeepsTheFile()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Cert", withFile: true);
        DbContext.ChangeTracker.Clear();

        await Handler.HandleAsync(new UpdateSecretRequest(uid, "Renamed", null));

        var value = await DbContext.SecretValues.AsNoTracking().SingleAsync(v => v.Secret.Uid == uid);
        await Assert.That(value.FileName).IsEqualTo("test.txt");
        await Assert.That(Encoding.UTF8.GetString(value.Content!)).IsEqualTo("Test");
    }

    [Test]
    public async Task UpdateFileSecret_WithUpload_ReplacesTheFile()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Cert", withFile: true);
        DbContext.ChangeTracker.Clear();

        await Handler.HandleAsync(
            new UpdateSecretRequest(uid, "Cert", null)
            {
                Files = Utils.CreateFiles((SecretFileParts.Default, "new.txt", "New")),
            }
        );

        var value = await DbContext.SecretValues.AsNoTracking().SingleAsync(v => v.Secret.Uid == uid);
        await Assert.That(value.FileName).IsEqualTo("new.txt");
        await Assert.That(Encoding.UTF8.GetString(value.Content!)).IsEqualTo("New");
    }

    [Test]
    public async Task UpdateFileSecret_WithAValue_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Cert", withFile: true);

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UpdateSecretRequest(uid, "Cert", "text")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Update_WithoutPermission_IsForbidden()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var secret = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(secret, "Secret", "Changed"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Update_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(Guid.NewGuid(), "Secret", "Value"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(Guid.Empty, "Secret", "Value"))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateSecretRequest(Guid.NewGuid(), "", "Value"))
        );
    }

    [Test]
    public async Task Rename_ToAnotherSecretsName_IsRefused()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Db");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Other");
        DbContext.ChangeTracker.Clear();

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UpdateSecretRequest(uid, "DB", "value")))
            .And.HasProperty(x => x.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);

        // changing the case of its own name is fine
        await Handler.HandleAsync(new UpdateSecretRequest(uid, "OTHER", "value"));
        var entity = await DbContext.Secrets.AsNoTracking().SingleAsync(s => s.Uid == uid);
        await Assert.That(entity.Name).IsEqualTo("OTHER");
    }
}
