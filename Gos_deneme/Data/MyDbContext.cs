using Gos_deneme.Models;
using Microsoft.EntityFrameworkCore;

namespace Gos_deneme.Data
{
    // Bu class, projedeki C# modelleri ile SQL veritabanı arasında köprü görevi görür.
    // Entity Framework Core'un ana sınıfıdır.
    public class MyDbContext : DbContext
    {
        // Veritabanı bağlantı ayarlarını ve diğer seçenekleri alır.
        public MyDbContext(DbContextOptions<MyDbContext> options) : base(options)
        {
        }

        // Veritabanındaki "Kullaniciler" tablosunu temsil eder.
        public DbSet<Kullaniciler> Kullaniciler { get; set; }
        // Veritabanındaki "Siparisler" tablosunu temsil eder.
        public DbSet<Siparisler> Siparisler { get; set; }
        // Veritabanındaki "Odemeler" tablosunu temsil eder.
        public DbSet<Odemeler> Odemeler { get; set; }
        // Veritabanındaki "Anlasmazliklar" tablosunu temsil eder.
        public DbSet<Anlasmazliklar> Anlasmazliklar { get; set; }

        // Veritabanı modeli oluşturulurken çalışacak olan ve ilişkileri tanımlayan metot.
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // --- Anlasmazliklar Tablosu Ayarları ---
            // AnlasmazlikID alanını birincil anahtar (Primary Key) olarak belirler.
            modelBuilder.Entity<Anlasmazliklar>().HasKey(a => a.AnlasmazlikID);

            // Anlasmazliklar ve Siparisler arasında bir-çok ilişki kurar.
            // Bir Sipariş'in birden çok Anlaşmazlığı olabilir.
            modelBuilder.Entity<Anlasmazliklar>()
                .HasOne(d => d.Siparisler)
                .WithMany(o => o.Anlasmazliklar)
                .HasForeignKey(d => d.SiparisID);

            // --- Odemeler Tablosu Ayarları ---
            // Odemeler ve Siparisler arasında bir-çok ilişki kurar.
            // Bir Sipariş'in birden çok Ödemesi olabilir.
            modelBuilder.Entity<Odemeler>()
                .HasOne(p => p.Siparisler)
                .WithMany(o => o.Odemeler)
                .HasForeignKey(p => p.SiparisID);

            // OdemeTutar alanının veritabanında decimal(18,2) olarak tutulmasını sağlar.
            // Bu, parasal değerler için standart ve hatasız bir yöntemdir.
            modelBuilder.Entity<Odemeler>()
                .Property(p => p.OdemeTutar)
                .HasPrecision(18, 2);

            // --- Siparisler Tablosu Ayarları ---
            // Siparisler ve Müşteri (Kullaniciler) arasında ilişki kurar.
            modelBuilder.Entity<Siparisler>()
                .HasOne(s => s.Musteri) // Bir siparişin bir müşterisi vardır.
                .WithMany()            // Bir müşterinin çok siparişi olabilir.
                .HasForeignKey(s => s.MusteriID); // Yabancı anahtar MusteriID'dir.
                                                  // .OnDelete(DeleteBehavior.Restrict); // Bu satır, ilişkili siparişi olan bir müşteri silinmeye çalışıldığında hata verir. Veri bütünlüğü için önemlidir.

            // Siparisler ve Satıcı (Kullaniciler) arasında ilişki kurar.
            modelBuilder.Entity<Siparisler>()
                .HasOne(s => s.Satici) // Bir siparişin bir satıcısı vardır.
                .WithMany()           // Bir satıcının çok siparişi olabilir.
                .HasForeignKey(s => s.SaticiID); // Yabancı anahtar SaticiID'dir.
                                                 // .OnDelete(DeleteBehavior.Restrict); // Bu satır, ilişkili siparişi olan bir satıcı silinmeye çalışıldığında hata verir.
        }
    }
}