using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// The current version of a secret's default value or of one override can be revoked.
/// </summary>
public class SecretRevocationTest : FeatureTest
{
    private Guid _folderUid;
    private Guid _staging;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    private GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    private RevokeSecretValue.Handler Revoke => ServiceProvider.GetRequiredService<RevokeSecretValue.Handler>();

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        _staging = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null, 1))).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        _folderUid = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;
    }

    [Test]
    public async Task Revoked_ReadIsGone_WithTheReasonInTheDetail()
    {
        var uid = await CreateAsync("default");

        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid, null, "leaked in a log"));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Gone);
        await Assert.That(exception.Message).IsEqualTo("Apps/Db is revoked.");

        var detail = await ServiceProvider
            .GetRequiredService<GetSecret.Handler>()
            .HandleAsync(new GetSecretRequest(uid));
        await Assert.That(detail.Revocation!.Reason).IsEqualTo("leaked in a log");
    }

    [Test]
    public async Task RevokedOverride_OnlyThatEnvironmentIsGone()
    {
        var uid = await CreateAsync("default", new SecretValueOverride(_staging, "staging"));

        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid, "staging"));

        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Value)
            .IsEqualTo("default");
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Gone);
    }

    [Test]
    public async Task NewValue_UnrevokesIt_AsANewVersion()
    {
        var uid = await CreateAsync("leaked");
        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid));

        await ServiceProvider
            .GetRequiredService<UpdateSecret.Handler>()
            .HandleAsync(new UpdateSecretRequest(uid, "Db", "rotated", []));

        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(value.Value).IsEqualTo("rotated");
        await Assert.That(value.Version).IsEqualTo(2);

        // the history keeps that v1 was revoked, and it can't be restored or read
        var versions = await ServiceProvider
            .GetRequiredService<SecretVersionList.Handler>()
            .HandleAsync(new SecretVersionListRequest(uid));
        await Assert.That(versions.Items.Single(v => v.Version == 1).Revocation).IsNotNull();
        await Assert.That(versions.Items.Single(v => v.Version == 2).Revocation).IsNull();
        await Assert.ThrowsAsync<ApiException>(() =>
            ServiceProvider
                .GetRequiredService<RestoreSecretVersion.Handler>()
                .HandleAsync(new RestoreSecretVersionRequest(uid, 1))
        );
        var old = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", null, 1))
        );
        await Assert.That(old!.StatusCode).IsEqualTo(HttpStatusCode.Gone);
    }

    [Test]
    public async Task Unrevoke_MakesItReadableAgain()
    {
        var uid = await CreateAsync("default");
        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid));

        await ServiceProvider
            .GetRequiredService<UnrevokeSecretValue.Handler>()
            .HandleAsync(new UnrevokeSecretValueRequest(uid));

        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(value.Value).IsEqualTo("default");
        await Assert.That(value.Version).IsEqualTo(1);
    }

    [Test]
    public async Task Revoke_Twice_IsABadRequest()
    {
        var uid = await CreateAsync("default");
        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Revoke.HandleAsync(new RevokeSecretValueRequest(uid))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Revoke_AnOverrideThatDoesNotExist_IsNotFound()
    {
        var uid = await CreateAsync("default");

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Revoke.HandleAsync(new RevokeSecretValueRequest(uid, "staging"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Revoke_WithoutWriteOnTheFolder_IsForbidden()
    {
        var uid = await CreateAsync("default");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Revoke.HandleAsync(new RevokeSecretValueRequest(uid))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Transform_WithARevokedPlaceholder_Fails_UnlessSkipped()
    {
        var uid = await CreateAsync("p@ss");
        await ServiceProvider
            .GetRequiredService<CreateTransform.Handler>()
            .HandleAsync(
                new CreateTransformRequest(
                    _folderUid,
                    "t",
                    [
                        new CreateTransformRequest.TransformStep(
                            "text",
                            TransformsGlobals.HandlerNames.Text,
                            new Dictionary<string, string?> { ["Expression"] = "unused", ["Value"] = "x" }
                        ),
                    ]
                )
            );
        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid));
        var execute = ServiceProvider.GetRequiredService<ExecuteTransform.Handler>();

        var failed = await execute.HandleAsync(new ExecuteTransformRequest("Apps/t", "pw=${secret:Db}"));
        var skipped = await execute.HandleAsync(
            new ExecuteTransformRequest("Apps/t", "pw=${secret:Db}", SkipRevoked: true)
        );

        await Assert.That(failed.Success).IsFalse();
        await Assert.That(failed.Output).Contains("revoked");
        await Assert.That(skipped.Success).IsTrue();
        await Assert.That(skipped.Output).IsEqualTo("pw=${secret:Db}");
        await Assert.That(skipped.Warnings).IsEquivalentTo(["Apps/Db is revoked, skipped."]);
    }

    [Test]
    public async Task FolderItems_ShowTheRevokedValue()
    {
        var uid = await CreateAsync("default", new SecretValueOverride(_staging, "staging"));
        await Revoke.HandleAsync(new RevokeSecretValueRequest(uid, "staging"));
        var list = ServiceProvider.GetRequiredService<FolderItemList.Handler>();

        var defaults = await list.HandleAsync(new FolderItemListRequest(_folderUid));
        var staging = await list.HandleAsync(new FolderItemListRequest(_folderUid) { EnvironmentUid = _staging });

        await Assert.That(defaults.Items.Single().IsRevoked).IsFalse();
        await Assert.That(staging.Items.Single().IsRevoked).IsTrue();
    }

    private async Task<Guid> CreateAsync(string value, params SecretValueOverride[] overrides)
    {
        var handler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        return (await handler.HandleAsync(new CreateSecretRequest(_folderUid, "Db", value, overrides))).Uid;
    }
}
