using System.ComponentModel.DataAnnotations;

namespace Gos_deneme.Models
{
    public class Odemeler
    {
        // Anahtar aynı zamanda Siparisler'e yabancı anahtardır: sipariş başına tek ödeme (bire-bir).
        [Key]
        public int SiparisID { get; set; }
        public DateTime OdemeGun { get; set; }
        public decimal OdemeTutar { get; set; }

        public string? KartNo { get; set; }
        public string? SonKullanmaTarihi { get; set; }
        // Artık yazılmıyor (PCI DSS). Kolon, eski kayıtlar/şema uyumu için duruyor; ileride migration ile kaldırılmalı.
        public string? CVV { get; set; }
        public Siparisler? Siparisler { get; set; }
    }
}
