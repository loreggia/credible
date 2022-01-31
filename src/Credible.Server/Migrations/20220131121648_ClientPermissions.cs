using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations
{
    public partial class ClientPermissions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Permission_AspNetUsers_UserId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_UserGroup_UserGroupId",
                table: "Permission");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "Permission",
                newName: "UserGroupEntityId");

            migrationBuilder.RenameColumn(
                name: "UserGroupId",
                table: "Permission",
                newName: "UserEntityId");

            migrationBuilder.RenameIndex(
                name: "IX_Permission_UserId",
                table: "Permission",
                newName: "IX_Permission_UserGroupEntityId");

            migrationBuilder.RenameIndex(
                name: "IX_Permission_UserGroupId",
                table: "Permission",
                newName: "IX_Permission_UserEntityId");

            migrationBuilder.AddColumn<Guid>(
                name: "ObjectUid",
                table: "Permission",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Permission",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_AspNetUsers_UserEntityId",
                table: "Permission",
                column: "UserEntityId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_UserGroup_UserGroupEntityId",
                table: "Permission",
                column: "UserGroupEntityId",
                principalTable: "UserGroup",
                principalColumn: "Id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Permission_AspNetUsers_UserEntityId",
                table: "Permission");

            migrationBuilder.DropForeignKey(
                name: "FK_Permission_UserGroup_UserGroupEntityId",
                table: "Permission");

            migrationBuilder.DropColumn(
                name: "ObjectUid",
                table: "Permission");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Permission");

            migrationBuilder.RenameColumn(
                name: "UserGroupEntityId",
                table: "Permission",
                newName: "UserId");

            migrationBuilder.RenameColumn(
                name: "UserEntityId",
                table: "Permission",
                newName: "UserGroupId");

            migrationBuilder.RenameIndex(
                name: "IX_Permission_UserGroupEntityId",
                table: "Permission",
                newName: "IX_Permission_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_Permission_UserEntityId",
                table: "Permission",
                newName: "IX_Permission_UserGroupId");

            migrationBuilder.AddForeignKey(
                name: "FK_Permission_AspNetUsers_UserId",
                table: "Permission",
                column: "UserId",
                principalTable: "AspNetUsers",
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
    }
}
