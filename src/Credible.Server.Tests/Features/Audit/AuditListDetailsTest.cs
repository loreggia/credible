using System.Collections;
using System.Globalization;
using System.Resources;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Audit;
using Credible.Server.Resources;
using Credible.Server.Tests.Features.Secrets;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Tests.Features.Audit;

/// <summary>
/// The details of the audit log's entries: the name of what was changed, its key and its values as fields.
/// </summary>
public class AuditListDetailsTest : FeatureTest<AuditList.Handler>
{
    protected override bool UseAuditInterceptor => true;

    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task CreatedRow_HasItsName_ItsRealKey_AndItsValues()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        var secretId = await DbContext.Secrets.Select(s => s.Id).SingleAsync();

        var entry = await GetEntryAsync("Secret", "Create");

        await Assert.That(entry.Name).IsEqualTo("App/db");
        // the audit recorded the temporary key the row had before it was saved
        await Assert.That(entry.Key).IsEqualTo(secretId.ToString());
        // the folder by its path, the kind by its name; no IDs, UID or creator, and no empty values
        await Assert
            .That(entry.Fields.Select(f => (f.Label, f.Value)))
            .IsEquivalentTo(new (string, string?)[] { ("Folder", "App"), ("Kind", "Value"), ("Name", "db") });
        await Assert.That(entry.Fields.Any(f => f.Changed)).IsFalse();
    }

    [Test]
    public async Task UpdatedRow_HasTheOldAndNewValues_WithReadableLabels()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        var environment = new EnvironmentEntity { Name = "Production", NormalizedName = "PRODUCTION" };
        DbContext.Environments.Add(environment);
        var value = await DbContext.SecretValues.SingleAsync();
        await DbContext.SaveChangesAsync();

        value.EnvironmentId = environment.Id;
        value.ExpiresAt = new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.Zero);
        await DbContext.SaveChangesAsync();

        var entry = await GetEntryAsync("SecretValue", "Update");

        await Assert.That(entry.Name).IsEqualTo("App/db · Production");
        await Assert.That(entry.Key).IsEqualTo(value.Id.ToString());
        // the modifier and the modification date aren't listed
        await Assert
            .That(entry.Fields.Select(f => (f.Label, f.OldValue, f.Value, f.Changed)))
            .IsEquivalentTo(
                new (string, string?, string?, bool)[]
                {
                    ("Environment", "Default", "Production", true),
                    ("Expires at", null, "2027-01-02T03:04:05+00:00", true),
                }
            );
        await Assert.That(entry.Fields.Single(f => f.Label == "Expires at").Format).IsEqualTo(AuditFieldFormat.Date);
    }

    [Test]
    public async Task HiddenValues_AreMarked()
    {
        var user = new UserEntity { UserName = "user@test", Email = "user@test" };
        DbContext.Users.Add(user);
        await DbContext.SaveChangesAsync();
        user.PasswordHash = "hash";
        await DbContext.SaveChangesAsync();

        var entry = await GetEntryAsync("AspNetUsers", "Update");

        // the security stamp is left out: it changes with every password and says nothing
        var field = entry.Fields.Single();
        await Assert
            .That((field.Label, field.Value, field.Format))
            .IsEqualTo(("Password hash", "***", AuditFieldFormat.Hidden));
        await Assert.That(entry.Name).IsEqualTo("user@test");
    }

    [Test]
    public async Task DeletedRow_IsNamedFromItsValues()
    {
        var environment = new EnvironmentEntity { Name = "Staging", NormalizedName = "STAGING" };
        DbContext.Environments.Add(environment);
        await DbContext.SaveChangesAsync();
        DbContext.Environments.Remove(environment);
        await DbContext.SaveChangesAsync();

        var entry = await GetEntryAsync("Environment", "Delete");

        await Assert.That(entry.Name).IsEqualTo("Staging");
        await Assert.That(entry.Key).IsEqualTo(environment.Id.ToString());
        await Assert.That(entry.Fields.Select(f => f.Label)).Contains("Name");
    }

    [Test]
    public async Task Details_AreInTheLanguageOfTheRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

        var entry = await GetEntryAsync("Secret", "Create");

        await Assert
            .That(entry.Fields.Select(f => (f.Label, f.Value)))
            .IsEquivalentTo(new (string, string?)[] { ("Ordner", "App"), ("Art", "Wert"), ("Name", "db") });
    }

    [Test]
    public async Task EveryValue_HasALabel()
    {
        var unnamed = ShownProperties()
            .Where(p => AuditFields.GetLabel(p) == null)
            .Select(p => $"{p.DeclaringType.ClrType.Name}.{p.Name}");

        await Assert.That(unnamed).IsEmpty().Because("Resources/AuditFieldTexts.resx has the names of the columns");
    }

    [Test]
    public async Task EveryLabel_IsForAValue()
    {
        var names = ShownProperties().Select(p => p.Name).ToHashSet();

        await Assert.That(GetKeys(AuditFieldTexts.ResourceManager).Where(k => !names.Contains(k))).IsEmpty();
    }

    [Test]
    public async Task EveryEnumValue_HasAName()
    {
        var names = ShownProperties()
            .Select(p => Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType)
            .Where(t => t.IsEnum)
            .Distinct()
            .SelectMany(t => Enum.GetNames(t).Select(n => t.Name + n));

        await Assert.That(GetKeys(EnumTexts.ResourceManager)).IsEquivalentTo(names);
    }

    [Test]
    public async Task CreatedPermission_NamesItsFolderAndWhomItIsGrantedTo()
    {
        // the folder and its creator's permission are saved together, so the permission has a temporary folder ID
        var folder = await ServiceProvider.CreateFolderAsync("App");
        var user = await AddUserAsync("alice@example.com");
        var permission = await DbContext.Permissions.FirstOrDefaultAsync();
        if (permission == null)
        {
            var folderEntity = await DbContext.Folders.SingleAsync(f => f.Uid == folder.Uid);
            permission = new PermissionEntity { Folder = folderEntity, ObjectUid = user.Uid };
            DbContext.Permissions.Add(permission);
        }

        permission.ObjectUid = user.Uid;
        permission.Type = PermissionType.User;
        permission.Level = PermissionLevel.Read;
        await DbContext.SaveChangesAsync();

        var entry = (await GetEntriesAsync()).First(e => e.Table == "Permission");

        await Assert.That(entry.Name).IsEqualTo("App · alice@example.com");
        await Assert.That(entry.Fields.Single(f => f.Label == "Granted to").Value).IsEqualTo("alice@example.com");
        await Assert.That(entry.Key).IsEqualTo(permission.Id.ToString());
    }

    [Test]
    public async Task RowsSavedTogether_ShowNoTemporaryKeys()
    {
        var folder = new FolderEntity { Name = "New" };
        DbContext.Permissions.Add(new PermissionEntity { Folder = folder, ObjectUid = Guid.NewGuid() });
        DbContext.RolePermissions.Add(new RolePermissionEntity { Role = new RoleEntity { Name = "Editor" } });
        await DbContext.SaveChangesAsync();

        var entries = await GetEntriesAsync();

        var values = entries.SelectMany(e => e.Fields.Select(f => f.Value).Append(e.Key)).OfType<string>();
        await Assert.That(values.Where(v => v.StartsWith('-'))).IsEmpty();
        // from the folder it belongs to now; the role's key isn't known, since a role permission has no UID to find it by
        var permission = entries.Single(e => e.Table == "Permission");
        await Assert.That(permission.Fields.Any(f => f.Label == "Folder")).IsTrue();
    }

    [Test]
    public async Task Update_NamesTheRow_EvenIfItsNameDidNotChange()
    {
        var client = new OpenIddictEntityFrameworkCoreApplication { ClientId = "build", DisplayName = "Build" };
        var credential = new FederatedCredentialEntity
        {
            ApplicationId = client.Id!,
            Name = "GitHub",
            Issuer = "https://issuer",
            Audience = "a",
            ClaimConditions = new() { ["ref"] = "a+b" },
        };
        var setting = new SettingEntity { Key = "Credible:Test", Value = "a" };
        var role = new RoleEntity { Name = "Editor" };
        var rolePermission = new RolePermissionEntity { Role = role, Area = PermissionArea.Users };
        DbContext.AddRange(client, credential, setting, role, rolePermission);
        await DbContext.SaveChangesAsync();
        credential.Audience = "b";
        setting.Value = "b";
        rolePermission.Level = PermissionLevel.Write;
        await DbContext.SaveChangesAsync();

        var entries = await GetEntriesAsync();
        AuditListItem Entry(string table, string type) => entries.Single(e => e.Table == table && e.Type == type);

        var update = Entry("FederatedCredential", "Update");
        await Assert.That(update.Name).IsEqualTo("Build · GitHub");
        // not the claim conditions, which are equal
        await Assert.That(update.Fields).IsEquivalentTo([new AuditField("Audience", "b", "a", true)]);
        await Assert.That(Entry("Setting", "Update").Name).IsEqualTo("Credible:Test");
        await Assert.That(Entry("RolePermission", "Update").Name).IsEqualTo("Editor");

        var created = Entry("FederatedCredential", "Create");
        await Assert.That(created.Key).IsEqualTo(credential.Id.ToString());
        await Assert.That(created.Fields.Single(f => f.Label == "Client").Value).IsEqualTo("Build");
        await Assert.That(created.Fields.Single(f => f.Label == "Claim conditions").Value).IsEqualTo("ref = a+b");
        await Assert.That(Entry("Setting", "Create").Key).IsEqualTo(setting.Id.ToString());
    }

    [Test]
    public async Task KeyOfSeveralColumns_IsListedAsFields()
    {
        var user = await AddUserAsync("alice@example.com");
        var role = new RoleEntity { Name = "Editor" };
        var group = new UserGroupEntity { Name = "Developers" };
        DbContext.AddRange(role, group);
        await DbContext.SaveChangesAsync();
        user.Roles.Add(role);
        user.Groups.Add(group);
        await DbContext.SaveChangesAsync();

        var entries = await GetEntriesAsync();

        var userRole = entries.Single(e => e.Table == "AspNetUserRoles" && e.Fields.Any(f => f.Value == "Editor"));
        await Assert.That(userRole.Key).IsNull();
        await Assert
            .That(userRole.Fields)
            .IsEquivalentTo([new AuditField("User", "alice@example.com"), new AuditField("Role", "Editor")]);
        await Assert
            .That(entries.Single(e => e.Table == "User_UserGroup").Fields)
            .IsEquivalentTo([new AuditField("User group", "Developers"), new AuditField("User", "alice@example.com")]);
    }

    [Test]
    public async Task ValueOfAnEnvironment_IsNamedWithIt()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        var secret = await DbContext.Secrets.SingleAsync();
        var environment = new EnvironmentEntity { Name = "Production", NormalizedName = "PRODUCTION" };
        var value = new SecretValueEntity { Secret = secret, Environment = environment };
        DbContext.Add(value);
        await DbContext.SaveChangesAsync();
        value.Version = 2;
        await DbContext.SaveChangesAsync();

        var entry = await GetEntryAsync("SecretValue", "Update");

        await Assert.That(entry.Name).IsEqualTo("App/db · Production");
    }

    [Test]
    public async Task RecordedValues_AreShownAsTheyAre_IfTheModelDoesNotKnowThem()
    {
        // a deleted folder, a renamed property, one that was hidden, and a table that's gone
        await AddAuditAsync(
            "Secret",
            """{"Id":7}""",
            """{"Name":"[]","FolderId":99,"OldName":"a","OldSecret":"***"}"""
        );
        await AddAuditAsync("Gone", """{"Id":8}""", """{"SomeValue":true}""");
        await AddAuditAsync("Setting", """{"Id":9}""", """{"Key":"k","SensitiveValue":"from before it was hidden"}""");
        await AddAuditAsync("Folder", "not JSON", "{");

        var entries = await GetEntriesAsync();
        AuditListItem Entry(string table) => entries.Single(e => e.Table == table);

        await Assert.That(Entry("Secret").Name).IsEqualTo("[]");
        await Assert
            .That(Entry("Secret").Fields)
            .IsEquivalentTo([
                new AuditField("Name", "[]"),
                new AuditField("Folder", "99"),
                new AuditField("OldName", "a"),
                new AuditField("OldSecret", "***", Format: AuditFieldFormat.Hidden),
            ]);
        await Assert.That(Entry("Gone").Fields).IsEquivalentTo([new AuditField("SomeValue", "Yes")]);
        await Assert.That(Entry("Gone").Key).IsEqualTo("8");
        await Assert.That(Entry("Setting").Fields.Single(f => f.Label == "Sensitive value").Value).IsEqualTo("***");
        await Assert.That(Entry("Folder").Fields).IsEmpty();
    }

    [Test]
    public async Task ListsOfOpenIddict_AreJoined()
    {
        DbContext.Add(
            new OpenIddictEntityFrameworkCoreApplication { ClientId = "c", Permissions = """["ept:token","scp:api"]""" }
        );
        await DbContext.SaveChangesAsync();

        var entry = await GetEntryAsync("OpenIddictApplications", "Create");

        await Assert.That(entry.Fields.Single(f => f.Label == "Permissions").Value).IsEqualTo("ept:token, scp:api");
        await Assert.That(entry.Fields.Single(f => f.Label == "Client ID").Value).IsEqualTo("c");
    }

    [Test]
    public async Task Names_AreReadWithoutTheRowsContent()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db", withFile: true);
        DbContext.ChangeTracker.Clear();

        await GetEntriesAsync();

        // tracked entities would have been loaded with all their columns
        await Assert.That(DbContext.ChangeTracker.Entries()).IsEmpty();
    }

    private async Task<UserEntity> AddUserAsync(string email)
    {
        var user = new UserEntity { UserName = email, Email = email };
        DbContext.Users.Add(user);
        await DbContext.SaveChangesAsync();
        return user;
    }

    private async Task AddAuditAsync(string table, string primaryKey, string newValues)
    {
        DbContext.Audit.Add(
            new AuditEntity
            {
                Id = 0,
                Table = table,
                Type = nameof(AuditType.Create),
                UserId = AuditEntities.SystemUserId,
                Date = DateTimeOffset.UtcNow,
                PrimaryKey = primaryKey,
                NewValues = newValues,
            }
        );
        await DbContext.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<AuditListItem>> GetEntriesAsync() =>
        (await Handler.HandleAsync(new AuditListRequest { PageSize = 100 }, CancellationToken.None)).Items.ToList();

    private async Task<AuditListItem> GetEntryAsync(string table, string type)
    {
        var entries = await GetEntriesAsync();
        return entries.Single(i => i.Table == table && i.Type == type);
    }

    private IEnumerable<IProperty> ShownProperties() =>
        DbContext
            .Model.GetEntityTypes()
            .Where(e =>
                e.ClrType != typeof(AuditEntity) && !e.ClrType.IsDefined(typeof(ExcludeFromAuditAttribute), true)
            )
            // a key of a single column isn't a field
            .SelectMany(e =>
                e.GetProperties()
                    .Where(p => !p.IsPrimaryKey() || e.FindPrimaryKey()!.Properties.Count > 1)
                    .Where(p => !AuditModel.IsHidden(p))
            );

    private static IEnumerable<string> GetKeys(ResourceManager texts) =>
        texts
            .GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .Select(e => (string)e.Key);
}
