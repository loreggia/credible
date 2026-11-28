using Credible.Server.Features.Environments;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// A file secret's values are files, overridden per environment like values.
/// </summary>
public class FileSecretsTest : FeatureTest
{
    private Guid _folderUid;
    private Guid _production;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    private CreateSecret.Handler CreateSecret => ServiceProvider.GetRequiredService<CreateSecret.Handler>();

    private UpdateSecret.Handler UpdateSecret => ServiceProvider.GetRequiredService<UpdateSecret.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        _production = (
            await ServiceProvider
                .GetRequiredService<CreateEnvironment.Handler>()
                .HandleAsync(new CreateEnvironmentRequest("production", null, 0))
        ).Uid;
        _folderUid = (await ServiceProvider.CreateFolderAsync("Apps")).Uid;
    }

    [Test]
    public async Task NewOverride_NeedsAFile_AndAnExistingOneKeepsItsFile()
    {
        var uid = await ServiceProvider.CreateSecretAsync(_folderUid, "Cert", withFile: true);

        await Assert
            .ThrowsAsync<ApiException>(() =>
                UpdateSecret.HandleAsync(
                    new UpdateSecretRequest(uid, "Cert", null, [new SecretValueOverride(_production, null)])
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);

        await UpdateSecret.HandleAsync(
            new UpdateSecretRequest(uid, "Cert", null, [new SecretValueOverride(_production, null)])
            {
                Files = Utils.CreateFiles((SecretFileParts.ForEnvironment(_production), "prod.pem", "prod")),
            }
        );
        DbContext.ChangeTracker.Clear();

        // saved again without uploads: both files stay
        await UpdateSecret.HandleAsync(
            new UpdateSecretRequest(uid, "Cert", null, [new SecretValueOverride(_production, null)])
        );

        var files = await DbContext
            .SecretValues.Where(v => v.Secret.Uid == uid)
            .OrderBy(v => v.EnvironmentId)
            .Select(v => v.FileName ?? "")
            .ToListAsync();
        await Assert.That(files).IsEquivalentTo(["test.txt", "prod.pem"]);
    }

    [Test]
    public async Task Value_OfAFileSecret_HasTheFileButNoValue()
    {
        await ServiceProvider.CreateSecretAsync(_folderUid, "Cert", withFile: true);

        var value = await ServiceProvider
            .GetRequiredService<GetSecretValue.Handler>()
            .HandleAsync(new GetSecretValueRequest("Apps/Cert"));

        await Assert.That(value.Kind).IsEqualTo(SecretKind.File);
        await Assert.That(value.Value).IsNull();
        await Assert.That(value.File).IsEqualTo(new SecretFileInfo("test.txt", "text/plain", 4));
    }

    [Test]
    public async Task List_ShowsTheKindAndTheFile()
    {
        await ServiceProvider.CreateSecretAsync(_folderUid, "A-Cert", withFile: true);
        await ServiceProvider.CreateSecretAsync(_folderUid, "B-Value");

        var list = await ServiceProvider
            .GetRequiredService<SecretList.Handler>()
            .HandleAsync(new SecretListRequest(_folderUid));

        await Assert.That(list.Items[0].Kind).IsEqualTo(SecretKind.File);
        await Assert.That(list.Items[0].File).IsEqualTo(new SecretFileInfo("test.txt", "text/plain", 4));
        await Assert.That(list.Items[1].Kind).IsEqualTo(SecretKind.Value);
        await Assert.That(list.Items[1].File).IsNull();
    }

    [Test]
    public async Task Placeholder_ForAFileSecret_Fails()
    {
        await ServiceProvider.CreateSecretAsync(_folderUid, "Cert", withFile: true);
        var placeholders = new SecretPlaceholders(ServiceProvider.GetRequiredService<GetSecretValue.Handler>());

        var exception = await Assert.ThrowsAsync<SecretPlaceholderException>(() =>
            placeholders.ReplaceAsync("${secret:Apps/Cert}")
        );

        await Assert.That(exception!.Message).Contains("file secret");
    }

    [Test]
    public async Task ValueSecret_WithoutValue_IsNotFound()
    {
        await CreateSecret.HandleAsync(new CreateSecretRequest(_folderUid, "Empty", null));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            ServiceProvider
                .GetRequiredService<GetSecretValue.Handler>()
                .HandleAsync(new GetSecretValueRequest("Apps/Empty"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
