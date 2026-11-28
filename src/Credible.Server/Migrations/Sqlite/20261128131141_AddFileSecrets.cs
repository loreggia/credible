using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261128131141_AddFileSecrets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte[]>(
            name: "Content",
            table: "SecretValue",
            type: "BLOB",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ContentType",
            table: "SecretValue",
            type: "TEXT",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FileName",
            table: "SecretValue",
            type: "TEXT",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Kind",
            table: "Secret",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        // turn the files attached to secrets into file secrets
        migrationBuilder.Sql(
            """
            UPDATE "Secret" SET "Kind" = 1
            WHERE NOT EXISTS (SELECT 1 FROM "SecretValue" AS v WHERE v."SecretId" = "Secret"."Id")
                AND (SELECT COUNT(*) FROM "SecretFile" AS f WHERE f."SecretId" = "Secret"."Id") = 1;
            """
        );

        migrationBuilder.Sql(
            """
            INSERT INTO "SecretValue" ("EnvironmentId", "SecretId", "Value", "Content", "FileName", "ContentType", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT NULL, f."SecretId", NULL, f."Content", substr(f."Name", 1, 255), substr(f."ContentType", 1, 255), f."Created", f."Creator", f."Modified", f."Modifier", hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
            FROM "SecretFile" AS f JOIN "Secret" AS s ON s."Id" = f."SecretId"
            WHERE s."Kind" = 1;
            """
        );

        migrationBuilder.Sql(
            """
            INSERT INTO "Secret" ("FolderId", "Name", "Kind", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT s."FolderId",
                CASE
                    WHEN EXISTS (
                        SELECT 1 FROM "Secret" AS o
                        WHERE o."FolderId" = s."FolderId" AND lower(o."Name") = lower(f."Name")
                    ) OR EXISTS (
                        SELECT 1 FROM "SecretFile" AS f2 JOIN "Secret" AS s2 ON s2."Id" = f2."SecretId"
                        WHERE s2."Kind" = 0 AND s2."FolderId" = s."FolderId"
                            AND lower(f2."Name") = lower(f."Name") AND f2."Id" < f."Id"
                    ) THEN f."Name" || ' (' || s."Name" || ')'
                    ELSE f."Name"
                END,
                1, f."Created", f."Creator", f."Modified", f."Modifier", f."Uid"
            FROM "SecretFile" AS f JOIN "Secret" AS s ON s."Id" = f."SecretId"
            WHERE s."Kind" = 0;
            """
        );

        migrationBuilder.Sql(
            """
            INSERT INTO "SecretValue" ("EnvironmentId", "SecretId", "Value", "Content", "FileName", "ContentType", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT NULL, n."Id", NULL, f."Content", substr(f."Name", 1, 255), substr(f."ContentType", 1, 255), f."Created", f."Creator", f."Modified", f."Modifier", hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
            FROM "SecretFile" AS f JOIN "Secret" AS n ON n."Uid" = f."Uid";
            """
        );

        migrationBuilder.DropTable(
            name: "SecretFile");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SecretFile",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SecretId = table.Column<long>(type: "INTEGER", nullable: false),
                Content = table.Column<byte[]>(type: "BLOB", nullable: false),
                ContentType = table.Column<string>(type: "TEXT", nullable: false),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                Creator = table.Column<string>(type: "TEXT", nullable: false),
                Modified = table.Column<long>(type: "INTEGER", nullable: false),
                Modifier = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Uid = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecretFile", x => x.Id);
                table.ForeignKey(
                    name: "FK_SecretFile_Secret_SecretId",
                    column: x => x.SecretId,
                    principalTable: "Secret",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SecretFile_SecretId",
            table: "SecretFile",
            column: "SecretId");

        // the default files of file secrets become files of those secrets again
        migrationBuilder.Sql(
            """
            INSERT INTO "SecretFile" ("SecretId", "Content", "ContentType", "Name", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT v."SecretId", v."Content", COALESCE(v."ContentType", 'application/octet-stream'), COALESCE(v."FileName", 'file'),
                v."Created", v."Creator", v."Modified", v."Modifier", v."Uid"
            FROM "SecretValue" AS v
            WHERE v."Content" IS NOT NULL AND v."EnvironmentId" IS NULL;
            """
        );

        migrationBuilder.Sql(
            """
            DELETE FROM "SecretValue" WHERE "Content" IS NOT NULL;
            """
        );

        migrationBuilder.DropColumn(
            name: "Content",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "ContentType",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "FileName",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "Kind",
            table: "Secret");
    }
}
