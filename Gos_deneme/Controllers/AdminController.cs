using Gos_deneme.Data;
using Gos_deneme.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Gos_deneme.Services;
using System.Linq;

namespace Gos_deneme.Controllers
{
    // Admin paneliyle ilgili tüm işlemleri yöneten ana controller.
    // Bu controller'daki her action yalnızca "Admin" rolüyle giriş yapmış kullanıcıya açıktır.
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        // Veritabanı bağlantısı için context nesnesi.
        private readonly MyDbContext _context;
        // PDF oluşturma servisi.
        private readonly PdfService _pdfService;
        // Anlaşmazlık kararında para aktarımı / iadesi.
        private readonly EscrowService _escrowService;
        private readonly EmailService _emailService;

        // Gerekli servisleri dependency injection ile constructor'da alır.
        public AdminController(MyDbContext context, PdfService pdfService, EscrowService escrowService, EmailService emailService)
        {
            _emailService = emailService;
            _context = context;
            _pdfService = pdfService;
            _escrowService = escrowService;
        }

        // Admin panelinin ana sayfasını (dashboard) oluşturur.
        // Genel istatistikleri (bekleyen ödeme, toplam sipariş vs.) hesaplar ve View'e gönderir.
        public IActionResult Index()
        {
            // Onay bekleyen siparişlerin sayısını alır.
            var bekleyenOdemeSayisi = _context.Siparisler.Count(s => s.OdemeDurumu == OdemeDurumlari.MusteriOnayiBekleniyor);
            // Sistemdeki toplam sipariş sayısını alır.
            var toplamSiparis = _context.Siparisler.Count();
            // Sistemdeki toplam kullanıcı sayısını alır.
            var toplamKullanici = _context.Kullaniciler.Count();

            // Sistemde tutulan (henüz satıcıya geçmemiş veya iade edilmemiş) toplam para ve açık anlaşmazlıklar.
            ViewBag.EmanettekiPara = _context.Siparisler
                .Where(s => s.OdemeDurumu == OdemeDurumlari.MusteriOnayiBekleniyor || s.OdemeDurumu == OdemeDurumlari.Anlasmazlikta)
                .Select(s => s.OdemeTutar ?? 0)
                .AsEnumerable()
                .Sum();
            ViewBag.AcikAnlasmazlik = _context.Anlasmazliklar.Count(a => a.AnlasmazlikDurumu == AnlasmazlikDurumlari.Beklemede);

            // Bu istatistikleri, View tarafında kullanılmak üzere ViewBag'e atar.
            ViewBag.BekleyenOdeme = bekleyenOdemeSayisi;
            ViewBag.SiparisSayisi = toplamSiparis;
            ViewBag.KullaniciSayisi = toplamKullanici;

            return View();
        }

        // Sistemdeki tüm siparişleri listeleyen sayfayı döndürür.
        public IActionResult Siparisler()
        {
            // Siparişler tablosundaki tüm kayıtları listeler.
            var siparisler = _context.Siparisler.ToList();
            return View(siparisler);
        }

        // Sistemdeki tüm kullanıcıları listeleyen sayfayı döndürür.
        public IActionResult KullaniciListesi()
        {
            // Kullanicilar tablosundaki tüm kayıtları listeler.
            var kullanicilar = _context.Kullaniciler.ToList();
            return View(kullanicilar);
        }

        // Onay bekleyen ödemeleri özel olarak listeleyen sayfayı döndürür.
        public IActionResult BekleyenOdemeler()
        {
            // Odemeler ve Siparisler tablolarını birleştirir (join).
            var liste = _context.Odemeler
                .Join(_context.Siparisler,
                      odeme => odeme.SiparisID,
                      siparis => siparis.SiparisID,
                      (odeme, siparis) => new { odeme, siparis })
                // Ödemesi doğrulanmış ama müşteri henüz teslim onayı vermemiş, yani parası sistemde bekleyen siparişler.
                // (Eskiden MusteriOnay == true şartı da vardı; onay anında durum değiştiği için liste hep boş dönüyordu.)
                .Where(x => x.siparis.OdemeDurumu == OdemeDurumlari.MusteriOnayiBekleniyor && x.siparis.MusteriOnay == false)
                .ToList();

            return View(liste);
        }

        // Sistemdeki tüm anlaşmazlıkları listeleyen sayfayı döndürür.
        public IActionResult Anlasmazliklar()
        {
            // Anlasmazliklar ve Siparisler tablolarını birleştirir.
            // İhtiyaç duyulan alanları seçerek yeni bir anonim tip oluşturur.
            var liste = _context.Anlasmazliklar
                .Join(_context.Siparisler,
                      anlasmazlik => anlasmazlik.SiparisID,
                      siparis => siparis.SiparisID,
                      (anlasmazlik, siparis) => new
                      {
                          anlasmazlik.AnlasmazlikID,
                          anlasmazlik.SiparisID,
                          siparis.SaticiID,
                          siparis.MusteriID,
                          anlasmazlik.AnlasmazlikTarih,
                          anlasmazlik.AnlasmazlikNedeni,
                          anlasmazlik.AnlasmazlikDurumu
                      })
                .OrderByDescending(x => x.AnlasmazlikTarih) // Kayıtları tarihe göre en yeniden eskiye sıralar.
                .ToList();

            return View(liste);
        }

