using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class MoveSecretTest : FeatureTest<MoveSecret.Handler>
{
    private Guid _apps;
    private Guid _other;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    private GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _apps = (await ServiceProvider.CreateFolderAsync("Apps")).Uid;
        _other = (await ServiceProvider.CreateFolderAsync("Other")).Uid;
    }

    [Test]
    public async Task Rename_KeepsTheValue()
    {
        var uid = await ServiceProvider.CreateSecretAsync(_apps, "Db");

        await Handler.HandleAsync(new MoveSecretRequest(uid, Name: " Database "));

        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Database"))).Value)
            .IsEqualTo("Value");
    }

    [Test]
    public async Task Move_ToAnotherFolder_KeepsTheValue()
    {
        var uid = await ServiceProvider.CreateSecretAsync(_apps, "Db");

        await Handler.HandleAsync(new MoveSecretRequest(uid, _other));

        await Assert.That((await GetValue.HandleAsync(new GetSecretValueRequest("Other/Db"))).Value).IsEqualTo("Value");
        await Assert
            .ThrowsAsync<ApiException>(() => GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task NameTakenInTheTarget_IsAConflict()
    {
        var uid = await ServiceProvider.CreateSecretAsync(_apps, "Db");
        await ServiceProvider.CreateSecretAsync(_other, "db");

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new MoveSecretRequest(uid, _other)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task WithoutWriteOnTheTarget_IsForbidden()
    {
        // the folder's permissions are replaced, so the secret is created first
        var uid = await ServiceProvider.CreateSecretAsync(_apps, "Db");
        var userUid = Guid.NewGuid();
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    _apps,
                    [new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Write)]
                )
            );
        UseNormalUser(userUid);

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new MoveSecretRequest(uid, _other)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task NeitherFolderNorName_IsInvalid()
    {
        var uid = await ServiceProvider.CreateSecretAsync(_apps, "Db");

        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new MoveSecretRequest(uid)));
    }
}
