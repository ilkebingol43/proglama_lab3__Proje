using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lab3_proje.Migrations
{
    /// <inheritdoc />
    public partial class BasvuruOcrAlanlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OcrDurumu",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OcrHataMesaji",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OcrIslemTarihi",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OcrMetni",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OcrDurumu",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OcrHataMesaji",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OcrIslemTarihi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OcrMetni",
                table: "StajBasvurulari");
        }
    }
}
