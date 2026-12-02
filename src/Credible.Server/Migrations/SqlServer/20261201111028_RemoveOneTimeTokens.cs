using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.SqlServer;

/// <inheritdoc />
public partial class _20261201111028_RemoveOneTimeTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OneTimeToken");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OneTimeToken",
            columns: table => new
            {
                Uid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                IdentityType = table.Column<int>(type: "int", nullable: false),
                IdentityUid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Scopes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Token = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OneTimeToken", x => x.Uid);
            });
    }
}
