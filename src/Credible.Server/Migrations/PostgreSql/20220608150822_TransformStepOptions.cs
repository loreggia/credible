using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql
{
    public partial class TransformStepOptions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Folder_Folder_ParentId",
                table: "Folder");

            migrationBuilder.AddColumn<string>(
                name: "Options",
                table: "TransformSteps",
                type: "text",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Folder_Folder_ParentId",
                table: "Folder",
                column: "ParentId",
                principalTable: "Folder",
                principalColumn: "Id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Folder_Folder_ParentId",
                table: "Folder");

            migrationBuilder.DropColumn(
                name: "Options",
                table: "TransformSteps");

            migrationBuilder.AddForeignKey(
                name: "FK_Folder_Folder_ParentId",
                table: "Folder",
                column: "ParentId",
                principalTable: "Folder",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
