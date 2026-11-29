using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261129230947_UniqueFolderNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // folders and secrets are addressed by path, so names can't contain separators and are unique among their
        // siblings, ignoring case: separators become '-', surrounding whitespace is trimmed, and the duplicates (all
        // but the oldest) get ' (2)', ' (3)' and so on
        migrationBuilder.Sql(
            """
            UPDATE "Folder" SET "Name" = trim(replace(replace("Name", '/', '-'), '\', '-'));
            UPDATE "Secret" SET "Name" = trim(replace("Name", '/', '-'));

            UPDATE "Folder" AS f SET "Name" = left(f."Name", 245) || ' (' || n."Number" || ')'
            FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "ParentId", lower("Name") ORDER BY "Id") AS "Number" FROM "Folder") AS n
            WHERE n."Id" = f."Id" AND n."Number" > 1;

            UPDATE "Secret" AS s SET "Name" = s."Name" || ' (' || n."Number" || ')'
            FROM (SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "FolderId", lower("Name") ORDER BY "Id") AS "Number" FROM "Secret") AS n
            WHERE n."Id" = s."Id" AND n."Number" > 1;
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // the old names aren't kept, and the new ones are valid before this migration too
    }
}
