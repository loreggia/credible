using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261128210427_AddSecretRevocation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RevocationReason",
            table: "SecretValueVersion",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "RevokedAt",
            table: "SecretValueVersion",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RevokedBy",
            table: "SecretValueVersion",
            type: "character varying(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RevocationReason",
            table: "SecretValue",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "RevokedAt",
            table: "SecretValue",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RevokedBy",
            table: "SecretValue",
            type: "character varying(255)",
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
