using Credible.Server.DataAccess.ProviderContexts;
using Credible.Shared.Models.Permissions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.DataAccess;

/// <summary>
/// The AddTransformFolders migration moves the transforms into a folder and turns the Transforms area into folder
/// permissions.
/// </summary>
public class TransformFolderMigrationTest : IAsyncDisposable
{
    private const string Before = "20261128131141_AddFileSecrets";
    private const string Migration = "20261128193356_AddTransformFolders";

    private static readonly Guid ClientUid = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");
    private static readonly Guid GroupUid = Guid.Parse("00000000-0000-0000-0000-000000000041");
    private static readonly Guid OtherUserUid = Guid.Parse("00000000-0000-0000-0000-000000000032");
    private static readonly Guid UserUid = Guid.Parse("00000000-0000-0000-0000-000000000031");

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private SqliteDbContext _dbContext = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteDbContext>().UseSqlite(_connection).Options;
        _dbContext = new SqliteDbContext(options, new ConfigurationBuilder().Build());

        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);

        // role 1 grants Write on transforms and role 2 Read, both to the user; the group has role 2; role 3 (the
        // other user's) grants nothing on transforms; one client has a uid as its id, the other doesn't
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Apps', 0, 0, 'test', 0, 'test', '00000000-0000-0000-0000-000000000001');
            INSERT INTO "Transforms" ("Id", "Name", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'appsettings', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000011'),
                   (2, 'web.config', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000012');
            INSERT INTO "AspNetRoles" ("Id", "Name", "Uid")
            VALUES (1, 'Editors', '00000000-0000-0000-0000-000000000021'),
                   (2, 'Readers', '00000000-0000-0000-0000-000000000022'),
                   (3, 'Client admins', '00000000-0000-0000-0000-000000000023');
            INSERT INTO "RolePermission" ("RoleId", "Area", "Level")
            VALUES (1, 1, 2), (2, 1, 1), (3, 2, 2);
            INSERT INTO "AspNetUsers" ("Id", "AccessFailedCount", "Created", "Creator", "EmailConfirmed", "LockoutEnabled", "Modified", "Modifier", "PhoneNumberConfirmed", "TwoFactorEnabled", "Uid")
            VALUES (1, 0, 0, 'a', 1, 0, 0, 'a', 0, 0, '00000000-0000-0000-0000-000000000031'),
                   (2, 0, 0, 'a', 1, 0, 0, 'a', 0, 0, '00000000-0000-0000-0000-000000000032');
            INSERT INTO "AspNetUserRoles" ("UserId", "RoleId") VALUES (1, 1), (1, 2), (2, 3);
            INSERT INTO "UserGroup" ("Id", "Name", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Developers', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000041');
            INSERT INTO "UserGroup_Role" ("UserGroupsId", "RolesId") VALUES (1, 2);
            INSERT INTO "OpenIddictApplications" ("Id", "ClientId", "DisplayName")
            VALUES ('a', '0f8fad5b-d9cb-469f-a165-70867728950e', 'Pipeline'), ('b', 'credible-ui', 'UI');
            """
        );
    }

    public async ValueTask DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Test]
    public async Task Transforms_MoveToANewRootFolder()
    {
        await MigrateAsync();

        var folder = await _dbContext.Folders.SingleAsync(f => f.Name == "Transforms");
        await Assert.That(folder.ParentId).IsNull();
        await Assert.That(folder.SortOrder).IsEqualTo(1);

        var folderIds = await _dbContext.Transforms.Select(t => t.FolderId).ToListAsync();
        await Assert.That(folderIds).IsEquivalentTo([folder.Id, folder.Id]);
    }

    [Test]
    public async Task Transforms_MoveToAnExistingRootFolderNamedTransforms()
    {
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (2, 'transforms', 1, 0, 'test', 0, 'test', '00000000-0000-0000-0000-000000000002');
            """
        );

        await MigrateAsync();

        await Assert.That(await _dbContext.Folders.CountAsync()).IsEqualTo(2);
        var folderIds = await _dbContext.Transforms.Select(t => t.FolderId).ToListAsync();
        await Assert.That(folderIds).IsEquivalentTo([2L, 2L]);
    }

    [Test]
    public async Task TransformsArea_BecomesPermissionsOnTheFolder()
    {
        await MigrateAsync();

        var folder = await _dbContext.Folders.SingleAsync(f => f.Name == "Transforms");
        var permissions = await _dbContext
            .Permissions.Where(p => p.FolderId == folder.Id)
            .Select(p => new
            {
                p.Type,
                p.ObjectUid,
                p.Level,
            })
            .ToListAsync();

        // the user gets the highest level of their roles; the other user and the client without a uid get nothing
        await Assert
            .That(permissions)
            .IsEquivalentTo([
                new
                {
                    Type = PermissionType.User,
                    ObjectUid = UserUid,
                    Level = PermissionLevel.Write,
                },
                new
                {
                    Type = PermissionType.UserGroup,
                    ObjectUid = GroupUid,
                    Level = PermissionLevel.Read,
                },
                new
                {
                    Type = PermissionType.Client,
                    ObjectUid = ClientUid,
                    Level = PermissionLevel.Read,
                },
            ]);
        await Assert.That(permissions).All().Satisfy(p => p.ObjectUid, x => x.IsNotEqualTo(OtherUserUid));

        var areas = await _dbContext.RolePermissions.Select(p => (int)p.Area).ToListAsync();
        await Assert.That(areas).IsEquivalentTo([(int)PermissionArea.Clients]);
    }

    [Test]
    public async Task WithoutTransforms_NoFolderOrPermissionsAreAdded()
    {
        await ExecuteAsync("""DELETE FROM "Transforms";""");

        await MigrateAsync();

        await Assert.That(await _dbContext.Folders.CountAsync()).IsEqualTo(1);
        await Assert.That(await _dbContext.Permissions.CountAsync()).IsEqualTo(0);
    }

    private async Task MigrateAsync()
    {
        await _dbContext.GetService<IMigrator>().MigrateAsync(Migration);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
