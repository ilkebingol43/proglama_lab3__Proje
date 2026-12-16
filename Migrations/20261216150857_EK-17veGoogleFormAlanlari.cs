using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lab3_proje.Migrations
{
    /// <inheritdoc />
    public partial class EK17veGoogleFormAlanlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "GoogleFormGonderildiMi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "GoogleFormGonderimTarihi",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GoogleFormHataMesaji",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GoogleFormUrl",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KurumAdi",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "MuhendisMezuniyetBolumu",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MuhendisSayisi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "OcrSonucJson",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OgretimYili",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Yariyil",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GoogleFormGonderildiMi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "GoogleFormGonderimTarihi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "GoogleFormHataMesaji",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "GoogleFormUrl",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "KurumAdi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "MuhendisMezuniyetBolumu",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "MuhendisSayisi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OcrSonucJson",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OgretimYili",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "Yariyil",
                table: "StajBasvurulari");
        }
    }
}
