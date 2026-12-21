using Microsoft.EntityFrameworkCore;// Entity Framework kütüphanesini çağırır Db context ve dbset yapılarını bu sayede çağırız
using Lab3_proje.Models.Entities; 
using Lab3_proje.Services;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
namespace Lab3_proje.Data  // Bu dosyanın Lab3_proje projesinin Data klasörüne ait olduğunu belirten adres etiketidir.
{
    // public class AppDbContext veriTabanın yönetim merkezi onun  alt sınıfndan kalıtmlanmış alt sınıfını Db context kullanıyoruz
    public class AppDbContext : DbContext 
    {
       
        //constructor metot
        private readonly OcrVeriKoruyucu _ocrKoruyucu;

        public AppDbContext(DbContextOptions<AppDbContext> options, OcrVeriKoruyucu ocrKoruyucu) : base(options)
        {
            _ocrKoruyucu = ocrKoruyucu;
        }

        // Veritabanındaki ayrı tablolar: Admins, Ogrenciler, StajBasvurulari
        public DbSet<Admin> Admins { get; set; }
        public DbSet<Ogrenci> Ogrenciler { get; set; }
        public DbSet<StajBasvuru> StajBasvurulari { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Admin>().ToTable("Admins");
            modelBuilder.Entity<Ogrenci>().ToTable("Ogrenciler");
            modelBuilder.Entity<StajBasvuru>().ToTable("StajBasvurulari");

            var koruyucu = _ocrKoruyucu;
            var ocrDonusumu = new ValueConverter<string?, string?>(
                deger => deger == null ? null : koruyucu.Koru(deger),
                deger => deger == null ? null : koruyucu.Coz(deger));
            modelBuilder.Entity<StajBasvuru>().Property(b => b.OcrMetni).HasConversion(ocrDonusumu);
            modelBuilder.Entity<StajBasvuru>().Property(b => b.OcrSonucJson).HasConversion(ocrDonusumu);

            // Ogrenci ve StajBasvuru arasındaki ilişki (Bir öğrencinin birden çok staj başvurusu olabilir)
            modelBuilder.Entity<StajBasvuru>()
                .HasOne(sb => sb.Ogrenci)
                .WithMany(o => o.StajBasvurulari)
                .HasForeignKey(sb => sb.OgrenciId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
