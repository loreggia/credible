using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Audit;
using Credible.Server.Features.Home;
using Credible.Shared.Models.Audit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Tests.Features.Audit;

public class AuditModelTest : DbContextTest
{
    private IEntityType EntityType<TEntity>() => DbContext.Model.FindEntityType(typeof(TEntity))!;

    [Test]
    public async Task EveryTable_HasAName()
    {
        var unnamed = DbContext
            .Model.GetEntityTypes()
            .Select(e => e.GetTableName()!)
            .Where(t => t != AuditModel.GetTable<AuditEntity>(DbContext.Model))
            .Where(t => AuditEntities.FindTables(t).All(n => !n.Equals(t, StringComparison.OrdinalIgnoreCase)));

        // add a new table to AuditEntities
        await Assert.That(unnamed).IsEmpty();
    }

    /// <summary>
    /// The entities whose entries only say what they are, e.g. "User role". A new entity is either added to
    /// <see cref="AuditRowSource.All"/>, so its entries are named, or here.
    /// </summary>
    [Test]
    public async Task EveryEntity_IsNamedOrKnownToHaveNoName()
    {
        await Assert
            .That(GetTablesExcept(AuditRowSource.All.Keys))
            .IsEquivalentTo(
                new[]
                {
                    "AspNetRoleClaims",
                    "AspNetUserClaims",
                    "AspNetUserLogins",
                    "AspNetUserRoles",
                    "AspNetUserTokens",
                    "DataKey",
                    "DataProtectionKeys",
                    // named from the folder tree
                    "Folder",
                    "OpenIddictAuthorizations",
                    "OpenIddictScopes",
                    "OpenIddictTokens",
                    "PermissionEnvironment",
                    "TokenCertificate",
                    "UserGroup_Role",
                    "User_UserGroup",
                }
            );
    }

    /// <summary>
    /// The entities whose changes the home page doesn't list. A new entity is either added to
    /// <see cref="RecentChanges.Kinds"/> or here.
    /// </summary>
    [Test]
    public async Task EveryEntity_IsARecentChangeOrKnownNotToBe()
    {
        await Assert
            .That(GetTablesExcept(RecentChanges.Kinds.Keys))
            .IsEquivalentTo(
                new[]
                {
                    "AspNetRoleClaims",
                    "AspNetUserClaims",
                    "AspNetUserLogins",
                    "AspNetUserRoles",
                    "AspNetUserTokens",
                    "DataKey",
                    "DataProtectionKeys",
                    "FederatedCredential",
                    "OpenIddictAuthorizations",
                    "OpenIddictScopes",
                    "OpenIddictTokens",
                    "PermissionEnvironment",
                    "RolePermission",
                    "SecretValueVersion",
                    "TokenCertificate",
                    "TransformSteps",
                    "UserGroup_Role",
                    "User_UserGroup",
                }
            );
    }

    private string[] GetTablesExcept(IEnumerable<Type> entities) =>
        DbContext
            .Model.GetEntityTypes()
            .Where(e => e.ClrType != typeof(AuditEntity) && !entities.Contains(e.ClrType))
            .Select(e => e.GetTableName()!)
            .ToArray();

    [Test]
    public async Task IsHidden()
    {
        async Task AssertHidden<TEntity>(string property, bool expected) =>
            await Assert.That(AuditModel.IsHidden(EntityType<TEntity>().FindProperty(property)!)).IsEqualTo(expected);

        await AssertHidden<SecretEntity>(nameof(SecretEntity.Uid), true);
        await AssertHidden<SecretEntity>(nameof(SecretEntity.Modifier), true);
        await AssertHidden<SecretEntity>(nameof(SecretEntity.Name), false);
        await AssertHidden<SecretEntity>(nameof(SecretEntity.FolderId), false);
        // the data key
        await AssertHidden<SecretValueEntity>(nameof(SecretValueEntity.KeyId), true);
        await AssertHidden<SecretValueEntity>(nameof(SecretValueEntity.ExpiryNotice), true);
        await AssertHidden<EnvironmentEntity>(nameof(EnvironmentEntity.NormalizedName), true);
        await AssertHidden<RoleEntity>(nameof(RoleEntity.Uid), true);
        await AssertHidden<RoleEntity>(nameof(RoleEntity.NormalizedName), true);
        await AssertHidden<UserEntity>(nameof(IdentityUser.NormalizedEmail), true);
        await AssertHidden<UserEntity>(nameof(IdentityUser.SecurityStamp), true);
        await AssertHidden<UserEntity>(nameof(IdentityUser.ConcurrencyStamp), true);
        await AssertHidden<OpenIddictEntityFrameworkCoreApplication>("ConcurrencyToken", true);
        await AssertHidden<OpenIddictEntityFrameworkCoreApplication>("ClientId", false);
    }

    /// <summary>
    /// The audit log's rows keep the names that columns had when they were written, so a renamed property is no longer
    /// recognized in the older ones: they show it under its old name, and a reference by its key. Update the list if
    /// that's fine.
    /// </summary>
    [Test]
    public async Task RecordedNames_DontChangeUnnoticed()
    {
        var names = DbContext
            .Model.GetEntityTypes()
            .Where(e => e.ClrType.Assembly == typeof(AuditModel).Assembly)
            .Where(e =>
                !e.ClrType.IsDefined(typeof(ExcludeFromAuditAttribute), false) && e.ClrType != typeof(AuditEntity)
            )
            // only has columns of the framework
            .Where(e => e.ClrType != typeof(UserEntity))
            .OrderBy(e => e.GetTableName(), StringComparer.Ordinal)
            .Select(e =>
                $"{e.GetTableName()}: "
                + string.Join(
                    ", ",
                    e.GetProperties()
                        .Where(p => p.PropertyInfo?.DeclaringType?.Assembly == typeof(AuditModel).Assembly)
                        .Where(p => !AuditModel.IsHidden(p) && p.Name != nameof(IEntity.Id))
                        .Select(p => p.Name)
                        .Order(StringComparer.Ordinal)
                )
            );

        await Assert
            .That(string.Join('\n', names))
            .IsEqualTo(
                """
                AspNetRoles: Description
                Environment: Description, Name, SortOrder
                FederatedCredential: ApplicationId, Audience, ClaimConditions, Issuer, LastUsedAt, Name, Provider, Subject
                Folder: Icon, Name, ParentId, SortOrder
                Permission: FolderId, Level, ObjectUid, Type
                PermissionEnvironment: EnvironmentId, PermissionId
                RolePermission: Area, Level, RoleId
                Secret: FolderId, Kind, Name
                SecretValue: Content, ContentType, EnvironmentId, ExpiresAt, FileName, RevocationReason, RevokedAt, RevokedBy, SecretId, Size, Value, Version
                Setting: Key, SensitiveValue, Value
                TransformSteps: Name, Options, Order, TransformId, Type
                Transforms: FolderId, Name
                UserGroup: Name
                """.ReplaceLineEndings("\n")
            );
    }
}
