using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261201111025_RemoveOneTimeTokens : Migration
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
                Uid = table.Column<Guid>(type: "TEXT", nullable: false),
                ExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                IdentityType = table.Column<int>(type: "INTEGER", nullable: false),
                IdentityUid = table.Column<Guid>(type: "TEXT", nullable: false),
                Scopes = table.Column<string>(type: "TEXT", nullable: true),
                Token = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OneTimeToken", x => x.Uid);
            });
    }
}
