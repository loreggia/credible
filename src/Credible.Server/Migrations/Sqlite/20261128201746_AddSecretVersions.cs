using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261128201746_AddSecretVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "SecretValue",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "SecretValueVersion",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Content = table.Column<byte[]>(type: "BLOB", nullable: true),
                ContentType = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true),
                EnvironmentId = table.Column<long>(type: "INTEGER", nullable: true),
                FileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true),
                SecretId = table.Column<long>(type: "INTEGER", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                Creator = table.Column<string>(type: "TEXT", nullable: false),
                Modified = table.Column<long>(type: "INTEGER", nullable: false),
                Modifier = table.Column<string>(type: "TEXT", nullable: false),
                Uid = table.Column<Guid>(type: "TEXT", nullable: false)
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
            SELECT "Content", "ContentType", "EnvironmentId", "FileName", "SecretId", "Value", 1, "Modified", "Modifier", "Modified", "Modifier", hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))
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
