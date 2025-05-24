using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics.CodeAnalysis;
using Gos_deneme.Models;
using Gos_deneme.Data;

namespace Gos_deneme.Models
{
    public class BilgiGuncelleme
    {
        [Required]
        public string Ad { get; set; }

        [Required]
        public string? Soyad { get; set; }

        [Required]
        [EmailAddress]
        public string? Email { get; set; }

        [DataType(DataType.Password)]
        public string? CurrentPassword { get; set; }

        [DataType(DataType.Password)]
        public string? NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "Yeni şifreler uyuşmuyor.")]
        public string? ConfirmNewPassword { get; set; }
    }
}
