using Microsoft.EntityFrameworkCore;// Entity Framework kütüphanesini çağırır Db context ve dbset yapılarını bu sayede çağırız
using Lab3_proje.Models.Entities; 
namespace Lab3_proje.Data  // Bu dosyanın Lab3_proje projesinin Data klasörüne ait olduğunu belirten adres etiketidir.
{
    // public class AppDbContext veriTabanın yönetim merkezi onun  alt sınıfndan kalıtmlanmış alt sınıfını Db context kullanıyoruz
    public class AppDbContext : DbContext 
    {
       
        //constructor metot
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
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

            // Ogrenci ve StajBasvuru arasındaki ilişki (Bir öğrencinin birden çok staj başvurusu olabilir)
            modelBuilder.Entity<StajBasvuru>()
                .HasOne(sb => sb.Ogrenci)
                .WithMany(o => o.StajBasvurulari)
                .HasForeignKey(sb => sb.OgrenciId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}