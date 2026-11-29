using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Server.Jobs;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// Every value that's set is kept as a version, per secret and environment.
/// </summary>
public class SecretVersionsTest : FeatureTest
{
    private Guid _folderUid;
    private Guid _staging;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    private GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    private SecretVersionList.Handler ListVersions => ServiceProvider.GetRequiredService<SecretVersionList.Handler>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        _staging = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null, 1))).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        _folderUid = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;
    }

    [Test]
    public async Task EachChange_IsANewVersion_AnUnchangedValueIsNot()
    {
        var uid = await CreateAsync("v1");
        await UpdateAsync(uid, "v2");
        await UpdateAsync(uid, "v2");
        await UpdateAsync(uid, "v3");

        var versions = await ListVersions.HandleAsync(new SecretVersionListRequest(uid));

        await Assert.That(versions.Items.Select(v => v.Version)).IsEquivalentTo([3, 2, 1], CollectionOrdering.Matching);
        await Assert
            .That(versions.Items.Select(v => v.IsCurrent))
            .IsEquivalentTo([true, false, false], CollectionOrdering.Matching);
        var current = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(current.Version).IsEqualTo(3);
    }

    [Test]
    public async Task Version_ReadsThatVersion_AndIsAudited()
    {
        var uid = await CreateAsync("v1");
        await UpdateAsync(uid, "v2");

        var first = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", null, 1));

        await Assert.That(first.Value).IsEqualTo("v1");
        await Assert.That(first.Version).IsEqualTo(1);
        var audit = await DbContext.Audit.SingleAsync(a => a.Type == nameof(AuditType.Read));
        await Assert.That(audit.Table).IsEqualTo("SecretValueVersion");
        await Assert.That(audit.NewValues).Contains("\"Version\":1");
    }

    [Test]
    public async Task Version_Missing_IsNotFound()
    {
        await CreateAsync("v1");

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", null, 5))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Version_WithoutReadOnTheFolder_IsForbidden()
    {
        var uid = await CreateAsync("v1");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            ServiceProvider
                .GetRequiredService<GetSecretVersion.Handler>()
                .HandleAsync(new GetSecretVersionRequest(uid, 1))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Overrides_HaveTheirOwnVersions_OtherEnvironmentsUseTheDefaults()
    {
        var uid = await CreateAsync("default");
        await UpdateAsync(uid, "default", new SecretValueOverride(_staging, "s1"));
        await UpdateAsync(uid, "default", new SecretValueOverride(_staging, "s2"));

        var staging = await ListVersions.HandleAsync(new SecretVersionListRequest(uid) { Environment = "staging" });
        var defaults = await ListVersions.HandleAsync(new SecretVersionListRequest(uid));
        var first = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging", 1));

        await Assert.That(staging.Items.Select(v => v.Version)).IsEquivalentTo([2, 1], CollectionOrdering.Matching);
        await Assert.That(defaults.Items.Select(v => v.Version)).IsEquivalentTo([1]);
        await Assert.That(first.Value).IsEqualTo("s1");
        await Assert.That(first.Source).IsEqualTo(SecretValueSource.Override);
    }

    [Test]
    public async Task Restore_CopiesTheVersionAsANewOne()
    {
        var uid = await CreateAsync("v1");
        await UpdateAsync(uid, "v2");

        var restored = await ServiceProvider
            .GetRequiredService<RestoreSecretVersion.Handler>()
            .HandleAsync(new RestoreSecretVersionRequest(uid, 1));

        await Assert.That(restored.Version).IsEqualTo(3);
        var current = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(current.Value).IsEqualTo("v1");
        await Assert.That(current.Version).IsEqualTo(3);
    }

    [Test]
    public async Task Restore_ARemovedOverride_AddsItAgain_WithTheNextNumber()
    {
        var uid = await CreateAsync("default");
        await UpdateAsync(uid, "default", new SecretValueOverride(_staging, "s1"));
        await UpdateAsync(uid, "default");

        await ServiceProvider
            .GetRequiredService<RestoreSecretVersion.Handler>()
            .HandleAsync(new RestoreSecretVersionRequest(uid, 1, "staging"));

        var staging = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"));
        await Assert.That(staging.Value).IsEqualTo("s1");
        await Assert.That(staging.Source).IsEqualTo(SecretValueSource.Override);
        await Assert.That(staging.Version).IsEqualTo(2);
    }

    [Test]
    public async Task Restore_WithoutWriteOnTheFolder_IsForbidden()
    {
        var uid = await CreateAsync("v1");
        await UpdateAsync(uid, "v2");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            ServiceProvider
                .GetRequiredService<RestoreSecretVersion.Handler>()
                .HandleAsync(new RestoreSecretVersionRequest(uid, 1))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task FileSecrets_KeepEachFile()
    {
        var uid = await ServiceProvider.CreateSecretAsync(_folderUid, "Cert", withFile: true);
        await ServiceProvider
            .GetRequiredService<UpdateSecret.Handler>()
            .HandleAsync(
                new UpdateSecretRequest(uid, "Cert", null)
                {
                    Files = Utils.CreateFiles(("default", "new.txt", "new content")),
                }
            );

        var first = await ServiceProvider
            .GetRequiredService<GetSecretFile.Handler>()
            .HandleAsync(new GetSecretFileRequest(uid, null, 1));
        var versions = await ListVersions.HandleAsync(new SecretVersionListRequest(uid));

        await Assert.That(first.Name).IsNotEqualTo("new.txt");
        await Assert.That(versions.Items.Select(v => v.File!.FileName).First()).IsEqualTo("new.txt");
        await Assert.That(versions.TotalCount).IsEqualTo(2);
    }

    [Test]
    public async Task Cleanup_KeepsTheNewestVersions()
    {
        var uid = await CreateAsync("v1");
        for (var i = 2; i <= 5; i++)
        {
            await UpdateAsync(uid, $"v{i}");
        }

        var job = new SecretVersionCleanupJob(
            DbContext,
            new TestOptions<SecretsOptions>(new SecretsOptions { MaxVersions = 2 })
        );
        var removed = await job.CleanupAsync();

        await Assert.That(removed).IsEqualTo(3);
        var versions = await ListVersions.HandleAsync(new SecretVersionListRequest(uid));
        await Assert.That(versions.Items.Select(v => v.Version)).IsEquivalentTo([5, 4], CollectionOrdering.Matching);
        await Assert.That((await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))).Value).IsEqualTo("v5");
    }

    [Test]
    public async Task Cleanup_Zero_KeepsAll()
    {
        var uid = await CreateAsync("v1");
        await UpdateAsync(uid, "v2");

        var job = new SecretVersionCleanupJob(
            DbContext,
            new TestOptions<SecretsOptions>(new SecretsOptions { MaxVersions = 0 })
        );

        await Assert.That(await job.CleanupAsync()).IsEqualTo(0);
        await Assert.That((await ListVersions.HandleAsync(new SecretVersionListRequest(uid))).TotalCount).IsEqualTo(2);
    }

    private async Task<Guid> CreateAsync(string value)
    {
        var handler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        return (await handler.HandleAsync(new CreateSecretRequest(_folderUid, "Db", value))).Uid;
    }

    private async Task UpdateAsync(Guid uid, string value, params SecretValueOverride[] overrides)
    {
        var handler = ServiceProvider.GetRequiredService<UpdateSecret.Handler>();
        await handler.HandleAsync(new UpdateSecretRequest(uid, "Db", value, overrides));
    }
}
