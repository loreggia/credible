using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.SqlServer;

/// <inheritdoc />
public partial class _20261127001258_TokenCertificates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TokenCertificate",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                Generation = table.Column<int>(type: "int", nullable: false),
                NotAfter = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                NotBefore = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Usage = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TokenCertificate", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TokenCertificate_Usage_Generation",
            table: "TokenCertificate",
            columns: new[] { "Usage", "Generation" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TokenCertificate");
    }
}
