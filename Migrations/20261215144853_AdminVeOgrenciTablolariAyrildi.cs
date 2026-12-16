using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lab3_proje.Migrations
{
    /// <inheritdoc />
    public partial class AdminVeOgrenciTablolariAyrildi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Admins",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    KilitlendiMi = table.Column<bool>(type: "INTEGER", nullable: false),
                    LockoutEndTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Role = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Admins", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ogrenciler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DogumTarihi = table.Column<DateTime>(type: "TEXT", nullable: false),
                    TelefonNumarası = table.Column<string>(type: "TEXT", nullable: false),
                    OkuduguBolum = table.Column<string>(type: "TEXT", nullable: false),
                    TCKimlik = table.Column<string>(type: "TEXT", maxLength: 11, nullable: false),
                    BelgeTeslimYili = table.Column<string>(type: "TEXT", nullable: false),
                    IkametgahAdresi = table.Column<string>(type: "TEXT", nullable: false),
                    SaglikYardimStatüsü = table.Column<string>(type: "TEXT", nullable: false),
                    Uyruk = table.Column<string>(type: "TEXT", nullable: false),
                    OgrenciNo = table.Column<string>(type: "TEXT", nullable: false),
                    OncekiStajGünSayisi = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    KilitlendiMi = table.Column<bool>(type: "INTEGER", nullable: false),
                    LockoutEndTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Role = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ogrenciler", x => x.Id);
                });

            // Mevcut Admin kayıtlarını Users tablosundan Admins tablosuna aktar
            migrationBuilder.Sql(@"
                INSERT INTO Admins (Id, Name, UserName, PasswordHash, Email, FailedLoginAttempts, KilitlendiMi, LockoutEndTime, Role, CreatedAt)
                SELECT Id, Name, UserName, PasswordHash, Email, FailedLoginAttempts, KilitlendiMi, LockoutEndTime, Role, CreatedAt
                FROM Users
                WHERE Role = 'ROLE_ADMIN' AND Discriminator = 'User';
            ");

            // Mevcut Öğrenci + OgrenciDetay kayıtlarını birleştirerek Ogrenciler tablosuna aktar
            migrationBuilder.Sql(@"
                INSERT INTO Ogrenciler (
                    Id, Name, UserName, PasswordHash, Email, FailedLoginAttempts, KilitlendiMi, LockoutEndTime, Role, CreatedAt,
                    DogumTarihi, TelefonNumarası, OkuduguBolum, TCKimlik, BelgeTeslimYili, IkametgahAdresi, SaglikYardimStatüsü, Uyruk, OgrenciNo, OncekiStajGünSayisi
                )
                SELECT
                    u.Id, u.Name, u.UserName, u.PasswordHash, u.Email, u.FailedLoginAttempts, u.KilitlendiMi, u.LockoutEndTime, u.Role, u.CreatedAt,
                    COALESCE(d.DogumTarihi, '0001-01-01 00:00:00'),
                    COALESCE(d.TelefonNumarası, ''),
                    COALESCE(d.OkuduguBolum, ''),
                    COALESCE(d.TCKimlik, ''),
                    COALESCE(d.BelgeTeslimYili, '2025-2026'),
                    COALESCE(d.IkametgahAdresi, ''),
                    COALESCE(d.SaglikYardimStatüsü, ''),
                    COALESCE(d.Uyruk, 'TC'),
                    COALESCE(NULLIF(d.OgrenciNo, ''), u.UserName),
                    COALESCE(d.OncekiStajGünSayisi, 0)
                FROM Users u
                LEFT JOIN Users d ON d.UserId = u.Id AND d.Discriminator = 'OgrenciDetay'
                WHERE u.Role = 'ROLE_STUDENT' AND u.Discriminator = 'User';
            ");

            // Ogrenciler tablosunda karşılığı olmayan yetim başvuruları temizle
            migrationBuilder.Sql(@"
                DELETE FROM StajBasvurulari
                WHERE UserId NOT IN (SELECT Id FROM Ogrenciler);
            ");

            migrationBuilder.DropForeignKey(
                name: "FK_StajBasvurulari_Users_UserId",
                table: "StajBasvurulari");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "StajBasvurulari",
                newName: "OgrenciId");

            migrationBuilder.RenameIndex(
                name: "IX_StajBasvurulari_UserId",
                table: "StajBasvurulari",
                newName: "IX_StajBasvurulari_OgrenciId");

            migrationBuilder.AddForeignKey(
                name: "FK_StajBasvurulari_Ogrenciler_OgrenciId",
                table: "StajBasvurulari",
                column: "OgrenciId",
                principalTable: "Ogrenciler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StajBasvurulari_Ogrenciler_OgrenciId",
                table: "StajBasvurulari");

            migrationBuilder.DropTable(
                name: "Admins");

            migrationBuilder.DropTable(
                name: "Ogrenciler");

            migrationBuilder.RenameColumn(
                name: "OgrenciId",
                table: "StajBasvurulari",
                newName: "UserId");

            migrationBuilder.RenameIndex(
                name: "IX_StajBasvurulari_OgrenciId",
                table: "StajBasvurulari",
                newName: "IX_StajBasvurulari_UserId");

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Discriminator = table.Column<string>(type: "TEXT", maxLength: 13, nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: false),
                    FailedLoginAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    KilitlendiMi = table.Column<bool>(type: "INTEGER", nullable: false),
                    LockoutEndTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    Role = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: true),
                    BelgeTeslimYili = table.Column<string>(type: "TEXT", nullable: true),
                    DogumTarihi = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IkametgahAdresi = table.Column<string>(type: "TEXT", nullable: true),
                    OgrenciNo = table.Column<string>(type: "TEXT", nullable: true),
                    OkuduguBolum = table.Column<string>(type: "TEXT", nullable: true),
                    OncekiStajGünSayisi = table.Column<int>(type: "INTEGER", nullable: true),
                    SaglikYardimStatüsü = table.Column<string>(type: "TEXT", nullable: true),
                    TCKimlik = table.Column<string>(type: "TEXT", maxLength: 11, nullable: true),
                    TelefonNumarası = table.Column<string>(type: "TEXT", nullable: true),
                    Uyruk = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserId",
                table: "Users",
                column: "UserId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StajBasvurulari_Users_UserId",
                table: "StajBasvurulari",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
