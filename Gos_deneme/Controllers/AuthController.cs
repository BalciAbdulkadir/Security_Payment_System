using Gos_deneme.Data;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Gos_deneme.Controllers
{
    
    //Kullanıcı kimlik doğrulama işlemlerini (Giriş, Kayıt Ol, Çıkış, Şifre Sıfırlama) yönetir.
   
    public class AuthController : Controller
    {
        private readonly MyDbContext _context;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
        private readonly EmailService _emailService;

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
        public IActionResult GirisYap(string email, string sifre)
        {
            // Veritabanında e-posta adresine göre kullanıcıyı bulur.
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.Email == email);

            if (kullanici == null)
            {
                ViewBag.Mesaj = "Bu e-posta adresine kayıtlı bir kullanıcı bulunamadı.";
                return View();
            }

            // Arayüzün istediği şekilde boş bir ApplicationUser nesnesi oluşturulur.
            var userObj = new ApplicationUser();
            // Kullanıcının girdiği şifre ile veritabanındaki hash'lenmiş şifre karşılaştırılır.
            var sonuc = _passwordHasher.VerifyHashedPassword(userObj, kullanici.Password, sifre);

            if (sonuc == PasswordVerificationResult.Success)
            {
                // Şifre doğruysa, oturum (session) bilgilerini ayarlar.
                HttpContext.Session.SetString("Rol", kullanici.Rol);
                HttpContext.Session.SetString("KullaniciID", kullanici.KullaniciID.ToString());

                // Kullanıcı bir satıcı ise, SaticiID'sini de oturuma ekler.
                if (kullanici.Rol == "Satici")
                {
                    HttpContext.Session.SetString("SaticiID", kullanici.KullaniciID.ToString());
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
            else
            {
                ViewBag.Mesaj = "Girdiğiniz şifre hatalı.";
                return View();
            }
        }

        // Yeni kullanıcı kayıt sayfasını görüntüler.
        public IActionResult KayitOl() => View();

        //Yeni kullanıcı bilgilerini alır ve veritabanına kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken] // CSRF ataklarına karşı koruma sağlar.
        public IActionResult KayitOl(Kullaniciler model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Hata = "Formda eksik veya hatalı alanlar var.";
                return View(model);
            }

            // Kullanıcı rolüne göre ilgili ID alanını ayarlar.
            // Not: KullaniciID, veritabanı tarafından oluşturulduğu için bu atama
            // kayıt işlemi sonrasında ayrıca yapılmalıdır.
            if (model.Rol == "Satici")
            {
                model.SaticiID = model.KullaniciID;
            }
            else if (model.Rol == "Musteri")
            {
                model.MusteriID = model.KullaniciID;
            }

            try
            {
                // Şifreyi veritabanına kaydetmeden önce güvenli bir şekilde hash'ler.
                var hashedPassword = _passwordHasher.HashPassword(new ApplicationUser(), model.Password);
                model.Password = hashedPassword;

                // Yeni kullanıcıyı veritabanına ekler ve değişiklikleri kaydeder.
                _context.Kullaniciler.Add(model);
                _context.SaveChanges();

                TempData["SuccessMessage"] = "Kayıt işlemi başarılı. Lütfen giriş yapın.";
                return RedirectToAction("GirisYap");
            }
            catch (Exception ex)
            {
                // Veritabanı kaydı sırasında bir hata olursa kullanıcıyı bilgilendirir.
                ViewBag.Hata = "Kayıt sırasında bir hata oluştu: " + ex.Message;
                return View(model);
            }
        }

        // Kullanıcının oturumunu sonlandırır ve giriş sayfasına yönlendirir.
        public IActionResult CikisYap()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("GirisYap");
        }

        //"Şifremi Unuttum" sürecinin ilk adımını (e-posta girme) görüntüler.
        [HttpGet]
        public IActionResult SifremiUnuttum() => View();

        // Girilen e-posta adresine bir şifre sıfırlama kodu gönderir.
        [HttpPost]
        public async Task<IActionResult> SifremiUnuttum(string email)
        {
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.Email == email);
            if (kullanici != null)
            {
                // 6 haneli rastgele bir doğrulama kodu oluşturur.
                var dogrulamaKodu = new Random().Next(100000, 999999).ToString();

                // Kodu ve e-postayı bir sonraki adımda kullanmak üzere session'a kaydeder.
                HttpContext.Session.SetString("SifreSifirlamaKodu", dogrulamaKodu);
                HttpContext.Session.SetString("SifreSifirlamaEmail", email);

                // E-posta servisi aracılığıyla doğrulama kodunu kullanıcıya gönderir.
                await _emailService.SifreSifirlamaMailiGonder(email, dogrulamaKodu);

                TempData["SuccessMessage"] = "Doğrulama kodu e-posta adresinize gönderildi.";
                return RedirectToAction("KoduDogrula");
            }
            else
            {
                ViewBag.Hata = "Bu e-posta adresine ait kullanıcı bulunamadı.";
                return View();
            }
        }

        // E-posta ile gönderilen doğrulama kodunun girileceği sayfayı görüntüler.
        [HttpGet]
        public IActionResult KoduDogrula() => View();

        // Kullanıcının girdiği kod ile session'daki kodu karşılaştırır.
        [HttpPost]
        public IActionResult KoduDogrula(string kod)
        {
            var sessionKodu = HttpContext.Session.GetString("SifreSifirlamaKodu");

            if (kod == sessionKodu)
            {
                // Kod doğruysa yeni şifre oluşturma sayfasına yönlendirir.
                return RedirectToAction("YeniSifre");
            }
            else
            {
                ViewBag.Hata = "Girdiğiniz doğrulama kodu yanlış.";
                return View();
            }
        }

        // Yeni şifrenin oluşturulacağı sayfayı görüntüler.
        [HttpGet]
        public IActionResult YeniSifre() => View();

        // Kullanıcının girdiği yeni şifreyi kaydeder.
        [HttpPost]
        public IActionResult YeniSifre(string yeniSifre)
        {
            if (string.IsNullOrEmpty(yeniSifre))
            {
                ViewBag.Hata = "Yeni şifre boş olamaz.";
                return View();
            }

            // Session'dan ilgili kullanıcının e-postasını alır.
            string email = HttpContext.Session.GetString("SifreSifirlamaEmail");
            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.Email == email);

            if (kullanici != null)
            {
                // Yeni şifreyi hash'leyerek veritabanında günceller.
                var hasher = new PasswordHasher<Kullaniciler>();
                kullanici.Password = hasher.HashPassword(kullanici, yeniSifre);
                _context.SaveChanges();

                TempData["SuccessMessage"] = "Şifreniz başarıyla güncellendi.";
                return RedirectToAction("GirisYap", "Auth");
            }

            ViewBag.Hata = "İşlem sırasında bir hata oluştu. Lütfen tekrar deneyin.";
            return View();
        }
    }
}