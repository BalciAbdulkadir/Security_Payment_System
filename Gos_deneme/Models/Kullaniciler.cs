using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace Gos_deneme.Models
{
    public class Kullaniciler
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int? KullaniciID { get; set; }
        public string? KullaniciAdi { get; set; }
        public string? Email { get; set; }

        [Required]
        [MinLength(6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
        public string? Password { get; set; }
        public string? Rol { get; set; }
        public int ? MusteriID { get; set; } // Eğer müşteri ise, siparişleri bulmak için kullanılacak
        public int ? SaticiID { get; set; } // Eğer satıcı ise, siparişleri bulmak için kullanılacak

        public string? Ad { get; set; }
        public string? Soyad { get; set; }

        public decimal? Bakiye { get; set; } 
    }
}
