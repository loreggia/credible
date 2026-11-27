using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.SqlServer;

/// <inheritdoc />
public partial class _20261127233138_AddEnvironments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Environment",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                NormalizedName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Creator = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Modifier = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Uid = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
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
