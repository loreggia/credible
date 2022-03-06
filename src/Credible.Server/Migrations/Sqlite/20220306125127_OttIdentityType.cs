using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite
{
    public partial class OttIdentityType : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "UserUid",
                table: "OneTimeToken",
                newName: "IdentityUid");

            migrationBuilder.AddColumn<int>(
                name: "IdentityType",
                table: "OneTimeToken",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdentityType",
                table: "OneTimeToken");

            migrationBuilder.RenameColumn(
                name: "IdentityUid",
                table: "OneTimeToken",
                newName: "UserUid");
        }
    }
}
