using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261127193149_AreaPermissions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "AspNetRoles",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "RolePermission",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Area = table.Column<int>(type: "integer", nullable: false),
                Level = table.Column<int>(type: "integer", nullable: false),
                RoleId = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RolePermission", x => x.Id);
                table.ForeignKey(
                    name: "FK_RolePermission_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserGroup_Role",
            columns: table => new
            {
                RolesId = table.Column<long>(type: "bigint", nullable: false),
                UserGroupsId = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserGroup_Role", x => new { x.RolesId, x.UserGroupsId });
                table.ForeignKey(
                    name: "FK_UserGroup_Role_AspNetRoles_RolesId",
                    column: x => x.RolesId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserGroup_Role_UserGroup_UserGroupsId",
                    column: x => x.UserGroupsId,
                    principalTable: "UserGroup",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RolePermission_RoleId_Area",
            table: "RolePermission",
            columns: new[] { "RoleId", "Area" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserGroup_Role_UserGroupsId",
            table: "UserGroup_Role",
            column: "UserGroupsId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RolePermission");

        migrationBuilder.DropTable(
            name: "UserGroup_Role");

        migrationBuilder.DropColumn(
            name: "Description",
            table: "AspNetRoles");
    }
}
