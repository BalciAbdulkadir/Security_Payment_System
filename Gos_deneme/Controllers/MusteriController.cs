using Gos_deneme.Data;
using Gos_deneme.Helpers;
using Gos_deneme.Models;
using Gos_deneme.Models.ViewModels;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Gos_deneme.Controllers
{
    // Müşterinin panelinde yapabileceği tüm işlemleri (sipariş yönetimi, ödeme, onay vb.) yönetir.
    public class MusteriController : Controller
    {
        private readonly MyDbContext _context;
        private readonly EmailService _emailService;
        private readonly SifrelemeHelper _sifrelemeHelper;

        // Gerekli servisleri dependency injection ile alır.
        public MusteriController(MyDbContext context, EmailService emailService, SifrelemeHelper sifrelemeHelper)
        {
            _context = context;
            _emailService = emailService;
            _sifrelemeHelper = sifrelemeHelper;
        }

        // Müşterinin ana panelini gösterir, tüm siparişlerini listeler.
        public IActionResult Index()
        {
            // Session'dan giriş yapmış müşterinin ID'sini alır.
            var musteriId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            // Sadece o müşteriye ait olan siparişleri veritabanından çeker.
            var siparisler = _context.Siparisler
                .Where(s => s.MusteriID == musteriId)
                .ToList();

            return View(siparisler);
        }

        // Ödeme durumu "Ödeme Bekleniyor" olan siparişleri listeler.
        public IActionResult OdemeBekleyenler()
        {
            var musteriId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            // Müşteriye ait ve ödeme bekleyen siparişleri filtreler.
            var bekleyenSiparisler = _context.Siparisler
                .Where(s => s.MusteriID == musteriId && s.OdemeDurumu == "Ödeme Bekleniyor")
                .ToList();

            return View(bekleyenSiparisler);
        }

        // Belirli bir siparişin detaylarını gösterir.
        public IActionResult Detay(int id)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            var odeme = _context.Odemeler.FirstOrDefault(o => o.SiparisID == id);

            if (siparis == null)
            {
                return NotFound();
            }

            // Sipariş ve ödeme bilgilerini tek bir modelde birleştirerek View'e gönderir.
            var model = new SiparisDetayViewModel
            {
                Siparis = siparis,
                OdemeTutar = odeme?.OdemeTutar ?? 0 // Ödeme yoksa tutarı 0 olarak ayarlar.
            };

            return View(model);
        }

        // Müşterinin, ID ile sahipsiz bir siparişi kendi üzerine alacağı formu gösterir.
        [HttpGet]
        public IActionResult SiparisEkle()
        {
            return View();
        }

        // Formdan gelen sipariş ID'sini alıp müşterinin hesabına ekler.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SiparisEkle(int siparisID)
        {
            var musteriID = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == siparisID);

            if (siparis == null)
            {
                ViewBag.Mesaj = "Böyle bir sipariş bulunamadı.";
                return View();
            }

            // Siparişin daha önce başka bir müşteriye atanıp atanmadığını kontrol eder.
            if (siparis.MusteriID != null && siparis.MusteriID != 0)
            {
                ViewBag.Mesaj = "Bu sipariş zaten bir kullanıcıya ait.";
                return View();
            }

            // Siparişi mevcut müşteriye atar ve veritabanını günceller.
            siparis.MusteriID = musteriID;
            _context.SaveChanges();

            TempData["SuccessMessage"] = $"Sipariş (#{siparisID}) başarıyla hesabınıza eklendi.";
            return RedirectToAction("Index");
        }

        // Kredi kartı bilgilerinin girileceği ödeme sayfasını hazırlar.
        [HttpGet]
        public IActionResult OdemeYap(int id)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            if (siparis == null)
            {
                return NotFound();
            }

            // Sipariş ID ve tutarını formda kullanmak üzere ViewBag'e atar.
            ViewBag.SiparisID = siparis.SiparisID;
            ViewBag.OdemeTutar = siparis.OdemeTutar;

            return View();
        }

        // Ödeme formundan gelen bilgileri işler, kart bilgilerini şifreler ve 2FA kodunu gönderir.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OdemeYap(int siparisID, string kartNo, string sonKullanmaTarih, string cvv)
        {
            var siparis = await _context.Siparisler.FirstOrDefaultAsync(s => s.SiparisID == siparisID);
            if (siparis == null)
            {
                return NotFound();
            }

            var odeme = new Odemeler
            {
                SiparisID = siparisID,
                OdemeGun = DateTime.Now,
                OdemeTutar = siparis.OdemeTutar ?? 0,
                // Kart bilgileri veritabanına kaydedilmeden önce şifrelenir.
                KartNo = _sifrelemeHelper.Encrypt(kartNo),
                SonKullanmaTarihi = _sifrelemeHelper.Encrypt(sonKullanmaTarih),
                CVV = _sifrelemeHelper.Encrypt(cvv)
            };

            _context.Odemeler.Add(odeme);
            // Ödeme sonrası siparişin durumunu günceller.
            siparis.OdemeDurumu = "Doğrulama bekleniyor";
            await _context.SaveChangesAsync();

            // Müşterinin e-posta adresini alır.
            string kullaniciEmail = siparis.Email;
            // 6 haneli rastgele bir doğrulama kodu üretir.
            string kod = new Random().Next(100000, 999999).ToString();
            // Kodu ve sipariş ID'sini bir sonraki adım için geçici olarak saklar.
            TempData["DogrulamaKodu"] = kod;
            TempData["SiparisID"] = siparisID;

            // Eğer e-posta adresi varsa, doğrulama kodunu gönderir.
            if (!string.IsNullOrEmpty(kullaniciEmail))
            {
                await _emailService.DogrulamaKoduGonder(kullaniciEmail, siparisID, kod);
            }

            // Kullanıcıyı kod girme sayfasına yönlendirir.
            return RedirectToAction("DogrulamaKoduGir");
        }

        // E-posta ile gelen ödeme doğrulama kodunun girileceği sayfayı açar.
        [HttpGet]
        public IActionResult DogrulamaKoduGir()
        {
            return View();
        }

        // Girilen doğrulama kodunu kontrol eder.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DogrulamaKoduGir(string girilenKod)
        {
            // TempData'da saklanan doğru kodu ve sipariş ID'sini alır.
            string dogruKod = TempData["DogrulamaKodu"] as string;
            int siparisID = (int)(TempData["SiparisID"] ?? 0);

            // Kod yanlış girilirse tekrar denenebilmesi için veriyi tutar.
            TempData.Keep("DogrulamaKodu");
            TempData.Keep("SiparisID");

            if (girilenKod == dogruKod)
            {
                // Kod doğruysa, siparişin durumunu günceller.
                var siparis = _context.Siparisler.FirstOrDefault(x => x.SiparisID == siparisID);
                if (siparis != null)
                {
                    siparis.OdemeDurumu = "Müşteri Onayı bekleniyor";
                    _context.SaveChanges();
                }

                TempData["SuccessMessage"] = "Ödeme başarılı şekilde tamamlandı.";
                return RedirectToAction("Index");
            }
            else
            {
                ViewBag.Hata = "Doğrulama kodu yanlış, lütfen tekrar deneyin.";
                return View();
            }
        }

        // Siparişle ilgili anlaşmazlık oluşturma formunu açar.
        [HttpGet]
        public IActionResult AnlasmazlikOlustur(int siparisID)
        {
            ViewBag.SiparisID = siparisID;
            return View();
        }

        // Anlaşmazlık formundan gelen bilgileri veritabanına kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AnlasmazlikOlustur(int siparisID, string neden)
        {
            var yeniAnlasmazlik = new Anlasmazliklar
            {
                SiparisID = siparisID,
                AnlasmazlikTarih = DateTime.Now,
                AnlasmazlikDurumu = "Beklemede",
                AnlasmazlikNedeni = neden
            };

            _context.Anlasmazliklar.Add(yeniAnlasmazlik);
            _context.SaveChanges();

            TempData["SuccessMessage"] = $"Sipariş #{siparisID} için şikayetiniz alınmıştır.";
            return RedirectToAction("Index");
        }

        // Müşterinin siparişi onayladığı ve süreci tamamladığı son adımdır.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MusteriOnayla(int siparisId)
        {
            var siparis = await _context.Siparisler.FirstOrDefaultAsync(s => s.SiparisID == siparisId);
            if (siparis == null)
            {
                return NotFound();
            }

            // Siparişin durum bilgilerini "Tamamlandı" olarak günceller.
            siparis.MusteriOnay = true;
            siparis.SiparisDurum = "Tamamlandı";
            siparis.OdemeDurumu = "Ödeme Tamamlandı";

            // Eğer siparişin bir satıcısı varsa, komisyon hesaplaması yapar.
            if (siparis.SaticiID.HasValue)
            {
                var satici = await _context.Kullaniciler.FindAsync(siparis.SaticiID.Value);
                var admin = await _context.Kullaniciler.FirstOrDefaultAsync(k => k.Rol == "Admin");

                if (satici != null && admin != null && siparis.OdemeTutar.HasValue)
                {
                    // Sipariş tutarından %2 admin komisyonu kesilir.
                    decimal siparisTutari = siparis.OdemeTutar.Value;
                    decimal adminKomisyonu = siparisTutari * 0.02m;
                    decimal saticiyaKalan = siparisTutari - adminKomisyonu;

                    // Satıcı ve adminin bakiyelerini günceller.
                    satici.Bakiye = (satici.Bakiye ?? 0) + saticiyaKalan;
                    admin.Bakiye = (admin.Bakiye ?? 0) + adminKomisyonu;

                    // Satıcıya siparişin onaylandığına dair bir e-posta gönderir.
                    if (!string.IsNullOrEmpty(satici.Email))
                    {
                        await _emailService.SiparisOnaylandiSaticiyaBildirAsync(satici.Email, siparis.SiparisID.Value);
                    }
                }
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Siparişiniz başarıyla tamamlanmıştır. Teşekkür ederiz.";
            return RedirectToAction("Index");
        }
    }
}