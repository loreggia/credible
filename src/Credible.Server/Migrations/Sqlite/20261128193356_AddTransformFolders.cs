using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261128193356_AddTransformFolders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "FolderId",
            table: "Transforms",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);

        // transforms are stored in folders now: the existing ones go to a root folder named Transforms (created if
        // there's none), the users and groups whose roles granted the Transforms area get that level on it, and
        // clients, which could execute every transform, get Read
        migrationBuilder.Sql(
            """
            INSERT INTO "Folder" ("Name", "ParentId", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT 'Transforms', NULL, (SELECT COALESCE(MAX("SortOrder"), -1) + 1 FROM "Folder" WHERE "ParentId" IS NULL),
                MIN("Created"), 'migration', MIN("Created"), 'migration', hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
            FROM "Transforms"
            HAVING COUNT(*) > 0
                AND NOT EXISTS (SELECT 1 FROM "Folder" WHERE "ParentId" IS NULL AND lower("Name") = 'transforms');
            """
        );

        migrationBuilder.Sql(
            """
            UPDATE "Transforms" SET "FolderId" = (SELECT MIN("Id") FROM "Folder" WHERE "ParentId" IS NULL AND lower("Name") = 'transforms');
            """
        );

        migrationBuilder.Sql(
            """
            INSERT INTO "Permission" ("FolderId", "Level", "ObjectUid", "Type", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT f."Id", MAX(rp."Level"), u."Uid", 1, f."Created", 'migration', f."Created", 'migration', hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
            FROM "RolePermission" AS rp
            JOIN "AspNetUserRoles" AS ur ON ur."RoleId" = rp."RoleId"
            JOIN "AspNetUsers" AS u ON u."Id" = ur."UserId"
            CROSS JOIN (SELECT "Id", "Created" FROM "Folder" WHERE "Id" = (SELECT MIN("Id") FROM "Folder" WHERE "ParentId" IS NULL AND lower("Name") = 'transforms')) AS f
            WHERE rp."Area" = 1 AND rp."Level" > 0 AND EXISTS (SELECT 1 FROM "Transforms")
            GROUP BY f."Id", f."Created", u."Uid";

            INSERT INTO "Permission" ("FolderId", "Level", "ObjectUid", "Type", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT f."Id", MAX(rp."Level"), g."Uid", 2, f."Created", 'migration', f."Created", 'migration', hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
            FROM "RolePermission" AS rp
            JOIN "UserGroup_Role" AS gr ON gr."RolesId" = rp."RoleId"
            JOIN "UserGroup" AS g ON g."Id" = gr."UserGroupsId"
            CROSS JOIN (SELECT "Id", "Created" FROM "Folder" WHERE "Id" = (SELECT MIN("Id") FROM "Folder" WHERE "ParentId" IS NULL AND lower("Name") = 'transforms')) AS f
            WHERE rp."Area" = 1 AND rp."Level" > 0 AND EXISTS (SELECT 1 FROM "Transforms")
            GROUP BY f."Id", f."Created", g."Uid";

            INSERT INTO "Permission" ("FolderId", "Level", "ObjectUid", "Type", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT f."Id", 1, upper(a."ClientId"), 3, f."Created", 'migration', f."Created", 'migration', hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
            FROM "OpenIddictApplications" AS a
            CROSS JOIN (SELECT "Id", "Created" FROM "Folder" WHERE "Id" = (SELECT MIN("Id") FROM "Folder" WHERE "ParentId" IS NULL AND lower("Name") = 'transforms')) AS f
            WHERE a."ClientId" GLOB '[0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F]-[0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F]-[0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F]-[0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F]-[0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F][0-9a-fA-F]' AND EXISTS (SELECT 1 FROM "Transforms");

            DELETE FROM "RolePermission" WHERE "Area" = 1;
            """
        );

        migrationBuilder.CreateIndex(
            name: "IX_Transforms_FolderId",
            table: "Transforms",
            column: "FolderId");

        migrationBuilder.AddForeignKey(
            name: "FK_Transforms_Folder_FolderId",
            table: "Transforms",
            column: "FolderId",
            principalTable: "Folder",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Transforms_Folder_FolderId",
            table: "Transforms");

        migrationBuilder.DropIndex(
            name: "IX_Transforms_FolderId",
            table: "Transforms");

        migrationBuilder.DropColumn(
            name: "FolderId",
            table: "Transforms");
    }
}
