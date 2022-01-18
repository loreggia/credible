using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations
{
    public partial class RemovedSecretPermissions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Permission_Secret_SecretId",
                table: "Permission");

            migrationBuilder.DropIndex(
                name: "IX_Permission_SecretId",
                table: "Permission");

            migrationBuilder.DropColumn(
                name: "SecretId",
                table: "Permission");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "SecretId",
                table: "Permission",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permission_SecretId",
                table: "Permission",
                column: "SecretId");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_Secret_SecretId",
                table: "Permission",
                column: "SecretId",
                principalTable: "Secret",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
