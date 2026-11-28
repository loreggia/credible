using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// A secret has a default value and values overridden per environment; reads resolve the override first.
/// </summary>
public class SecretEnvironmentValuesTest : FeatureTest
{
    private Guid _folderUid;
    private Guid _production;
    private Guid _staging;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    private CreateSecret.Handler CreateSecret => ServiceProvider.GetRequiredService<CreateSecret.Handler>();

    private GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    private UpdateSecret.Handler UpdateSecret => ServiceProvider.GetRequiredService<UpdateSecret.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        _production = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("production", null, 2))).Uid;
        _staging = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null, 1))).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        _folderUid = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;
    }

    [Test]
    public async Task Value_ResolvesTheOverrideFirst_ThenTheDefault()
    {
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "Db", "default", [new SecretValueOverride(_production, "prod")])
        );

        var production = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "PRODUCTION"));
        var staging = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"));
        var none = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));

        await Assert.That(production.Value).IsEqualTo("prod");
        await Assert.That(production.Source).IsEqualTo(SecretValueSource.Override);
        await Assert.That(staging.Value).IsEqualTo("default");
        await Assert.That(staging.Source).IsEqualTo(SecretValueSource.Default);
        await Assert.That(none.Value).IsEqualTo("default");
        await Assert.That(none.Source).IsEqualTo(SecretValueSource.Default);
    }

    [Test]
    public async Task Value_OverrideWithoutDefault_IsOnlyThereForItsEnvironment()
    {
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "Db", null, [new SecretValueOverride(_production, "prod")])
        );

        var production = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "production"));

        await Assert.That(production.Value).IsEqualTo("prod");
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(exception.Message).IsEqualTo("The secret Apps/Db has no value for staging.");
    }

    [Test]
    public async Task Value_UnknownEnvironment_IsNotFound()
    {
        await CreateSecret.HandleAsync(new CreateSecretRequest(_folderUid, "Db", "default"));

        await Assert
            .ThrowsAsync<ApiException>(() => GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "qa")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Value_NeedsReadOnTheFolder_InEveryEnvironment()
    {
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "Db", "default", [new SecretValueOverride(_production, "prod")])
        );

        UseNormalUser(Guid.NewGuid());

        await Assert
            .ThrowsAsync<ApiException>(() => GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "production")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Detail_ListsTheDefaultAndTheOverrides_InTheEnvironmentsOrder()
    {
        var created = await CreateSecret.HandleAsync(
            new CreateSecretRequest(
                _folderUid,
                "Db",
                "default",
                [new SecretValueOverride(_production, "prod"), new SecretValueOverride(_staging, "stage")]
            )
        );

        var detail = await ServiceProvider
            .GetRequiredService<GetSecret.Handler>()
            .HandleAsync(new GetSecretRequest(created.Uid));

        await Assert.That(detail.Value).IsEqualTo("default");
        await Assert
            .That(detail.Overrides.Select(o => $"{o.EnvironmentName}={o.Value}"))
            .IsEquivalentTo(["staging=stage", "production=prod"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Update_ReplacesTheOverrides_AndNullKeepsThem()
    {
        var created = await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "Db", "default", [new SecretValueOverride(_production, "prod")])
        );

        await UpdateSecret.HandleAsync(
            new UpdateSecretRequest(created.Uid, "Db", "default", [new SecretValueOverride(_staging, "stage")])
        );

        await Assert.That(await OverridesAsync(created.Uid)).IsEquivalentTo(["staging=stage"]);

        await UpdateSecret.HandleAsync(new UpdateSecretRequest(created.Uid, "Db", "new default"));

        await Assert.That(await OverridesAsync(created.Uid)).IsEquivalentTo(["staging=stage"]);
        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(value.Value).IsEqualTo("new default");
    }

    [Test]
    public async Task Update_NullValue_RemovesTheDefault()
    {
        var created = await CreateSecret.HandleAsync(new CreateSecretRequest(_folderUid, "Db", "default"));

        await UpdateSecret.HandleAsync(new UpdateSecretRequest(created.Uid, "Db", null));

        await Assert.That(await DbContext.SecretValues.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task Overrides_AreValidated()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateSecret.HandleAsync(
                new CreateSecretRequest(
                    _folderUid,
                    "Db",
                    null,
                    [new SecretValueOverride(_production, "a"), new SecretValueOverride(_production, "b")]
                )
            )
        );
        // a value secret's override needs a value
        await Assert
            .ThrowsAsync<ApiException>(() =>
                CreateSecret.HandleAsync(
                    new CreateSecretRequest(_folderUid, "Db", null, [new SecretValueOverride(_production, null)])
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                CreateSecret.HandleAsync(
                    new CreateSecretRequest(_folderUid, "Db", null, [new SecretValueOverride(Guid.NewGuid(), "a")])
                )
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task List_ShowsWhereEachValueComesFrom()
    {
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "A-Override", "default", [new SecretValueOverride(_staging, "s")])
        );
        await CreateSecret.HandleAsync(new CreateSecretRequest(_folderUid, "B-Default", "default"));
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "C-OnlyProduction", null, [new SecretValueOverride(_production, "p")])
        );

        var list = ServiceProvider.GetRequiredService<SecretList.Handler>();
        var staging = await list.HandleAsync(new SecretListRequest(_folderUid) { EnvironmentUid = _staging });
        var defaults = await list.HandleAsync(new SecretListRequest(_folderUid));

        await Assert
            .That(staging.Items.Select(i => i.ValueSource))
            .IsEquivalentTo(
                [SecretValueSource.Override, SecretValueSource.Default, SecretValueSource.None],
                CollectionOrdering.Matching
            );
        await Assert
            .That(defaults.Items.Select(i => i.ValueSource))
            .IsEquivalentTo(
                [SecretValueSource.Default, SecretValueSource.Default, SecretValueSource.None],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task DeleteEnvironment_WithOverrides_NeedsForce()
    {
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "Db", "default", [new SecretValueOverride(_production, "prod")])
        );
        var delete = ServiceProvider.GetRequiredService<DeleteEnvironment.Handler>();

        await Assert
            .ThrowsAsync<ApiException>(() => delete.HandleAsync(new DeleteEnvironmentRequest(_production)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);

        // an environment without overrides doesn't need it
        await delete.HandleAsync(new DeleteEnvironmentRequest(_staging));

        await delete.HandleAsync(new DeleteEnvironmentRequest(_production, Force: true));

        var values = await DbContext.SecretValues.Select(v => v.Value ?? "<null>").ToListAsync();
        await Assert.That(values).IsEquivalentTo(["default"]);
    }

    [Test]
    public async Task Placeholders_UseTheEnvironmentsValues()
    {
        await CreateSecret.HandleAsync(
            new CreateSecretRequest(_folderUid, "Db", "default", [new SecretValueOverride(_production, "prod")])
        );

        var production = await new SecretPlaceholders(GetValue, "production").ReplaceAsync("db=${secret:Apps/Db}");
        var defaults = await new SecretPlaceholders(GetValue).ReplaceAsync("db=${secret:Apps/Db}");

        await Assert.That(production).IsEqualTo("db=prod");
        await Assert.That(defaults).IsEqualTo("db=default");
    }

    private async Task<List<string>> OverridesAsync(Guid secretUid) =>
        await DbContext
            .SecretValues.Where(v => v.Secret.Uid == secretUid && v.Environment != null)
            .Select(v => v.Environment!.Name + "=" + v.Value)
            .ToListAsync();
}
