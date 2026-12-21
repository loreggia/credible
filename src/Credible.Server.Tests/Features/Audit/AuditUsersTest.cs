using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Audit;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using OpenIddict.EntityFrameworkCore.Models;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Audit;

public class AuditUsersTest : FeatureTest<AuditUsers.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Audit, PermissionLevel.Read)];

    [Test]
    public async Task Users_SystemFirst_ThenByName()
    {
        var user = new UserEntity { UserName = "zoe@example.com", Email = "zoe@example.com" };
        DbContext.Users.Add(user);
        var clientId = Guid.NewGuid().ToString();
        DbContext
            .Set<OpenIddictEntityFrameworkCoreApplication>()
            .Add(new OpenIddictEntityFrameworkCoreApplication { ClientId = clientId, DisplayName = "Build pipeline" });
        await DbContext.SaveChangesAsync();
        // a user that no longer exists is shown by its ID
        const string deleted = "0a3d5c1e-0000-4000-8000-000000000001";
        // the token table's entries are left out of the audit log
        AddAudit(user.Uid.ToString(), "Secret");
        AddAudit(user.Uid.ToString(), "Folder");
        AddAudit(clientId, "Secret");
        AddAudit(deleted, "Secret");
        AddAudit(AuditEntities.SystemUserId, "Setting");
        AddAudit("token-only", "OpenIddictTokens");
        await DbContext.SaveChangesAsync();

        var users = await Handler.HandleAsync(CancellationToken.None);

        await Assert
            .That(users)
            .IsEquivalentTo(
                [
                    new AuditUser(AuditEntities.SystemUserId, "System"),
                    new AuditUser(deleted, deleted),
                    new AuditUser(clientId, "Build pipeline"),
                    new AuditUser(user.Uid.ToString(), "zoe@example.com"),
                ],
                CollectionOrdering.Matching
            );
    }

    private void AddAudit(string userId, string table)
    {
        DbContext.Audit.Add(
            new AuditEntity
            {
                Id = 0,
                Table = table,
                Type = "Create",
                UserId = userId,
                Date = DateTimeOffset.UtcNow,
            }
        );
    }
}
