using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// One value of a secret is set by its path, creating the secret if needed, as the CLI's <c>secret set</c> does.
/// </summary>
public class SetSecretValueTest : FeatureTest
{
    private Guid _folderUid;
    private Guid _production;
    private Guid _staging;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    private SetSecretValue.Handler Set => ServiceProvider.GetRequiredService<SetSecretValue.Handler>();

    private GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        _production = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("production", null))).Uid;
        _staging = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null))).Uid;
        _folderUid = (await ServiceProvider.CreateFolderAsync("Apps")).Uid;
    }

    [Test]
    public async Task MissingSecret_IsCreated_WithTheValue()
    {
        var response = await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "secret"));

        await Assert.That(response.Created).IsTrue();
        await Assert.That(response.Name).IsEqualTo("Db");
        await Assert.That(response.Version).IsEqualTo(1);
        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(value.Value).IsEqualTo("secret");
        await Assert.That(value.Kind).IsEqualTo(SecretKind.Value);
    }

    [Test]
    public async Task ExistingSecret_GetsANewVersion_ButNotForTheSameValue()
    {
        await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "one"));

        var changed = await Set.HandleAsync(new SetSecretValueRequest("/apps/DB/", "two"));
        await Assert.That(changed.Created).IsFalse();
        await Assert.That(changed.Version).IsEqualTo(2);
        await Assert.That(changed.Name).IsEqualTo("Db");

        var same = await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "two"));
        await Assert.That(same.Version).IsEqualTo(2);
        await Assert.That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Value).IsEqualTo("two");
    }

    [Test]
    public async Task Override_IsSet_AndTheOtherValuesStay()
    {
        await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(_folderUid, "Db", "default", [new SecretValueOverride(_production, "prod")])
            );

        var response = await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "stage", "Staging"));

        await Assert.That(response.Version).IsEqualTo(1);
        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"))).Value)
            .IsEqualTo("stage");
        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "production"))).Value)
            .IsEqualTo("prod");
        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Value)
            .IsEqualTo("default");
    }

    [Test]
    public async Task UnknownEnvironment_IsNotFound()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "x", "qa")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// The CLI recognizes a missing folder by the start of the message (<c>SetSecretCommand</c>).
    /// </summary>
    [Test]
    public async Task NoCreate_MissingFolder_IsNamedAsTheCliExpects()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            Set.HandleAsync(new SetSecretValueRequest("Missing/Db", "x", Create: false))
        );

        await Assert.That(ex!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(ex.Message).StartsWith("The folder ");
    }

    [Test]
    public async Task NoCreate_MissingSecret_IsNotFound()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "x", Create: false)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await DbContext.Secrets.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task OtherKind_IsAConflict()
    {
        await ServiceProvider.CreateSecretAsync(_folderUid, "Cert", withFile: true);
        await ServiceProvider.CreateSecretAsync(_folderUid, "Db");

        // a value for a file secret, a file for a value secret, or the other kind given explicitly
        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/Cert", "x")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Set.HandleAsync(
                    new SetSecretValueRequest("Apps/Db", null)
                    {
                        Files = Utils.CreateFiles((SecretFileParts.Default, "a.txt", "file")),
                    }
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "x", Kind: SecretKind.File))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task File_CreatesAFileSecret_AndReplacesItsFile()
    {
        var created = await Set.HandleAsync(
            new SetSecretValueRequest("Apps/Cert", null)
            {
                Files = Utils.CreateFiles((SecretFileParts.Default, "a.pem", "first")),
            }
        );
        var replaced = await Set.HandleAsync(
            new SetSecretValueRequest("Apps/Cert", null)
            {
                Files = Utils.CreateFiles((SecretFileParts.Default, "b.pem", "second!")),
            }
        );

        await Assert.That(created.Created).IsTrue();
        await Assert.That(replaced.Version).IsEqualTo(2);
        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Cert"));
        await Assert.That(value.Kind).IsEqualTo(SecretKind.File);
        await Assert.That(value.File!.FileName).IsEqualTo("b.pem");
        await Assert.That(value.File.Size).IsEqualTo(7);
    }

    [Test]
    public async Task RevokedValue_SetAgain_IsANewVersion_ThatIsNotRevoked()
    {
        var uid = (await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "leaked"))).Uid;
        await ServiceProvider
            .GetRequiredService<RevokeSecretValue.Handler>()
            .HandleAsync(new RevokeSecretValueRequest(uid));

        // even the same value: setting it is how a revoked value is replaced
        var response = await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "leaked"));

        await Assert.That(response.Version).IsEqualTo(2);
        await Assert.That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Value).IsEqualTo("leaked");
    }

    [Test]
    public async Task Expiry_IsSet_AndClearedWhenNotGiven()
    {
        var expiresAt = new DateTimeOffset(2099, 3, 1, 12, 0, 0, TimeSpan.Zero);
        await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "one") { ExpiresAt = expiresAt });
        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Expiry!.ExpiresAt)
            .IsEqualTo(expiresAt);

        await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "two"));
        await Assert.That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Expiry).IsNull();
    }

    [Test]
    public async Task MissingFolder_IsNotFound_UnlessCreated()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/Web/Api/Key", "x")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);

        await Set.HandleAsync(new SetSecretValueRequest("Apps/Web/Api/Key", "x", CreateFolders: true));

        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Web/Api/Key"))).Value)
            .IsEqualTo("x");
    }

    [Test]
    [Arguments("Db")]
    [Arguments("Apps/")]
    [Arguments("Apps//Db")]
    [Arguments(" ")]
    public async Task Path_WithoutAFolderOrWithAnEmptyName_IsInvalid(string path)
    {
        await Assert.ThrowsAsync<ValidationException>(() => Set.HandleAsync(new SetSecretValueRequest(path, "x")));
    }

    [Test]
    public async Task WriteOnOneEnvironment_SetsItsOverride_ButNotTheDefaultOrANewSecret()
    {
        await ServiceProvider.CreateSecretAsync(_folderUid, "Db");
        var userUid = Guid.NewGuid();
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    _folderUid,
                    [new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Write, [_staging])]
                )
            );
        UseNormalUser(userUid);

        await Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "stage", "staging"));

        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "x")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/New", "x", "staging")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => Set.HandleAsync(new SetSecretValueRequest("Apps/Db", "x", "production")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }
}
