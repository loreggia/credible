using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Credible.Server.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261130201602_EncryptionAtRest : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "KeyId",
            table: "TokenCertificate",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "KeyId",
            table: "Setting",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "KeyId",
            table: "SecretValueVersion",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "Size",
            table: "SecretValueVersion",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "KeyId",
            table: "SecretValue",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "Size",
            table: "SecretValue",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "DataKey",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Created = table.Column<long>(type: "INTEGER", nullable: false),
                KekId = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                WrappedKey = table.Column<byte[]>(type: "BLOB", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DataKey", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TokenCertificate_KeyId",
            table: "TokenCertificate",
            column: "KeyId");

        migrationBuilder.CreateIndex(
            name: "IX_Setting_KeyId",
            table: "Setting",
            column: "KeyId");

        migrationBuilder.CreateIndex(
            name: "IX_SecretValueVersion_KeyId",
            table: "SecretValueVersion",
            column: "KeyId");

        migrationBuilder.CreateIndex(
            name: "IX_SecretValue_KeyId",
            table: "SecretValue",
            column: "KeyId");

        migrationBuilder.AddForeignKey(
            name: "FK_SecretValue_DataKey_KeyId",
            table: "SecretValue",
            column: "KeyId",
            principalTable: "DataKey",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_SecretValueVersion_DataKey_KeyId",
            table: "SecretValueVersion",
            column: "KeyId",
            principalTable: "DataKey",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Setting_DataKey_KeyId",
            table: "Setting",
            column: "KeyId",
            principalTable: "DataKey",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_TokenCertificate_DataKey_KeyId",
            table: "TokenCertificate",
            column: "KeyId",
            principalTable: "DataKey",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_SecretValue_DataKey_KeyId",
            table: "SecretValue");

        migrationBuilder.DropForeignKey(
            name: "FK_SecretValueVersion_DataKey_KeyId",
            table: "SecretValueVersion");

        migrationBuilder.DropForeignKey(
            name: "FK_Setting_DataKey_KeyId",
            table: "Setting");

        migrationBuilder.DropForeignKey(
            name: "FK_TokenCertificate_DataKey_KeyId",
            table: "TokenCertificate");

        migrationBuilder.DropTable(
            name: "DataKey");

        migrationBuilder.DropIndex(
            name: "IX_TokenCertificate_KeyId",
            table: "TokenCertificate");

        migrationBuilder.DropIndex(
            name: "IX_Setting_KeyId",
            table: "Setting");

        migrationBuilder.DropIndex(
            name: "IX_SecretValueVersion_KeyId",
            table: "SecretValueVersion");

        migrationBuilder.DropIndex(
            name: "IX_SecretValue_KeyId",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "KeyId",
            table: "TokenCertificate");

        migrationBuilder.DropColumn(
            name: "KeyId",
            table: "Setting");

        migrationBuilder.DropColumn(
            name: "KeyId",
            table: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "Size",
            table: "SecretValueVersion");

        migrationBuilder.DropColumn(
            name: "KeyId",
            table: "SecretValue");

        migrationBuilder.DropColumn(
            name: "Size",
            table: "SecretValue");
    }
}
