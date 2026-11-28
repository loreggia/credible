using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261128201751_AddSecretVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "SecretValue",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "SecretValueVersion",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Content = table.Column<byte[]>(type: "bytea", nullable: true),
                ContentType = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                EnvironmentId = table.Column<long>(type: "bigint", nullable: true),
                FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                SecretId = table.Column<long>(type: "bigint", nullable: false),
                Value = table.Column<string>(type: "text", nullable: true),
                Version = table.Column<int>(type: "integer", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Creator = table.Column<string>(type: "text", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Modifier = table.Column<string>(type: "text", nullable: false),
                Uid = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecretValueVersion", x => x.Id);
                table.ForeignKey(
                    name: "FK_SecretValueVersion_Environment_EnvironmentId",
                    column: x => x.EnvironmentId,
                    principalTable: "Environment",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SecretValueVersion_Secret_SecretId",
                    column: x => x.SecretId,
                    principalTable: "Secret",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SecretValueVersion_EnvironmentId",
            table: "SecretValueVersion",
            column: "EnvironmentId");

        migrationBuilder.CreateIndex(
            name: "IX_SecretValueVersion_SecretId_EnvironmentId_Version",
            table: "SecretValueVersion",
            columns: new[] { "SecretId", "EnvironmentId", "Version" });

        // the existing values are their first version, set when they were last changed
        migrationBuilder.Sql(
            """
            UPDATE "SecretValue" SET "Version" = 1;

            INSERT INTO "SecretValueVersion" ("Content", "ContentType", "EnvironmentId", "FileName", "SecretId", "Value", "Version", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT "Content", "ContentType", "EnvironmentId", "FileName", "SecretId", "Value", 1, "Modified", "Modifier", "Modified", "Modifier", gen_random_uuid()
            FROM "SecretValue";
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "SecretValue");
    }
}
