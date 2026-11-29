using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.SqlServer;

/// <inheritdoc />
public partial class _20261129230944_UniqueFolderNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // folders and secrets are addressed by path, so names can't contain separators and are unique among their
        // siblings, ignoring case: separators become '-', surrounding whitespace is trimmed, and the duplicates (all
        // but the oldest) get ' (2)', ' (3)' and so on
        migrationBuilder.Sql(
            """
            UPDATE [Folder] SET [Name] = LTRIM(RTRIM(REPLACE(REPLACE([Name], N'/', N'-'), N'\', N'-')));
            UPDATE [Secret] SET [Name] = LTRIM(RTRIM(REPLACE([Name], N'/', N'-')));
            """
        );

        migrationBuilder.Sql(
            """
            WITH [Numbered] AS (
                SELECT [Name], ROW_NUMBER() OVER (PARTITION BY [ParentId], LOWER([Name]) ORDER BY [Id]) AS [Number] FROM [Folder]
            )
            UPDATE [Numbered] SET [Name] = LEFT([Name], 245) + N' (' + CAST([Number] AS nvarchar(20)) + N')' WHERE [Number] > 1;
            """
        );

        migrationBuilder.Sql(
            """
            WITH [Numbered] AS (
                SELECT [Name], ROW_NUMBER() OVER (PARTITION BY [FolderId], LOWER([Name]) ORDER BY [Id]) AS [Number] FROM [Secret]
            )
            UPDATE [Numbered] SET [Name] = [Name] + N' (' + CAST([Number] AS nvarchar(20)) + N')' WHERE [Number] > 1;
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // the old names aren't kept, and the new ones are valid before this migration too
    }
}
