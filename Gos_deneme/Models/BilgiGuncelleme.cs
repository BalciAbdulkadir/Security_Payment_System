using System.ComponentModel.DataAnnotations;

namespace Gos_deneme.Models
{
    // Kullanıcının "Bilgilerimi Güncelle" sayfasındaki form için kullanılan model sınıfı (ViewModel).
    // Veritabanı tablosunu değil, sadece formdaki alanları temsil eder.
    public class BilgiGuncelleme
    {
        // Ad alanının zorunlu olduğunu belirtir.
        [Required]
        public string Ad { get; set; }

        // Soyad alanının zorunlu olduğunu belirtir.
        [Required]
        public string? Soyad { get; set; }

        // Email alanının zorunlu ve geçerli bir e-posta formatında olmasını sağlar.
        [Required]
        [EmailAddress]
        public string? Email { get; set; }

        // Formdaki input'un type="password" olmasını sağlar (karakterleri gizler).
        // Bu alan, mevcut şifreyi doğrulamak için kullanılabilir.
        [DataType(DataType.Password)]
        public string? CurrentPassword { get; set; }

        // Kullanıcının girmek istediği yeni şifre.
        [DataType(DataType.Password)]
        public string? NewPassword { get; set; }

        // Yeni şifrenin tekrar girildiği alan.
        [DataType(DataType.Password)]
        // Bu attribute, ConfirmNewPassword alanının NewPassword alanıyla aynı değere sahip
        // olup olmadığını otomatik olarak kontrol eder. Eşleşmezse hata mesajı gösterir.
        [Compare("NewPassword", ErrorMessage = "Girilen yeni şifreler uyuşmuyor.")]
        public string? ConfirmNewPassword { get; set; }
    }
}