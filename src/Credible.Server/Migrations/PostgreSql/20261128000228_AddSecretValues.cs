using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261128000228_AddSecretValues : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SecretValue",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EnvironmentId = table.Column<long>(type: "bigint", nullable: true),
                SecretId = table.Column<long>(type: "bigint", nullable: false),
                Value = table.Column<string>(type: "text", nullable: true),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Creator = table.Column<string>(type: "text", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Modifier = table.Column<string>(type: "text", nullable: false),
                Uid = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecretValue", x => x.Id);
                table.ForeignKey(
                    name: "FK_SecretValue_Environment_EnvironmentId",
                    column: x => x.EnvironmentId,
                    principalTable: "Environment",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SecretValue_Secret_SecretId",
                    column: x => x.SecretId,
                    principalTable: "Secret",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SecretValue_EnvironmentId",
            table: "SecretValue",
            column: "EnvironmentId");

        migrationBuilder.CreateIndex(
            name: "IX_SecretValue_SecretId_EnvironmentId",
            table: "SecretValue",
            columns: new[] { "SecretId", "EnvironmentId" },
            unique: true);

        // copy the existing values into default values before the column goes
        migrationBuilder.Sql(
            """
            INSERT INTO "SecretValue" ("EnvironmentId", "SecretId", "Value", "Created", "Creator", "Modified", "Modifier", "Uid")
            SELECT NULL, "Id", "Value", "Created", "Creator", "Modified", "Modifier", gen_random_uuid()
            FROM "Secret" WHERE "Value" IS NOT NULL;
            """
        );

        migrationBuilder.DropColumn(
            name: "Value",
            table: "Secret");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Value",
            table: "Secret",
            type: "text",
            nullable: true);

        // copy the default values back; overrides are lost
        migrationBuilder.Sql(
            """
            UPDATE "Secret" AS s SET "Value" = v."Value"
            FROM "SecretValue" AS v WHERE v."SecretId" = s."Id" AND v."EnvironmentId" IS NULL;
            """
        );

        migrationBuilder.DropTable(
            name: "SecretValue");
    }
}
