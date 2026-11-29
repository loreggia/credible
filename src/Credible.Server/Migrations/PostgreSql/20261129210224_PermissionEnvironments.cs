using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261129210224_PermissionEnvironments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PermissionEnvironment",
            columns: table => new
            {
                EnvironmentId = table.Column<long>(type: "bigint", nullable: false),
                PermissionId = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionEnvironment", x => new { x.PermissionId, x.EnvironmentId });
                table.ForeignKey(
                    name: "FK_PermissionEnvironment_Environment_EnvironmentId",
                    column: x => x.EnvironmentId,
                    principalTable: "Environment",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PermissionEnvironment_Permission_PermissionId",
                    column: x => x.PermissionId,
                    principalTable: "Permission",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PermissionEnvironment_EnvironmentId",
            table: "PermissionEnvironment",
            column: "EnvironmentId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PermissionEnvironment");
    }
}
