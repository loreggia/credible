using System.Text;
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
    public async Task CreateFileSecret_SavesTheFileAsItsDefault()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        var response = await Handler.HandleAsync(
            new CreateSecretRequest(folder.Uid, "Cert", null, null, SecretKind.File)
            {
                Files = Utils.CreateFiles((SecretFileParts.Default, "cert.pem", "-----BEGIN")),
            }
        );

        var secret = await DbContext.Secrets.Include(s => s.Values).SingleAsync(s => s.Uid == response.Uid);
        await Assert.That(secret.Kind).IsEqualTo(SecretKind.File);
        var value = secret.Values.Single();
        await Assert.That(value.EnvironmentId).IsNull();
        await Assert.That(value.Value).IsNull();
        await Assert.That(value.FileName).IsEqualTo("cert.pem");
        await Assert.That(value.ContentType).IsEqualTo("text/plain");
        await Assert.That(Encoding.UTF8.GetString(value.Content!)).IsEqualTo("-----BEGIN");
    }

    [Test]
    public async Task CreateFileSecret_KeepsOnlyTheFileName()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        var response = await Handler.HandleAsync(
            new CreateSecretRequest(folder.Uid, "Cert", null, null, SecretKind.File)
            {
                Files = Utils.CreateFiles((SecretFileParts.Default, @"..\dir/cert.pem", "x")),
            }
        );

        var value = await DbContext.SecretValues.SingleAsync(v => v.Secret.Uid == response.Uid);
        await Assert.That(value.FileName).IsEqualTo("cert.pem");
    }

    [Test]
    public async Task CreateFileSecret_WithoutFile_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new CreateSecretRequest(folder.Uid, "Cert", null, null, SecretKind.File))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreateFileSecret_WithAValue_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(
                    new CreateSecretRequest(folder.Uid, "Cert", "text", null, SecretKind.File)
                    {
                        Files = Utils.CreateTestFileCollection(),
                    }
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreateValueSecret_WithAFile_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(
                    new CreateSecretRequest(folder.Uid, "Secret", "Value") { Files = Utils.CreateTestFileCollection() }
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreateFileSecret_LargerThanTheMaximum_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var tooLarge = new string('x', (int)new SecretsOptions().MaxFileSize + 1);

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(
                new CreateSecretRequest(folder.Uid, "Big", null, null, SecretKind.File)
                {
                    Files = Utils.CreateFiles((SecretFileParts.Default, "big.bin", tooLarge)),
                }
            )
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(exception.Message).Contains("larger than the maximum");
        await Assert.That(await DbContext.Secrets.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task CreateFileSecret_FileForAnUnknownPart_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(
                    new CreateSecretRequest(folder.Uid, "Cert", null, null, SecretKind.File)
                    {
                        Files = Utils.CreateFiles(
                            (SecretFileParts.Default, "a.txt", "a"),
                            (Guid.NewGuid().ToString(), "b.txt", "b")
                        ),
                    }
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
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
    }

    [Test]
    public async Task CreateSecret_NameTakenInTheFolder_IsRefused_ButNotInAnother()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        var other = await ServiceProvider.CreateFolderAsync("Other");
        await Handler.HandleAsync(new CreateSecretRequest(folder.Uid, "Db", "value"));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new CreateSecretRequest(folder.Uid, " db ", "value"))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(exception.Message).IsEqualTo("A secret named 'db' already exists in this folder.");

        await Handler.HandleAsync(new CreateSecretRequest(other.Uid, "Db", "value"));
        await Assert.That(await DbContext.Secrets.CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task CreateSecret_NameWithSlash_IsRefused()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateSecretRequest(folder.Uid, "a/b", "value"))
        );
    }
}
