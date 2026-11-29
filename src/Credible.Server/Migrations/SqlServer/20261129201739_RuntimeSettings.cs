using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.SqlServer;

/// <inheritdoc />
public partial class _20261129201739_RuntimeSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DataProtectionKeys",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                FriendlyName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Xml = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Setting",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                SensitiveValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                Value = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Creator = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Modifier = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Uid = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Setting", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Setting_Key",
            table: "Setting",
            column: "Key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DataProtectionKeys");

        migrationBuilder.DropTable(
            name: "Setting");
    }
}
