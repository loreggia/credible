using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Server.Services;
using Credible.Server.Tests.Features.Transforms;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// A folder permission can be limited to environments: it grants its level for their values, and at most Read for
/// the folder and its default values.
/// </summary>
public class EnvironmentPermissionsTest : FeatureTest
{
    private readonly Guid _clientUid = Guid.NewGuid();
    private Guid _folderUid;
    private Guid _production;
    private Guid _secretUid;
    private Guid _staging;

    protected override bool UseAdminByDefault => true;

    protected override bool UseAuditInterceptor => true;

    private GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    private UpdateSecret.Handler UpdateSecret => ServiceProvider.GetRequiredService<UpdateSecret.Handler>();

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
        _production = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("production", null, 2))).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        _folderUid = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;

        _secretUid = (
            await ServiceProvider
                .GetRequiredService<CreateSecret.Handler>()
                .HandleAsync(
                    new CreateSecretRequest(
                        _folderUid,
                        "Db",
                        "default",
                        [new SecretValueOverride(_staging, "stage"), new SecretValueOverride(_production, "prod")]
                    )
                )
        ).Uid;
    }

    [Test]
    public async Task Value_LimitedPermission_ReadsItsEnvironmentAndTheDefault()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));

        UseClient(_clientUid);

        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"))).Value)
            .IsEqualTo("stage");
        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Value)
            .IsEqualTo("default");
    }

    [Test]
    public async Task Value_OtherEnvironment_IsForbidden_NotTheDefault()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));

        UseClient(_clientUid);
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "production"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(exception.Message).IsEqualTo("This client can't read values for production.");
    }

    [Test]
    public async Task Value_OtherEnvironmentWithoutOverride_IsForbidden()
    {
        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        await createEnvironment.HandleAsync(new CreateEnvironmentRequest("qa", null, 3));
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));

        // the default value isn't handed out for an environment the client may not read
        UseClient(_clientUid);
        await Assert
            .ThrowsAsync<ApiException>(() => GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "qa")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Value_UnlimitedPermission_ReadsEveryEnvironment()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read));

        UseClient(_clientUid);

        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "production"))).Value)
            .IsEqualTo("prod");
        await Assert
            .That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"))).Value)
            .IsEqualTo("stage");
    }

    [Test]
    public async Task Version_OtherEnvironment_IsForbidden()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));

        UseClient(_clientUid);
        var getVersion = ServiceProvider.GetRequiredService<GetSecretVersion.Handler>();

        await Assert
            .That((await getVersion.HandleAsync(new GetSecretVersionRequest(_secretUid, 1, "staging"))).Value)
            .IsEqualTo("stage");
        await Assert
            .ThrowsAsync<ApiException>(() =>
                getVersion.HandleAsync(new GetSecretVersionRequest(_secretUid, 1, "production"))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Placeholder_OtherEnvironment_FailsTheTransform()
    {
        await ServiceProvider.CreateTransformAsync(
            _folderUid,
            "t",
            TransformTestData.TextStep("text", "TOKEN", "${secret:Db}")
        );
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));

        UseClient(_clientUid);
        var execute = ServiceProvider.GetRequiredService<ExecuteTransform.Handler>();
        var staging = await execute.HandleAsync(new ExecuteTransformRequest("Apps/t", "TOKEN", Environment: "staging"));
        var production = await execute.HandleAsync(
            new ExecuteTransformRequest("Apps/t", "TOKEN", Environment: "production")
        );

        await Assert.That(staging.Output).IsEqualTo("stage");
        await Assert.That(production.Success).IsFalse();
        await Assert.That(production.Output).Contains("This client can't read values for production.");
        await Assert.That(production.Output).DoesNotContain("prod\n");
    }

    [Test]
    public async Task Access_LimitedAndInherited_HighestLevelThatCountsWins()
    {
        var userUid = Guid.NewGuid();
        var user = await EnsureUserAsync(userUid);
        var group = new UserGroupEntity { Name = "devs", Users = [user] };
        DbContext.UserGroups.Add(group);
        await DbContext.SaveChangesAsync();

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var webUid = (await createFolder.HandleAsync(new CreateFolderRequest("Web", _folderUid, null))).Uid;

        // Write on staging on the parent folder for the user, Read everywhere on the folder through a group
        await SetPermissionsAsync(
            _folderUid,
            new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Write, [_staging])
        );
        await SetPermissionsAsync(
            webUid,
            new PermissionUpdateItem(null, group.Uid, PermissionType.UserGroup, PermissionLevel.Read)
        );

        UseNormalUser(userUid);
        var access = await ServiceProvider.GetRequiredService<IPermissionService>().GetFolderAccessAsync(webUid);

        await Assert.That(access.For(_staging)).IsEqualTo(PermissionLevel.Write);
        await Assert.That(access.For(_production)).IsEqualTo(PermissionLevel.Read);
        await Assert.That(access.Level).IsEqualTo(PermissionLevel.Read);
    }

    [Test]
    public async Task Access_LimitedWrite_IsReadOnTheFolder()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Write, _staging));

        UseNormalUser(userUid);
        var service = ServiceProvider.GetRequiredService<IPermissionService>();
        var access = await service.GetFolderAccessAsync(_folderUid);

        await Assert.That(await service.GetFolderPermissionAsync(_folderUid)).IsEqualTo(PermissionLevel.Read);
        await Assert.That(access.For(_staging)).IsEqualTo(PermissionLevel.Write);
        await Assert.That(access.For(_production)).IsEqualTo(PermissionLevel.None);
    }

    [Test]
    public async Task Detail_OnlyListsTheOverridesThatCanBeRead()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Read, _staging));

        UseNormalUser(userUid);
        var detail = await ServiceProvider
            .GetRequiredService<GetSecret.Handler>()
            .HandleAsync(new GetSecretRequest(_secretUid));

        await Assert.That(detail.Value).IsEqualTo("default");
        await Assert.That(detail.Overrides.Select(o => o.EnvironmentName)).IsEquivalentTo(["staging"]);
    }

    [Test]
    public async Task Detail_AnUnreadableHiddenOverride_IsNotRead()
    {
        // an override that can't be decrypted (if encrypted) in an environment the caller can't read
        await DbContext
            .SecretValues.Where(v => v.Environment != null && v.Environment.Uid == _production)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Value, "AAAA"));
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Read, _staging));

        UseNormalUser(userUid);
        var detail = await ServiceProvider
            .GetRequiredService<GetSecret.Handler>()
            .HandleAsync(new GetSecretRequest(_secretUid));

        await Assert.That(detail.Overrides.Single().Value).IsEqualTo("stage");
    }

    [Test]
    public async Task Update_LimitedWrite_ChangesItsOverride_AndKeepsTheHiddenOnes()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Write, _staging));

        UseNormalUser(userUid);
        await UpdateSecret.HandleAsync(
            new UpdateSecretRequest(_secretUid, "Db", "default", [new SecretValueOverride(_staging, "new")])
        );

        await Assert.That(await ValuesAsync()).IsEquivalentTo(["default", "production=prod", "staging=new"]);
    }

    [Test]
    public async Task Update_LimitedWrite_CanRemoveItsOverride()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Write, _staging));

        UseNormalUser(userUid);
        await UpdateSecret.HandleAsync(new UpdateSecretRequest(_secretUid, "Db", "default", []));

        await Assert.That(await ValuesAsync()).IsEquivalentTo(["default", "production=prod"]);
    }

    [Test]
    [Arguments("other", "default")]
    [Arguments("Db", "changed")]
    [Arguments("Db", null)]
    public async Task Update_LimitedWrite_ChangingTheSecretOrItsDefault_IsForbidden(string name, string? value)
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Write, _staging));

        UseNormalUser(userUid);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                UpdateSecret.HandleAsync(
                    new UpdateSecretRequest(_secretUid, name, value, [new SecretValueOverride(_staging, "stage")])
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);

        UseAdminUser();
        await Assert.That(await ValuesAsync()).IsEquivalentTo(["default", "production=prod", "staging=stage"]);
    }

    [Test]
    public async Task Update_LimitedWrite_ChangingAnotherEnvironment_IsForbidden()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Write, _staging));

        UseNormalUser(userUid);
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            UpdateSecret.HandleAsync(
                new UpdateSecretRequest(
                    _secretUid,
                    "Db",
                    "default",
                    [new SecretValueOverride(_staging, "stage"), new SecretValueOverride(_production, "mine")]
                )
            )
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(exception.Message).IsEqualTo("You can't change values for production.");
    }

    [Test]
    public async Task Revoke_NeedsWriteForTheEnvironment()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Write, _staging));

        UseNormalUser(userUid);
        var revoke = ServiceProvider.GetRequiredService<RevokeSecretValue.Handler>();
        await revoke.HandleAsync(new RevokeSecretValueRequest(_secretUid, "staging"));

        await Assert
            .ThrowsAsync<ApiException>(() => revoke.HandleAsync(new RevokeSecretValueRequest(_secretUid, "production")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => revoke.HandleAsync(new RevokeSecretValueRequest(_secretUid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task List_OtherEnvironment_IsForbidden()
    {
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Read, _staging));

        UseNormalUser(userUid);
        var list = ServiceProvider.GetRequiredService<SecretList.Handler>();
        var staging = await list.HandleAsync(new SecretListRequest(_folderUid) { EnvironmentUid = _staging });

        await Assert.That(staging.Items.Single().ValueSource).IsEqualTo(SecretValueSource.Override);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                list.HandleAsync(new SecretListRequest(_folderUid) { EnvironmentUid = _production })
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ExpiringList_OnlyListsTheOverridesThatCanBeRead()
    {
        var soon = DateTimeOffset.UtcNow.AddDays(1);
        await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(
                    _folderUid,
                    "Token",
                    null,
                    [new SecretValueOverride(_staging, "s", soon), new SecretValueOverride(_production, "p", soon)]
                )
            );
        var userUid = Guid.NewGuid();
        await SetPermissionsAsync(User(userUid, PermissionLevel.Read, _staging));

        UseNormalUser(userUid);
        var list = await ServiceProvider.GetRequiredService<ExpiringSecretList.Handler>().HandleAsync();

        await Assert.That(list.Items.Select(i => i.Environment ?? "default")).IsEquivalentTo(["staging"]);
    }

    [Test]
    public async Task Permissions_ListTheirEnvironments_AndAreAudited()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging, _production));

        var list = await ServiceProvider
            .GetRequiredService<PermissionList.Handler>()
            .HandleAsync(new FolderPermissionListRequest(_folderUid));

        var permission = list.Items.Single(p => p.ObjectUid == _clientUid);
        await Assert.That(permission.EnvironmentUids).IsEquivalentTo([_staging, _production]);
        await Assert.That(await DbContext.Audit.CountAsync(a => a.Table == "PermissionEnvironment")).IsEqualTo(2);
    }

    [Test]
    public async Task Permissions_UpdateReplacesTheEnvironments()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));
        var uid = (await DbContext.Permissions.SingleAsync(p => p.ObjectUid == _clientUid)).Uid;

        await SetPermissionsAsync(
            new PermissionUpdateItem(uid, _clientUid, PermissionType.Client, PermissionLevel.Read, [_production])
        );

        await Assert.That(await EnvironmentNamesAsync()).IsEquivalentTo(["production"]);
    }

    [Test]
    public async Task Permissions_UnknownEnvironment_IsBadRequest()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => SetPermissionsAsync(Client(PermissionLevel.Read, Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task DeleteEnvironment_PermissionLimitedToIt_NeedsForce_AndIsDeleted()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging));
        var delete = ServiceProvider.GetRequiredService<DeleteEnvironment.Handler>();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            delete.HandleAsync(new DeleteEnvironmentRequest(_staging))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(exception.Message).Contains("1 folder permission(s) limited to it");

        await delete.HandleAsync(new DeleteEnvironmentRequest(_staging, Force: true));

        // it isn't left counting for every environment
        await Assert.That(await DbContext.Permissions.AnyAsync(p => p.ObjectUid == _clientUid)).IsFalse();
        UseClient(_clientUid);
        await Assert
            .ThrowsAsync<ApiException>(() => GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "production")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task DeleteEnvironment_PermissionLimitedToOthersToo_OnlyLosesIt()
    {
        await SetPermissionsAsync(Client(PermissionLevel.Read, _staging, _production));
        var delete = ServiceProvider.GetRequiredService<DeleteEnvironment.Handler>();

        await delete.HandleAsync(new DeleteEnvironmentRequest(_staging, Force: true));

        await Assert.That(await EnvironmentNamesAsync()).IsEquivalentTo(["production"]);
    }

    private PermissionUpdateItem Client(PermissionLevel level, params Guid[] environments) =>
        new(null, _clientUid, PermissionType.Client, level, environments);

    private static PermissionUpdateItem User(Guid userUid, PermissionLevel level, params Guid[] environments) =>
        new(null, userUid, PermissionType.User, level, environments);

    private async Task<List<string>> EnvironmentNamesAsync() =>
        await DbContext
            .PermissionEnvironments.Where(e => e.Permission.ObjectUid == _clientUid)
            .Select(e => e.Environment.Name)
            .ToListAsync();

    // replaces the folder's permissions, as the current user
    private Task SetPermissionsAsync(params PermissionUpdateItem[] permissions) =>
        SetPermissionsAsync(_folderUid, permissions);

    private async Task SetPermissionsAsync(Guid folderUid, params PermissionUpdateItem[] permissions)
    {
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(new UpdateFolderPermissionsRequest(folderUid, permissions));
    }

    private async Task<List<string>> ValuesAsync()
    {
        DbContext.ChangeTracker.Clear();
        var rows = await DbContext
            .SecretValues.Where(v => v.Secret.Uid == _secretUid)
            .Select(v => new
            {
                Environment = v.Environment == null ? null : v.Environment.Name,
                EnvironmentUid = v.Environment == null ? (Guid?)null : v.Environment.Uid,
                v.KeyId,
                v.Value,
            })
            .ToListAsync();

        var protector = ServiceProvider.GetRequiredService<ISecretProtector>();
        var values = new List<string>();
        foreach (var row in rows)
        {
            var text = await protector.UnprotectTextAsync(
                row.KeyId,
                row.Value,
                ProtectionPurposes.SecretValue(_secretUid, row.EnvironmentUid)
            );
            values.Add(row.Environment == null ? text! : $"{row.Environment}={text}");
        }

        return values;
    }
}

/// <summary>
/// The tests of <see cref="EnvironmentPermissionsTest"/> with the values encrypted: the overrides the caller can't see
/// are kept as they are, not encrypted again.
/// </summary>
[InheritsTests]
public class EncryptedEnvironmentPermissionsTest : EnvironmentPermissionsTest
{
    protected override string? EncryptionKey => TestEncryptionKey;
}