        // Bekleyen bir anlaşmazlığı sonuçlandırır. Karar:
        //   "Saticiya" → donmuş para (komisyon düşülerek) satıcıya aktarılır,
        //   "Iade"     → para müşteriye iade edilir, satıcıya hiçbir şey geçmez.
        // Durum değiştiren bir işlem olduğu için yalnızca POST + CSRF token ile çalışır.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnlasmazlikSonuclandir(int id, string karar)
        {
            var kayit = _context.Anlasmazliklar.FirstOrDefault(a => a.AnlasmazlikID == id);
            if (kayit == null || kayit.AnlasmazlikDurumu != AnlasmazlikDurumlari.Beklemede)
            {
                TempData["ErrorMessage"] = $"Anlaşmazlık #{id} bulunamadı veya zaten sonuçlandırılmış.";
                return RedirectToAction("Anlasmazliklar");
            }

            bool basarili;
            string yeniDurum;
            switch (karar)
            {
                case "Saticiya":
                    basarili = await _escrowService.ParayiSaticiyaAktarAsync(kayit.SiparisID, OdemeDurumlari.Anlasmazlikta, musteriOnayi: false);
                    yeniDurum = AnlasmazlikDurumlari.SaticiyaAktarildi;
                    break;
                case "Iade":
                    basarili = await _escrowService.IadeEtAsync(kayit.SiparisID);
                    yeniDurum = AnlasmazlikDurumlari.MusteriyeIadeEdildi;
                    break;
                default:
                    return BadRequest();
            }

            if (!basarili)
            {
                TempData["ErrorMessage"] = $"Sipariş #{kayit.SiparisID} anlaşmazlık durumunda değil; para işlemi yapılmadı.";
                return RedirectToAction("Anlasmazliklar");
            }

            kayit.AnlasmazlikDurumu = yeniDurum;
            _context.SaveChanges();

            // Sonuç hem müşteriye hem satıcıya bildirilir.
            var taraflar = _context.Siparisler
                .Where(s => s.SiparisID == kayit.SiparisID)
                .Select(s => new { Musteri = s.Musteri!.Email, Satici = s.Satici!.Email })
                .FirstOrDefault();
            foreach (var alici in new[] { taraflar?.Musteri, taraflar?.Satici })
            {
                if (!string.IsNullOrEmpty(alici))
                    await _emailService.AnlasmazlikSonuclandiBildirAsync(alici, kayit.SiparisID, yeniDurum);
            }

            TempData["SuccessMessage"] = $"Anlaşmazlık #{id}: {yeniDurum}.";
            return RedirectToAction("Anlasmazliklar");
        }

        // Belirli bir siparişin detaylarını PDF olarak oluşturur ve indirir.
        public IActionResult SiparisPdf(int id)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            if (siparis == null) return NotFound();

            // PDF'te gösterilecek sipariş satırlarını veritabanından çeker ve yeni bir modele dönüştürür.
            var satirlar = _context.Siparisler
                                    .Where(d => d.SiparisID == id)
                                    .Select(d => new SiparisSatiri
                                    {
                                        SiparisID = d.SiparisID,
                                        MusteriID = d.MusteriID,
                                        SaticiID = d.SaticiID,
                                        UrunAdi = d.UrunAdi,
                                        SiparisDurum = d.SiparisDurum,
                                        SiparisTarihi = d.SiparisTarih.ToString("dd/MM/yyyy"),
                                        Fiyat = d.OdemeTutar
                                    }).ToList();

            string baslik = $"Sipariş #{siparis.SiparisID} Raporu";

            // PDF servisini kullanarak PDF dosyasını byte dizisi olarak oluşturur.
            byte[] pdfBytes = _pdfService.PdfOlustur(baslik, satirlar);

            // Oluşturulan PDF'i kullanıcıya dosya olarak döndürür.
            return File(pdfBytes, "application/pdf", $"siparis_{siparis.SiparisID}.pdf");
        }

        // Sistemdeki tüm siparişleri içeren genel bir raporu PDF olarak oluşturur.
        public IActionResult TumSiparislerPdf()
        {
            // Tüm siparişleri, PDF'te kullanılacak özet bir modele dönüştürerek çeker.
            var siparisler = _context.Siparisler.Select(s => new SiparisGenelSatiri
            {
                SiparisID = s.SiparisID,
                MusteriID = s.MusteriID,
                SaticiID = s.SaticiID,
                SiparisDurumu = s.SiparisDurum,
                OdemeDurumu = s.OdemeDurumu,
                OdemeTutar = s.OdemeTutar ?? 0m // Eğer OdemeTutar null ise 0 olarak ayarla.
            }).ToList();

            string baslik = "Tüm Siparişler Raporu";

            // PDF servisini kullanarak raporu oluşturur.
            byte[] pdfBytes = _pdfService.TumSiparislerPdfOlustur(baslik, siparisler);

            // Oluşturulan PDF'i kullanıcıya dosya olarak döndürür.
            return File(pdfBytes, "application/pdf", "tum_siparisler_raporu.pdf");
        }
    }
}
