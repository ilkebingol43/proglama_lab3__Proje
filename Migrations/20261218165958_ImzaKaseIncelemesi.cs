using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lab3_proje.Migrations
{
    /// <inheritdoc />
    public partial class ImzaKaseIncelemesi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DanismanImzasiVarMi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsverenImzasiVarMi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsyeriKasesiVarMi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "OgrenciImzasiVarMi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OnayIncelemeTarihi",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DanismanImzasiVarMi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "IsverenImzasiVarMi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "IsyeriKasesiVarMi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OgrenciImzasiVarMi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "OnayIncelemeTarihi",
                table: "StajBasvurulari");
        }
    }
}
