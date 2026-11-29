using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261129000301_AddSecretExpiration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ExpiresAt",
            table: "SecretValueVersion",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ExpiresAt",
            table: "SecretValue",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ExpiryNotice",
            table: "SecretValue",
            type: "integer",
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
