using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261127001256_TokenCertificates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TokenCertificate",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Data = table.Column<byte[]>(type: "BLOB", nullable: false),
                Generation = table.Column<int>(type: "INTEGER", nullable: false),
                NotAfter = table.Column<long>(type: "INTEGER", nullable: false),
                NotBefore = table.Column<long>(type: "INTEGER", nullable: false),
                Usage = table.Column<int>(type: "INTEGER", nullable: false)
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
