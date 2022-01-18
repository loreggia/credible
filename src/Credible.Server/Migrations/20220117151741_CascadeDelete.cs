using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations
{
    public partial class CascadeDelete : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Permission_AspNetUsers_UserId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_Folder_FolderId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_Secret_SecretId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_UserGroup_UserGroupId",
                table: "Permission");

            migrationBuilder.AddColumn<int>(
                name: "Level",
                table: "Permission",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_AspNetUsers_UserId",
                table: "Permission",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_Folder_FolderId",
                table: "Permission",
                column: "FolderId",
                principalTable: "Folder",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_Secret_SecretId",
                table: "Permission",
                column: "SecretId",
                principalTable: "Secret",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_UserGroup_UserGroupId",
                table: "Permission",
                column: "UserGroupId",
                principalTable: "UserGroup",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Permission_AspNetUsers_UserId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_Folder_FolderId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_Secret_SecretId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_UserGroup_UserGroupId",
                table: "Permission");

            migrationBuilder.DropColumn(
                name: "Level",
                table: "Permission");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_AspNetUsers_UserId",
                table: "Permission",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_Folder_FolderId",
                table: "Permission",
                column: "FolderId",
                principalTable: "Folder",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_Secret_SecretId",
                table: "Permission",
                column: "SecretId",
                principalTable: "Secret",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_UserGroup_UserGroupId",
                table: "Permission",
                column: "UserGroupId",
                principalTable: "UserGroup",
                principalColumn: "Id");
        }
    }
}
