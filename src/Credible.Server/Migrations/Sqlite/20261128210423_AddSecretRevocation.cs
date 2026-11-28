using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261128210423_AddSecretRevocation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RevocationReason",
            table: "SecretValueVersion",
            type: "TEXT",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "RevokedAt",
            table: "SecretValueVersion",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RevokedBy",
            table: "SecretValueVersion",
            type: "TEXT",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RevocationReason",
            table: "SecretValue",
            type: "TEXT",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "RevokedAt",
            table: "SecretValue",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RevokedBy",
            table: "SecretValue",
            type: "TEXT",
            maxLength: 255,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "RevocationReason",
            table: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "RevokedAt",
            table: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "RevokedBy",
            table: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "RevocationReason",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "RevokedAt",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "RevokedBy",
            table: "SecretValue");
    }
}
