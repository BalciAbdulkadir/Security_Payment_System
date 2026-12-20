using Gos_deneme.Data;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Gos_deneme.Controllers
{
    
    //Kullanıcı kimlik doğrulama işlemlerini (Giriş, Kayıt Ol, Çıkış, Şifre Sıfırlama) yönetir.
   
    public class AuthController : Controller
    {
        private readonly MyDbContext _context;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
        private readonly EmailService _emailService;

        // Kayıt formundan seçilebilecek roller. "Admin" bilerek bu listede yok.
        private static readonly string[] KayitIcinIzinliRoller = { "Musteri", "Satici" };

        // Şifre sıfırlama kodunun geçerlilik süresi ve izin verilen deneme sayısı.
        private static readonly TimeSpan SifirlamaKoduOmru = TimeSpan.FromMinutes(10);
        private const int SifirlamaMaksDeneme = 5;

        private const string SessionSifirlamaKodu = "SifreSifirlamaKodu";
        private const string SessionSifirlamaEmail = "SifreSifirlamaEmail";
        private const string SessionSifirlamaSonGecerlilik = "SifreSifirlamaSonGecerlilik";
        private const string SessionSifirlamaDeneme = "SifreSifirlamaDeneme";
        private const string SessionSifirlamaDogrulandi = "SifreSifirlamaDogrulandi";

        // Gerekli servisleri (veritabanı, şifreleme, e-posta) dependency injection ile alır.
        public AuthController(MyDbContext context, IPasswordHasher<ApplicationUser> passwordHasher, EmailService emailService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _emailService = emailService;
        }

        // Kullanıcı giriş sayfasını görüntüler.
        [HttpGet]
        public IActionResult GirisYap() => View();

        // Kullanıcının giriş bilgilerini doğrular ve oturum başlatır.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting(HizSiniri.Hassas)]
        public async Task<IActionResult> GirisYap(string email, string sifre, string? returnUrl = null)
        {
            // Veritabanında e-posta adresine göre kullanıcıyı bulur.
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.Email == email);

            // Kullanıcı yoksa da bir hash doğrulaması yapılır. Böylece "e-posta kayıtlı mı?"
            // sorusu ne mesajdan ne de cevap süresinden anlaşılabilir.
            var sonuc = _passwordHasher.VerifyHashedPassword(
                new ApplicationUser(), kullanici?.Password ?? SahteHash, sifre ?? string.Empty);

            if (kullanici == null || sonuc == PasswordVerificationResult.Failed)
            {
                ViewBag.Mesaj = "E-posta veya şifre hatalı.";
                return View();
            }

            // Hash eski bir formattaysa, kullanıcı giriş yaptığı anda güncel formata yükseltilir.
            if (sonuc == PasswordVerificationResult.SuccessRehashNeeded)
            {
                kullanici.Password = _passwordHasher.HashPassword(new ApplicationUser(), sifre!);
                _context.SaveChanges();
            }

            // Girişten önce oturumda kalan her şey (yarım kalmış sıfırlama vb.) temizlenir.
            HttpContext.Session.Clear();

            // Kimlik çerezi her girişte sıfırdan üretilir (session fixation'a karşı).
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, kullanici.KullaniciID!.Value.ToString()),
                new(ClaimTypes.Name, kullanici.Email ?? string.Empty),
                new(ClaimTypes.Role, kullanici.Rol ?? string.Empty),
            };
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));

            // Giriş sayfasına bir panelden yönlendirildiyse oraya geri dönülür.
            // Sadece site içi adreslere izin verilir (open redirect'e karşı).
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            // Kullanıcının rolüne göre ilgili panele yönlendirir.
            return kullanici.Rol switch
            {
                "Admin" => RedirectToAction("Index", "Admin"),
                "Satici" => RedirectToAction("Index", "Satici"),
                "Musteri" => RedirectToAction("Index", "Musteri"),
                _ => RedirectToAction("GirisYap") // Tanımsız bir rol varsa giriş sayfasına geri döner.
            };
        }

        // Var olmayan kullanıcılar için zamanlama eşitlemede kullanılan sabit hash (gerçek bir şifreye ait değil).
        private static readonly string SahteHash =
            new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), Guid.NewGuid().ToString());

        // Yeni kullanıcı kayıt sayfasını görüntüler.
        public IActionResult KayitOl() => View();

        //Yeni kullanıcı bilgilerini alır ve veritabanına kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken] // CSRF ataklarına karşı koruma sağlar.
        [EnableRateLimiting(HizSiniri.Hassas)]
        public IActionResult KayitOl(
            // Sadece formda gerçekten bulunan alanlar bağlanır. Bakiye, KullaniciID, MusteriID,
            // SaticiID gibi alanlar istekle gönderilse bile modele yazılmaz (mass assignment koruması).
            [Bind("KullaniciAdi,Email,Password,Ad,Soyad,Rol")] Kullaniciler model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Hata = "Formda eksik veya hatalı alanlar var.";
                return View(model);
            }

            // Rol, formdan gelse bile sunucu tarafında beyaz listeyle doğrulanır.
            // Böylece kayıt formu üzerinden "Admin" rolü alınamaz.
            if (string.IsNullOrEmpty(model.Rol) || !KayitIcinIzinliRoller.Contains(model.Rol))
            {
                ViewBag.Hata = "Geçersiz rol seçimi.";
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.Email) || _context.Kullaniciler.Any(k => k.Email == model.Email))
            {
                ViewBag.Hata = "Bu e-posta adresi kullanılamaz.";
                return View(model);
            }

            // Bakiye her yeni hesapta sıfırdan başlar.
            model.KullaniciID = null;
            model.Bakiye = 0;
            model.MusteriID = null;
            model.SaticiID = null;

            try
            {
                // Şifreyi veritabanına kaydetmeden önce güvenli bir şekilde hash'ler.
                var hashedPassword = _passwordHasher.HashPassword(new ApplicationUser(), model.Password);
                model.Password = hashedPassword;

                // Yeni kullanıcıyı veritabanına ekler ve değişiklikleri kaydeder.
                _context.Kullaniciler.Add(model);
                _context.SaveChanges();

                // KullaniciID ancak kayıttan sonra oluştuğu için rol ID'si burada atanır.
                if (model.Rol == "Satici")
                    model.SaticiID = model.KullaniciID;
                else
                    model.MusteriID = model.KullaniciID;
                _context.SaveChanges();

                TempData["SuccessMessage"] = "Kayıt işlemi başarılı. Lütfen giriş yapın.";
                return RedirectToAction("GirisYap");
            }
            catch (Exception)
            {
                // Veritabanı kaydı sırasında bir hata olursa kullanıcıyı bilgilendirir.
                // İç hata mesajı kullanıcıya gösterilmez (bilgi sızdırmasın).
                ViewBag.Hata = "Kayıt sırasında bir hata oluştu.";
                return View(model);
            }
        }

        // Kullanıcının oturumunu sonlandırır ve giriş sayfasına yönlendirir.
        // POST + CSRF token: başka bir sitedeki <img src="/Auth/CikisYap"> kullanıcıyı çıkış yaptıramaz.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CikisYap()
        {
            HttpContext.Session.Clear();
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("GirisYap");
        }

        //"Şifremi Unuttum" sürecinin ilk adımını (e-posta girme) görüntüler.
        [HttpGet]
        public IActionResult SifremiUnuttum() => View();

        // Girilen e-posta adresine bir şifre sıfırlama kodu gönderir.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting(HizSiniri.Hassas)]
        public async Task<IActionResult> SifremiUnuttum(string email)
        {
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.Email == email);

            // Önceki yarım kalmış sıfırlama denemesine ait her şey temizlenir.
            SifirlamaOturumunuTemizle();

            // E-posta kayıtlı olsun olmasın kullanıcı aynı cevabı ve aynı akışı görür;
            // böylece bu sayfa "hangi e-postalar kayıtlı?" sorusuna cevap vermez.
            // Kayıtlı değilse, eşleşmeyen bir kod ve boş e-posta yazılır: kod tutsa bile
            // YeniSifre adımında güncellenecek kullanıcı bulunmaz.
            if (kullanici == null)
            {
                HttpContext.Session.SetString(SessionSifirlamaKodu, Guid.NewGuid().ToString("N"));
                HttpContext.Session.SetString(SessionSifirlamaEmail, string.Empty);
                HttpContext.Session.SetString(SessionSifirlamaSonGecerlilik,
                    DateTime.UtcNow.Add(SifirlamaKoduOmru).Ticks.ToString());
                HttpContext.Session.SetInt32(SessionSifirlamaDeneme, 0);
                TempData["SuccessMessage"] = "E-posta adresi kayıtlıysa doğrulama kodu gönderildi.";
                return RedirectToAction("KoduDogrula");
            }

            {

                // 6 haneli kod, tahmin edilebilir System.Random yerine kriptografik üreteçle oluşturulur.
                var dogrulamaKodu = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

                HttpContext.Session.SetString(SessionSifirlamaKodu, dogrulamaKodu);
                HttpContext.Session.SetString(SessionSifirlamaEmail, kullanici.Email!);
                HttpContext.Session.SetString(SessionSifirlamaSonGecerlilik,
                    DateTime.UtcNow.Add(SifirlamaKoduOmru).Ticks.ToString());
                HttpContext.Session.SetInt32(SessionSifirlamaDeneme, 0);

                await _emailService.SifreSifirlamaMailiGonder(kullanici.Email!, dogrulamaKodu);

                TempData["SuccessMessage"] = "E-posta adresi kayıtlıysa doğrulama kodu gönderildi.";
                return RedirectToAction("KoduDogrula");
            }
        }

        // E-posta ile gönderilen doğrulama kodunun girileceği sayfayı görüntüler.
        [HttpGet]
        public IActionResult KoduDogrula() => View();

        // Kullanıcının girdiği kod ile session'daki kodu karşılaştırır.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting(HizSiniri.Hassas)]
        public IActionResult KoduDogrula(string kod)
        {
            var sessionKodu = HttpContext.Session.GetString(SessionSifirlamaKodu);
            var sonGecerlilik = HttpContext.Session.GetString(SessionSifirlamaSonGecerlilik);
            var deneme = HttpContext.Session.GetInt32(SessionSifirlamaDeneme) ?? 0;

            // Aktif bir sıfırlama yoksa, süresi dolduysa veya deneme hakkı bittiyse süreç baştan başlar.
            if (string.IsNullOrEmpty(sessionKodu)
                || !long.TryParse(sonGecerlilik, out var ticks)
                || DateTime.UtcNow.Ticks > ticks
                || deneme >= SifirlamaMaksDeneme)
            {
                SifirlamaOturumunuTemizle();
                TempData["ErrorMessage"] = "Doğrulama kodunun süresi doldu veya deneme hakkınız bitti. Lütfen tekrar kod isteyin.";
                return RedirectToAction("SifremiUnuttum");
            }

            if (!string.IsNullOrEmpty(kod) && SabitZamanliEsit(kod.Trim(), sessionKodu))
            {
                // Kod tek kullanımlıktır: silinir ve yalnızca "doğrulandı" işareti bırakılır.
                // YeniSifre adımı bu işaret olmadan çalışmaz.
                HttpContext.Session.Remove(SessionSifirlamaKodu);
                HttpContext.Session.SetString(SessionSifirlamaDogrulandi, "1");
                return RedirectToAction("YeniSifre");
            }

            HttpContext.Session.SetInt32(SessionSifirlamaDeneme, deneme + 1);
            ViewBag.Hata = "Girdiğiniz doğrulama kodu yanlış.";
            return View();
        }

        // Yeni şifrenin oluşturulacağı sayfayı görüntüler.
        [HttpGet]
        public IActionResult YeniSifre()
        {
            if (!SifirlamaDogrulandiMi())
                return RedirectToAction("SifremiUnuttum");

            return View();
        }

        // Kullanıcının girdiği yeni şifreyi kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting(HizSiniri.Hassas)]
        public IActionResult YeniSifre(string yeniSifre)
        {
            // Kod doğrulama adımı geçilmeden bu adıma doğrudan istek atılırsa reddedilir.
            if (!SifirlamaDogrulandiMi())
                return RedirectToAction("SifremiUnuttum");

            if (string.IsNullOrEmpty(yeniSifre) || yeniSifre.Length < 6)
            {
                ViewBag.Hata = "Yeni şifre en az 6 karakter olmalıdır.";
                return View();
            }

            string? email = HttpContext.Session.GetString(SessionSifirlamaEmail);
            var kullanici = string.IsNullOrEmpty(email)
                ? null
                : _context.Kullaniciler.FirstOrDefault(k => k.Email == email);

            if (kullanici != null)
            {
                var hasher = new PasswordHasher<Kullaniciler>();
                kullanici.Password = hasher.HashPassword(kullanici, yeniSifre);
                _context.SaveChanges();

                SifirlamaOturumunuTemizle();

                TempData["SuccessMessage"] = "Şifreniz başarıyla güncellendi.";
                return RedirectToAction("GirisYap", "Auth");
            }

            SifirlamaOturumunuTemizle();
            ViewBag.Hata = "İşlem sırasında bir hata oluştu. Lütfen tekrar deneyin.";
            return View();
        }

        private bool SifirlamaDogrulandiMi()
        {
            if (HttpContext.Session.GetString(SessionSifirlamaDogrulandi) != "1")
                return false;

            var sonGecerlilik = HttpContext.Session.GetString(SessionSifirlamaSonGecerlilik);
            return long.TryParse(sonGecerlilik, out var ticks) && DateTime.UtcNow.Ticks <= ticks;
        }

        private void SifirlamaOturumunuTemizle()
        {
            HttpContext.Session.Remove(SessionSifirlamaKodu);
            HttpContext.Session.Remove(SessionSifirlamaEmail);
            HttpContext.Session.Remove(SessionSifirlamaSonGecerlilik);
            HttpContext.Session.Remove(SessionSifirlamaDeneme);
            HttpContext.Session.Remove(SessionSifirlamaDogrulandi);
        }

        private static bool SabitZamanliEsit(string a, string b) =>
            CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(a),
                System.Text.Encoding.UTF8.GetBytes(b));
    }
}