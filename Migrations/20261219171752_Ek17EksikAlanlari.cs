using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lab3_proje.Migrations
{
    /// <inheritdoc />
    public partial class Ek17EksikAlanlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DevamEtmedigiGunSayisi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KurumAdresi",
                table: "StajBasvurulari",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "YurtdisiStajMi",
                table: "StajBasvurulari",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DevamEtmedigiGunSayisi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "KurumAdresi",
                table: "StajBasvurulari");

            migrationBuilder.DropColumn(
                name: "YurtdisiStajMi",
                table: "StajBasvurulari");
        }
    }
}
