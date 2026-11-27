using System.Text.Json.Nodes;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Tests.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Tests.DataAccess;

public class AuditRedactionTest : FeatureTest
{
    protected override bool UseAuditInterceptor => true;

    [Test]
    public async Task SecretValue_IsLeftOutOnUpdate()
    {
        var secret = new SecretEntity
        {
            Name = "name",
            Value = "created-value",
            Folder = new FolderEntity { Name = "folder" },
        };
        DbContext.Add(secret);
        await DbContext.SaveChangesAsync();

        secret.Name = "renamed";
        secret.Value = "updated-value";
        await DbContext.SaveChangesAsync();

        var entry = await DbContext.Audit.SingleAsync(a => a.Table == "Secret" && a.Type == "Update");
        await Assert.That(entry.AffectedColumns).Contains("Value");

        var oldValues = Values(entry.OldValues);
        var newValues = Values(entry.NewValues);
        await Assert.That(oldValues["Value"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
        await Assert.That(newValues["Value"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
        await Assert.That(oldValues["Name"]!.ToString()).IsEqualTo("name");
        await Assert.That(newValues["Name"]!.ToString()).IsEqualTo("renamed");

        var all = string.Join(" ", await DbContext.Audit.Select(a => a.OldValues + a.NewValues).ToListAsync());
        await Assert.That(all).DoesNotContain("created-value").And.DoesNotContain("updated-value");
    }

    [Test]
    public async Task SecretValue_ChangedToNull_IsLeftOut()
    {
        var secret = new SecretEntity
        {
            Name = "name",
            Value = "created-value",
            Folder = new FolderEntity { Name = "folder" },
        };
        DbContext.Add(secret);
        await DbContext.SaveChangesAsync();

        secret.Value = null;
        await DbContext.SaveChangesAsync();

        var entry = await DbContext.Audit.SingleAsync(a => a.Table == "Secret" && a.Type == "Update");
        await Assert.That(Values(entry.OldValues)["Value"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
        await Assert.That(Values(entry.NewValues)["Value"]).IsNull();
    }

    [Test]
    public async Task SecretFileContent_IsLeftOut()
    {
        var file = new SecretFileEntity
        {
            Name = "file.txt",
            ContentType = "text/plain",
            Content = "file content"u8.ToArray(),
            Secret = new SecretEntity
            {
                Name = "name",
                Folder = new FolderEntity { Name = "folder" },
            },
        };
        DbContext.Add(file);
        await DbContext.SaveChangesAsync();

        file.Content = "new content"u8.ToArray();
        await DbContext.SaveChangesAsync();

        var entry = await DbContext.Audit.SingleAsync(a => a.Table == "SecretFile" && a.Type == "Update");
        await Assert.That(Values(entry.OldValues)["Content"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
        await Assert.That(Values(entry.NewValues)["Content"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
    }

    [Test]
    public async Task PasswordHash_IsLeftOut()
    {
        var userManager = ServiceProvider.GetRequiredService<UserManager<UserEntity>>();
        var user = new UserEntity { UserName = "user@test", Email = "user@test" };
        await userManager.CreateAsync(user);

        await userManager.AddPasswordAsync(user, "A-password1");

        var entries = await DbContext.Audit.Where(a => a.Table == "AspNetUsers" && a.Type == "Update").ToListAsync();
        var entry = entries.Single(e => e.AffectedColumns!.Contains("PasswordHash"));
        await Assert.That(Values(entry.NewValues)["PasswordHash"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
        await Assert.That(Values(entry.NewValues)["SecurityStamp"]!.ToString()).IsEqualTo(AuditRedaction.RedactedValue);
    }

    [Test]
    public async Task IsRedacted()
    {
        async Task AssertRedacted(Type entityType, string property, bool expected)
        {
            var entity = DbContext.Model.FindEntityType(entityType)!;
            await Assert.That(AuditRedaction.IsRedacted(entity.FindProperty(property)!)).IsEqualTo(expected);
        }

        await AssertRedacted(typeof(SecretEntity), nameof(SecretEntity.Value), true);
        await AssertRedacted(typeof(SecretEntity), nameof(SecretEntity.Name), false);
        await AssertRedacted(typeof(OneTimeTokenEntity), nameof(OneTimeTokenEntity.Token), true);
        await AssertRedacted(typeof(UserEntity), nameof(UserEntity.PasswordHash), true);
        await AssertRedacted(typeof(UserEntity), nameof(UserEntity.Email), false);
        await AssertRedacted(typeof(IdentityUserToken<long>), nameof(IdentityUserToken<long>.Value), true);
        await AssertRedacted(
            typeof(OpenIddictEntityFrameworkCoreApplication),
            nameof(OpenIddictEntityFrameworkCoreApplication.ClientSecret),
            true
        );
        await AssertRedacted(
            typeof(OpenIddictEntityFrameworkCoreToken),
            nameof(OpenIddictEntityFrameworkCoreToken.Payload),
            true
        );
        await AssertRedacted(
            typeof(OpenIddictEntityFrameworkCoreToken),
            nameof(OpenIddictEntityFrameworkCoreToken.ReferenceId),
            true
        );
    }

    private static JsonObject Values(string? json) => JsonNode.Parse(json!)!.AsObject();
}
