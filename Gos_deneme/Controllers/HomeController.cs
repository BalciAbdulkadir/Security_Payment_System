using Gos_deneme.Data;
using Gos_deneme.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Linq;

namespace Gos_deneme.Controllers
{
    // Ana sayfa, gizlilik sayfası ve hata yönetimi gibi genel işlemleri yönetir.
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly MyDbContext _context;

        // Gerekli servisleri (logger ve veritabanı) dependency injection ile alır.
        public HomeController(ILogger<HomeController> logger, MyDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        // Projenin ana sayfasını (Index) döndürür.
        public IActionResult Index()
        {
            return View();
        }

        // Gizlilik politikası sayfasını (Privacy) döndürür.
        public IActionResult Privacy()
        {
            return View();
        }

        // Hata durumlarında gösterilecek olan sayfayı yönetir.
        // Cache'leme yapmaz, her seferinde yeniden yüklenir.
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            // Hata detaylarını içeren bir model oluşturur ve View'e gönderir.
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        // ---- Kullanıcı Bilgi Güncelleme İşlemleri ----

        // Kullanıcının kendi bilgilerini güncelleyeceği formu açar.
        [HttpGet]
        public IActionResult BilgiGuncelleme()
        {
            // Oturum (session) üzerinden giriş yapmış kullanıcının ID'sini alır.
            var kullaniciID = HttpContext.Session.GetString("KullaniciID");
            if (string.IsNullOrEmpty(kullaniciID))
            {
                // Eğer kullanıcı ID'si yoksa (giriş yapılmamışsa), giriş sayfasına yönlendirir.
                return RedirectToAction("GirisYap", "Auth");
            }

            // Veritabanından ilgili kullanıcıyı bulur.
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID.ToString() == kullaniciID);
            if (kullanici == null)
            {
                // Kullanıcı bulunamazsa "Not Found" hatası döndürür.
                return NotFound();
            }

            // Mevcut kullanıcı bilgilerini, formda gösterilecek olan modele aktarır.
            var model = new BilgiGuncelleme
            {
                Ad = kullanici.Ad,
                Soyad = kullanici.Soyad,
                Email = kullanici.Email
            };

            return View(model);
        }

        // Kullanıcının form üzerinden gönderdiği yeni bilgileri kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken] // CSRF ataklarına karşı koruma sağlar.
        [EnableRateLimiting(HizSiniri.Hassas)]
        public IActionResult BilgiGuncelleme(BilgiGuncelleme model)
        {
            // Oturum kontrolü tekrar yapılır.
            var kullaniciID = HttpContext.Session.GetString("KullaniciID");
            if (string.IsNullOrEmpty(kullaniciID))
            {
                return RedirectToAction("GirisYap", "Auth");
            }

            // Güncellenecek olan kullanıcıyı veritabanından bulur.
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID.ToString() == kullaniciID);
            if (kullanici == null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Hesap bilgisi değiştirmek için mevcut şifre zorunludur. Böylece açık unutulmuş
            // bir oturumdan e-posta/şifre değiştirilip hesap ele geçirilemez.
            var hasher = new PasswordHasher<Kullaniciler>();
            if (string.IsNullOrEmpty(model.CurrentPassword)
                || hasher.VerifyHashedPassword(kullanici, kullanici.Password!, model.CurrentPassword) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), "Mevcut şifreniz hatalı.");
                return View(model);
            }

            // E-posta giriş ve şifre sıfırlamada kimlik olarak kullanıldığı için tekil olmalıdır.
            if (!string.Equals(kullanici.Email, model.Email, StringComparison.OrdinalIgnoreCase)
                && _context.Kullaniciler.Any(k => k.Email == model.Email && k.KullaniciID != kullanici.KullaniciID))
            {
                ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi kullanılamaz.");
                return View(model);
            }

            if (!string.IsNullOrWhiteSpace(model.NewPassword) && model.NewPassword.Length < 6)
            {
                ModelState.AddModelError(nameof(model.NewPassword), "Yeni şifre en az 6 karakter olmalıdır.");
                return View(model);
            }

            // Modelden gelen yeni bilgilerle mevcut kullanıcının bilgilerini günceller.
            kullanici.Ad = model.Ad;
            kullanici.Soyad = model.Soyad;
            kullanici.Email = model.Email;

            // Eğer "Yeni Şifre" alanı doluysa, şifre de güncellenir.
            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                kullanici.Password = hasher.HashPassword(kullanici, model.NewPassword);
            }

            // Yapılan tüm değişiklikleri veritabanına kaydeder.
            _context.SaveChanges();

            // Kullanıcıya işlemin başarılı olduğuna dair bir mesaj gönderir.
            ViewBag.Mesaj = "Bilgileriniz başarıyla güncellendi.";

            // Güncellenmiş bilgileri formda tekrar göstermek için modeli View'e geri gönderir.
            return View(model);
        }
    }
}