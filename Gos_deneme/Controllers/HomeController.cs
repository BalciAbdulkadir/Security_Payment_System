using Gos_deneme.Data;
using Gos_deneme.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Linq;

namespace Gos_deneme.Controllers
{
    // Ana sayfa, gizlilik sayfasý ve hata yönetimi gibi genel iþlemleri yönetir.
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly MyDbContext _context;

        // Gerekli servisleri (logger ve veritabaný) dependency injection ile alýr.
        public HomeController(ILogger<HomeController> logger, MyDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        // Projenin ana sayfasýný (Index) döndürür.
        public IActionResult Index()
        {
            return View();
        }

        // Gizlilik politikasý sayfasýný (Privacy) döndürür.
        public IActionResult Privacy()
        {
            return View();
        }

        // Hata durumlarýnda gösterilecek olan sayfayý yönetir.
        // Cache'leme yapmaz, her seferinde yeniden yüklenir.
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            // Hata detaylarýný içeren bir model oluþturur ve View'e gönderir.
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        // ---- Kullanýcý Bilgi Güncelleme Ýþlemleri ----

        // Kullanýcýnýn kendi bilgilerini güncelleyeceði formu açar.
        [HttpGet]
        public IActionResult BilgiGuncelleme()
        {
            // Oturum (session) üzerinden giriþ yapmýþ kullanýcýnýn ID'sini alýr.
            var kullaniciID = HttpContext.Session.GetString("KullaniciID");
            if (string.IsNullOrEmpty(kullaniciID))
            {
                // Eðer kullanýcý ID'si yoksa (giriþ yapýlmamýþsa), giriþ sayfasýna yönlendirir.
                return RedirectToAction("GirisYap", "Auth");
            }

            // Veritabanýndan ilgili kullanýcýyý bulur.
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID.ToString() == kullaniciID);
            if (kullanici == null)
            {
                // Kullanýcý bulunamazsa "Not Found" hatasý döndürür.
                return NotFound();
            }

            // Mevcut kullanýcý bilgilerini, formda gösterilecek olan modele aktarýr.
            var model = new BilgiGuncelleme
            {
                Ad = kullanici.Ad,
                Soyad = kullanici.Soyad,
                Email = kullanici.Email
            };

            return View(model);
        }

        // Kullanýcýnýn form üzerinden gönderdiði yeni bilgileri kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken] // CSRF ataklarýna karþý koruma saðlar.
        public IActionResult BilgiGuncelleme(BilgiGuncelleme model)
        {
            // Oturum kontrolü tekrar yapýlýr.
            var kullaniciID = HttpContext.Session.GetString("KullaniciID");
            if (string.IsNullOrEmpty(kullaniciID))
            {
                return RedirectToAction("GirisYap", "Auth");
            }

            // Güncellenecek olan kullanýcýyý veritabanýndan bulur.
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID.ToString() == kullaniciID);
            if (kullanici == null)
            {
                return NotFound();
            }

            // Modelden gelen yeni bilgilerle mevcut kullanýcýnýn bilgilerini günceller.
            kullanici.Ad = model.Ad;
            kullanici.Soyad = model.Soyad;
            kullanici.Email = model.Email;

            // Eðer "Yeni Þifre" alaný doluysa, þifre de güncellenir.
            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                // Yeni bir þifre hash'leme aracý oluþturulur.
                var passwordHasher = new PasswordHasher<Kullaniciler>();
                // Yeni þifre hash'lenerek kullanýcýnýn þifre alanýna atanýr.
                kullanici.Password = passwordHasher.HashPassword(kullanici, model.NewPassword);
            }

            // Yapýlan tüm deðiþiklikleri veritabanýna kaydeder.
            _context.SaveChanges();

            // Kullanýcýya iþlemin baþarýlý olduðuna dair bir mesaj gönderir.
            ViewBag.Mesaj = "Bilgileriniz baþarýyla güncellendi.";

            // Güncellenmiþ bilgileri formda tekrar göstermek için modeli View'e geri gönderir.
            return View(model);
        }
    }
}