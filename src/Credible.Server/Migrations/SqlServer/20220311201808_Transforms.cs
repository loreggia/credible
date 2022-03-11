using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.SqlServer;

public partial class Transforms : Migration
{
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TransformSteps");

        migrationBuilder.DropTable(
            name: "Transforms");
    }

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Transforms",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Creator = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Modifier = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Uid = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Transforms", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TransformSteps",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: true),
                TransformId = table.Column<long>(type: "bigint", nullable: false),
                Type = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Creator = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Modifier = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Uid = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TransformSteps", x => x.Id);
                table.ForeignKey(
                    name: "FK_TransformSteps_Transforms_TransformId",
                    column: x => x.TransformId,
                    principalTable: "Transforms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TransformSteps_TransformId",
            table: "TransformSteps",
            column: "TransformId");
    }
}
