using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261129000255_AddSecretExpiration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "ExpiresAt",
            table: "SecretValueVersion",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "ExpiresAt",
            table: "SecretValue",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ExpiryNotice",
            table: "SecretValue",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ExpiresAt",
            table: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "ExpiresAt",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "ExpiryNotice",
            table: "SecretValue");
    }
}
