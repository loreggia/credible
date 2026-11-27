using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261127233136_AddEnvironments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Environment",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                NormalizedName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                Creator = table.Column<string>(type: "TEXT", nullable: false),
                Modified = table.Column<long>(type: "INTEGER", nullable: false),
                Modifier = table.Column<string>(type: "TEXT", nullable: false),
                Uid = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Environment", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Environment_NormalizedName",
            table: "Environment",
            column: "NormalizedName",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Environment");
    }
}
