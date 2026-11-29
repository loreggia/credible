using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261129201736_RuntimeSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DataProtectionKeys",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                FriendlyName = table.Column<string>(type: "TEXT", nullable: true),
                Xml = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Setting",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Key = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                SensitiveValue = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                Value = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                Creator = table.Column<string>(type: "TEXT", nullable: false),
                Modified = table.Column<long>(type: "INTEGER", nullable: false),
                Modifier = table.Column<string>(type: "TEXT", nullable: false),
                Uid = table.Column<Guid>(type: "TEXT", nullable: false)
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
