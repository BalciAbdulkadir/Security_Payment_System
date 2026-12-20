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
            // Finansal kayıtlar: sipariş silinirse anlaşmazlık geçmişi sessizce silinmesin.
            modelBuilder.Entity<Anlasmazliklar>()
                .HasOne(d => d.Siparisler)
                .WithMany(o => o.Anlasmazliklar)
                .HasForeignKey(d => d.SiparisID)
                .OnDelete(DeleteBehavior.Restrict);

            // --- Odemeler Tablosu Ayarları ---
            // Odemeler ve Siparisler arasında bire-bir ilişki kurar.
            // Odemeler'in anahtarı SiparisID olduğu için bir siparişin en fazla bir ödemesi olabilir
            // (eskiden bire-çok tanımlıydı; bu, anahtarla çelişiyordu).
            // Ödeme kaydı finansal kayıttır: sipariş silinirse ödeme kaydı sessizce silinmesin.
            modelBuilder.Entity<Odemeler>()
                .HasOne(p => p.Siparisler)
                .WithOne(o => o.Odeme)
                .HasForeignKey<Odemeler>(p => p.SiparisID)
                .OnDelete(DeleteBehavior.Restrict);

            // OdemeTutar alanının veritabanında decimal(18,2) olarak tutulmasını sağlar.
            // Bu, parasal değerler için standart ve hatasız bir yöntemdir.
            modelBuilder.Entity<Odemeler>()
                .Property(p => p.OdemeTutar)
                .HasPrecision(18, 2);

            // Para alanlarının hepsi decimal(18,2). (Belirtilmezse EF uyarı verir ve sessizce yuvarlayabilir.)
            modelBuilder.Entity<Siparisler>()
                .Property(s => s.OdemeTutar)
                .HasPrecision(18, 2);
            modelBuilder.Entity<Kullaniciler>()
                .Property(k => k.Bakiye)
                .HasPrecision(18, 2);

            // E-posta giriş ve şifre sıfırlamada kimlik olarak kullanılıyor: tekil olmalı.
            // (SQL Server nvarchar(max) kolona index koyamadığı için uzunluk 256 ile sınırlandı.)
            modelBuilder.Entity<Kullaniciler>()
                .Property(k => k.Email)
                .HasMaxLength(256);
            modelBuilder.Entity<Kullaniciler>()
                .HasIndex(k => k.Email)
                .IsUnique()
                .HasFilter("[Email] IS NOT NULL");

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