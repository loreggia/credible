using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Environments;
using Credible.Server.Features.Home;
using Credible.Server.Features.Secrets;
using Credible.Server.Tests.Features.Clients;
using Credible.Server.Tests.Features.Secrets;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Home;

public class RecentChangesTest : FeatureTest<RecentChanges.Handler>
{
    protected override bool UseAuditInterceptor => true;

    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task RecentChanges_NameWhatChanged_NewestFirst()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        var secretUid = await ServiceProvider.CreateSecretAsync(folder.Uid, "db");

        var changes = await Handler.HandleAsync(new RecentChangesRequest());

        // creating the secret saves its value too: that's one change
        await Assert
            .That(changes.Select(c => (c.Type, c.Kind, c.Name!)))
            .IsEquivalentTo(
                [("Create", RecentChangeKind.Secret, "App/db"), ("Create", RecentChangeKind.Folder, "App")],
                CollectionOrdering.Matching
            );
        var secret = changes[0];
        await Assert.That(secret.Exists).IsTrue();
        await Assert.That(secret.FolderUid).IsEqualTo(folder.Uid);
        await Assert.That(secret.ItemUid).IsEqualTo(secretUid);
        await Assert.That(secret.SecretKind).IsEqualTo(SecretKind.Value);
        await Assert.That(changes[1].FolderUid).IsEqualTo(folder.Uid);
    }

    [Test]
    public async Task RecentChanges_NameAChangedSetting()
    {
        var setting = new SettingEntity { Key = "Credible:Test", Value = "a" };
        DbContext.Settings.Add(setting);
        await DbContext.SaveChangesAsync();
        setting.Value = "b";
        await DbContext.SaveChangesAsync();

        var changes = await Handler.HandleAsync(new RecentChangesRequest { Count = 1 });

        await Assert
            .That((changes[0].Type, changes[0].Kind, changes[0].Name))
            .IsEqualTo(("Update", RecentChangeKind.Setting, "Credible:Test"));
        await Assert.That(changes[0].Exists).IsTrue();
    }

    [Test]
    public async Task RecentChanges_SettingAValue_IsAnUpdateOfTheSecret()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        await MoveAuditBackAsync();
        await ServiceProvider
            .GetRequiredService<SetSecretValue.Handler>()
            .HandleAsync(new SetSecretValueRequest("App/db", "new value"));
        await MoveAuditBackAsync();
        await ServiceProvider.CreateSecretAsync(folder.Uid, "other");

        var changes = await Handler.HandleAsync(new RecentChangesRequest { Count = 2 });

        await Assert
            .That(changes.Select(c => (c.Type, c.Name!)))
            .IsEquivalentTo([("Create", "App/other"), ("Update", "App/db")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task RecentChanges_Deleted_NamedFromTheAudit_WithoutLink()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        var secretUid = await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        await ServiceProvider
            .GetRequiredService<DeleteSecret.Handler>()
            .HandleAsync(new DeleteSecretRequest(secretUid));

        var changes = await Handler.HandleAsync(new RecentChangesRequest { Count = 1 });

        var deleted = changes.Single();
        await Assert.That(deleted.Type).IsEqualTo("Delete");
        await Assert.That(deleted.Kind).IsEqualTo(RecentChangeKind.Secret);
        await Assert.That(deleted.Name).IsEqualTo("App/db");
        await Assert.That(deleted.Exists).IsFalse();
        await Assert.That(deleted.ItemUid).IsNull();
    }

    [Test]
    public async Task RecentChanges_ClientsAndEnvironments_ByName_WithWhoChangedThem()
    {
        var user = await EnsureUserAsync();
        await ServiceProvider
            .GetRequiredService<CreateEnvironment.Handler>()
            .HandleAsync(new CreateEnvironmentRequest("staging", null, 0));
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "Pipeline");

        var changes = await Handler.HandleAsync(new RecentChangesRequest { Count = 2 });

        await Assert
            .That(changes.Select(c => (c.Kind, c.Name!, c.Exists)))
            .IsEquivalentTo(
                [(RecentChangeKind.Client, "Pipeline", true), (RecentChangeKind.Environment, "staging", true)],
                CollectionOrdering.Matching
            );
        await Assert.That(changes.Select(c => c.UserName)).All(n => n == user.Email);
    }

    [Test]
    public async Task RecentChanges_LeaveOutSignInsAndChangesWithoutAUser()
    {
        await ServiceProvider.CreateFolderAsync("App");
        var now = DateTimeOffset.UtcNow.AddMinutes(1);
        DbContext.Audit.AddRange(
            new AuditEntity
            {
                Id = 0,
                Table = "OpenIddictAuthorizations",
                Type = "Create",
                UserId = Guid.NewGuid().ToString(),
                Date = now,
            },
            new AuditEntity
            {
                Id = 0,
                Table = "OpenIddictApplications",
                Type = "Update",
                UserId = "Unknown",
                Date = now,
            }
        );
        await DbContext.SaveChangesAsync();

        var changes = await Handler.HandleAsync(new RecentChangesRequest());

        await Assert.That(changes.Select(c => c.Name!)).IsEquivalentTo(["App"]);
    }

    [Test]
    public async Task RecentChanges_WithoutAuditPermission_Forbidden()
    {
        UseNormalUser();

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new RecentChangesRequest()))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    [Arguments(0)]
    [Arguments(RecentChanges.MaxCount + 1)]
    public async Task RecentChanges_CountOutOfRange_Invalid(int count)
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new RecentChangesRequest { Count = count })
        );
    }

    /// <summary>
    /// Moves the audit entries so far back a minute, so they don't look like part of the next change.
    /// </summary>
    private async Task MoveAuditBackAsync()
    {
        var entries = await DbContext.Audit.ToListAsync();
        foreach (var entry in entries)
        {
            entry.Date = entry.Date.AddMinutes(-1);
        }

        await DbContext.SaveChangesAsync();
    }
}
