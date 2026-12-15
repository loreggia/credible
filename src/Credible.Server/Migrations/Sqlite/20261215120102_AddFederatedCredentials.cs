using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261215120102_AddFederatedCredentials : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FederatedCredential",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ApplicationId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Provider = table.Column<int>(type: "INTEGER", nullable: false),
                Issuer = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                Audience = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                Subject = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                ClaimConditions = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                LastUsedAt = table.Column<long>(type: "INTEGER", nullable: true),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                Creator = table.Column<string>(type: "TEXT", nullable: false),
                Modified = table.Column<long>(type: "INTEGER", nullable: false),
                Modifier = table.Column<string>(type: "TEXT", nullable: false),
                Uid = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FederatedCredential", x => x.Id);
                table.ForeignKey(
                    name: "FK_FederatedCredential_OpenIddictApplications_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OpenIddictApplications",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FederatedCredential_ApplicationId",
            table: "FederatedCredential",
            column: "ApplicationId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FederatedCredential");
    }
}
