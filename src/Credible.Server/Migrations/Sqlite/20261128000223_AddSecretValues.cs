using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261128000223_AddSecretValues : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SecretValue",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                EnvironmentId = table.Column<long>(type: "INTEGER", nullable: true),
                SecretId = table.Column<long>(type: "INTEGER", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                Creator = table.Column<string>(type: "TEXT", nullable: false),
                Modified = table.Column<long>(type: "INTEGER", nullable: false),
                Modifier = table.Column<string>(type: "TEXT", nullable: false),
                Uid = table.Column<Guid>(type: "TEXT", nullable: false)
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
            SELECT NULL, "Id", "Value", "Created", "Creator", "Modified", "Modifier",
                hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-'
                || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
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
            type: "TEXT",
            nullable: true);

        // copy the default values back; overrides are lost
        migrationBuilder.Sql(
            """
            UPDATE "Secret" SET "Value" = (SELECT v."Value" FROM "SecretValue" AS v WHERE v."SecretId" = "Secret"."Id" AND v."EnvironmentId" IS NULL);
            """
        );

        migrationBuilder.DropTable(
            name: "SecretValue");
    }
}
