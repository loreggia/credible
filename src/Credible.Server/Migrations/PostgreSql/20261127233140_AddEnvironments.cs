using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Credible.Server.Migrations.PostgreSql;

/// <inheritdoc />
public partial class _20261127233140_AddEnvironments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Environment",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Creator = table.Column<string>(type: "text", nullable: false),
                Modified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Modifier = table.Column<string>(type: "text", nullable: false),
                Uid = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Environment", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Environment_NormalizedName",
            table: "Environment",
            column: "NormalizedName",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Environment");
    }
}
