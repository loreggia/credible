using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261129230942_UniqueFolderNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // folders and secrets are addressed by path, so names can't contain separators and are unique among their
        // siblings, ignoring case: separators become '-', surrounding whitespace is trimmed, and the duplicates (all
        // but the oldest) get ' (2)', ' (3)' and so on; numbered in a temporary table, as an UPDATE sees its own changes
        migrationBuilder.Sql(
            """
            UPDATE "Folder" SET "Name" = trim(replace(replace("Name", '/', '-'), '\', '-'));
            UPDATE "Secret" SET "Name" = trim(replace("Name", '/', '-'));

            CREATE TEMP TABLE "FolderNumber" AS
            SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "ParentId", lower("Name") ORDER BY "Id") AS "Number" FROM "Folder";
            UPDATE "Folder" SET "Name" = substr("Name", 1, 245) || ' (' || (SELECT n."Number" FROM "FolderNumber" AS n WHERE n."Id" = "Folder"."Id") || ')'
            WHERE "Id" IN (SELECT "Id" FROM "FolderNumber" WHERE "Number" > 1);
            DROP TABLE "FolderNumber";

            CREATE TEMP TABLE "SecretNumber" AS
            SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "FolderId", lower("Name") ORDER BY "Id") AS "Number" FROM "Secret";
            UPDATE "Secret" SET "Name" = "Name" || ' (' || (SELECT n."Number" FROM "SecretNumber" AS n WHERE n."Id" = "Secret"."Id") || ')'
            WHERE "Id" IN (SELECT "Id" FROM "SecretNumber" WHERE "Number" > 1);
            DROP TABLE "SecretNumber";
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // the old names aren't kept, and the new ones are valid before this migration too
    }
}
