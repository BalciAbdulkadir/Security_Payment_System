using Gos_deneme.Data;
using Gos_deneme.Filters;
using Gos_deneme.Helpers;
using Gos_deneme.Models;
using Gos_deneme.Models.ViewModels;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Gos_deneme.Controllers
{
    // Müşterinin panelinde yapabileceği tüm işlemleri (sipariş yönetimi, ödeme, onay vb.) yönetir.
    // Bu controller'daki her action yalnızca "Musteri" rolüyle giriş yapmış kullanıcıya açıktır.
    [RolGerekli("Musteri")]
    public class MusteriController : Controller
    {
        // Sipariş ödeme durumları. Para akışını belirleyen kontroller bu değerlere dayanır.
        public const string DurumOdemeBekleniyor = "Ödeme bekleniyor";
        public const string DurumDogrulamaBekleniyor = "Doğrulama bekleniyor";
        public const string DurumMusteriOnayiBekleniyor = "Müşteri Onayı bekleniyor";
        public const string DurumOdemeTamamlandi = "Ödeme Tamamlandı";

        // Ödeme doğrulama kodu ayarları.
        private static readonly TimeSpan OdemeKoduOmru = TimeSpan.FromMinutes(10);
        private const int OdemeKoduMaksDeneme = 5;
        private const string SessionOdemeKodu = "OdemeDogrulamaKodu";
        private const string SessionOdemeSiparisID = "OdemeDogrulamaSiparisID";
        private const string SessionOdemeSonGecerlilik = "OdemeDogrulamaSonGecerlilik";
        private const string SessionOdemeDeneme = "OdemeDogrulamaDeneme";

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

        // Oturumdaki müşterinin ID'si. [RolGerekli] filtresi oturumun varlığını garanti eder.
        private int AktifMusteriId => int.Parse(HttpContext.Session.GetString("KullaniciID")!);

        private static bool DurumEsit(string? durum, string beklenen) =>
            string.Equals(durum, beklenen, StringComparison.OrdinalIgnoreCase);

        // Siparişi yalnızca oturumdaki müşteriye aitse getirir; başkasının siparişine erişim engellenir.
        private Task<Siparisler?> MusterininSiparisiAsync(int siparisId)
        {
            var musteriId = AktifMusteriId;
            return _context.Siparisler.FirstOrDefaultAsync(s => s.SiparisID == siparisId && s.MusteriID == musteriId);
        }

        // Müşterinin ana panelini gösterir, tüm siparişlerini listeler.
        public IActionResult Index()
        {
            var musteriId = AktifMusteriId;
            // Sadece o müşteriye ait olan siparişleri veritabanından çeker.
            var siparisler = _context.Siparisler
                .Where(s => s.MusteriID == musteriId)
                .ToList();

            return View(siparisler);
        }

        // Ödeme durumu "Ödeme Bekleniyor" olan siparişleri listeler.
        public IActionResult OdemeBekleyenler()
        {
            var musteriId = AktifMusteriId;
            // Müşteriye ait ve ödeme bekleyen siparişleri filtreler.
            var bekleyenSiparisler = _context.Siparisler
                .Where(s => s.MusteriID == musteriId && s.OdemeDurumu == "Ödeme Bekleniyor")
                .ToList();

            return View(bekleyenSiparisler);
        }

        // Belirli bir siparişin detaylarını gösterir.
        public async Task<IActionResult> Detay(int id)
        {
            var siparis = await MusterininSiparisiAsync(id);
            if (siparis == null)
            {
                return NotFound();
            }

            var odeme = _context.Odemeler.FirstOrDefault(o => o.SiparisID == id);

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
            var musteriID = AktifMusteriId;
            var musteri = _context.Kullaniciler.Find(musteriID);
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == siparisID);

            // Sipariş ID'leri sıralı olduğu için tek başına "gizli" değildir; ID deneyerek başkasının
            // siparişi sahiplenilebiliyordu. Artık sipariş, ancak satıcının siparişe yazdığı e-posta
            // bu müşterinin hesap e-postasıyla aynıysa eklenebilir.
            // Bulunamadı / başkasına ait / zaten sahipli durumlarında aynı mesaj verilir ki
            // hangi ID'lerin var olduğu dışarıdan anlaşılmasın.
            bool eklenebilir = siparis != null
                && (siparis.MusteriID == null || siparis.MusteriID == 0)
                && !string.IsNullOrWhiteSpace(siparis.Email)
                && !string.IsNullOrWhiteSpace(musteri?.Email)
                && string.Equals(siparis.Email.Trim(), musteri!.Email!.Trim(), StringComparison.OrdinalIgnoreCase);

            if (!eklenebilir)
            {
                ViewBag.Mesaj = "Bu numarayla hesabınıza eklenebilecek bir sipariş bulunamadı. Sipariş, satıcının girdiği e-posta adresiyle kayıtlı hesaba eklenebilir.";
                return View();
            }

            // Siparişi mevcut müşteriye atar ve veritabanını günceller.
            siparis!.MusteriID = musteriID;
            _context.SaveChanges();

            TempData["SuccessMessage"] = $"Sipariş (#{siparisID}) başarıyla hesabınıza eklendi.";
            return RedirectToAction("Index");
        }

        // Kredi kartı bilgilerinin girileceği ödeme sayfasını hazırlar.
        [HttpGet]
        public async Task<IActionResult> OdemeYap(int id)
        {
            var siparis = await MusterininSiparisiAsync(id);
            if (siparis == null)
            {
                return NotFound();
            }

            if (!OdemeYapilabilirMi(siparis))
            {
                TempData["ErrorMessage"] = "Bu sipariş için ödeme yapılamaz.";
                return RedirectToAction("Index");
            }

            // Sipariş ID ve tutarını formda kullanmak üzere ViewBag'e atar.
            ViewBag.SiparisID = siparis.SiparisID;
            ViewBag.OdemeTutar = siparis.OdemeTutar;

            return View();
        }

        // Ödeme sadece ödenmemiş (veya doğrulaması yarım kalmış) siparişler için yapılabilir.
        private static bool OdemeYapilabilirMi(Siparisler siparis) =>
            !siparis.MusteriOnay
            && siparis.OdemeTutar is > 0
            && (DurumEsit(siparis.OdemeDurumu, DurumOdemeBekleniyor)
                || DurumEsit(siparis.OdemeDurumu, DurumDogrulamaBekleniyor));

        // Ödeme formundan gelen bilgileri işler, kart bilgilerini şifreler ve 2FA kodunu gönderir.
        [HttpPost]
        [ValidateAntiForgeryToken]
        // CVV parametresi bilerek alınmıyor: form gönderse bile sunucuya bağlanmaz, hiçbir yere yazılmaz.
        public async Task<IActionResult> OdemeYap(int siparisID, string kartNo, string sonKullanmaTarih)
        {
            var kartRakamlari = new string((kartNo ?? "").Where(char.IsDigit).ToArray());
            if (kartRakamlari.Length < 12 || kartRakamlari.Length > 19)
            {
                TempData["ErrorMessage"] = "Kart numarası geçersiz.";
                return RedirectToAction("OdemeYap", new { id = siparisID });
            }

            var siparis = await MusterininSiparisiAsync(siparisID);
            if (siparis == null)
            {
                return NotFound();
            }

            if (!OdemeYapilabilirMi(siparis))
            {
                TempData["ErrorMessage"] = "Bu sipariş için ödeme yapılamaz.";
                return RedirectToAction("Index");
            }

            // Doğrulaması yarım kalmış önceki deneme varsa, yerine yenisi yazılır.
            var oncekiOdeme = await _context.Odemeler.FirstOrDefaultAsync(o => o.SiparisID == siparisID);
            if (oncekiOdeme != null)
            {
                _context.Odemeler.Remove(oncekiOdeme);
            }

            var odeme = new Odemeler
            {
                SiparisID = siparisID,
                OdemeGun = DateTime.Now,
                OdemeTutar = siparis.OdemeTutar ?? 0,
                // Gerçek bir ödeme sağlayıcısı olmadığı için tam kart numarasına ihtiyaç yok:
                // sadece maskelenmiş hali (son 4 hane) saklanır.
                KartNo = KartNoMaskele(kartRakamlari),
                SonKullanmaTarihi = _sifrelemeHelper.Encrypt(sonKullanmaTarih),
                // CVV, PCI DSS gereği (yetkilendirmeden sonra, şifreli dahil) hiçbir koşulda saklanmaz.
                CVV = null
            };

            _context.Odemeler.Add(odeme);
            siparis.OdemeDurumu = DurumDogrulamaBekleniyor;
            await _context.SaveChangesAsync();

            // Doğrulama kodu, satıcının siparişe yazdığı adrese DEĞİL, ödemeyi yapan
            // müşterinin kendi hesabındaki e-posta adresine gönderilir.
            var musteri = await _context.Kullaniciler.FindAsync(AktifMusteriId);
            if (musteri == null || string.IsNullOrEmpty(musteri.Email))
            {
                TempData["ErrorMessage"] = "Hesabınızda kayıtlı bir e-posta adresi yok; doğrulama kodu gönderilemedi.";
                return RedirectToAction("Index");
            }

            // 6 haneli kod kriptografik üreteçle oluşturulur ve sunucu tarafındaki session'da,
            // siparişe bağlı, süreli ve deneme sınırlı olarak tutulur.
            string kod = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            HttpContext.Session.SetString(SessionOdemeKodu, kod);
            HttpContext.Session.SetInt32(SessionOdemeSiparisID, siparisID);
            HttpContext.Session.SetString(SessionOdemeSonGecerlilik, DateTime.UtcNow.Add(OdemeKoduOmru).Ticks.ToString());
            HttpContext.Session.SetInt32(SessionOdemeDeneme, 0);

            await _emailService.DogrulamaKoduGonder(musteri.Email, siparisID, kod);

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
        public async Task<IActionResult> DogrulamaKoduGir(string girilenKod)
        {
            var dogruKod = HttpContext.Session.GetString(SessionOdemeKodu);
            var siparisID = HttpContext.Session.GetInt32(SessionOdemeSiparisID);
            var sonGecerlilik = HttpContext.Session.GetString(SessionOdemeSonGecerlilik);
            var deneme = HttpContext.Session.GetInt32(SessionOdemeDeneme) ?? 0;

            if (string.IsNullOrEmpty(dogruKod) || siparisID == null
                || !long.TryParse(sonGecerlilik, out var ticks) || DateTime.UtcNow.Ticks > ticks
                || deneme >= OdemeKoduMaksDeneme)
            {
                OdemeKoduOturumunuTemizle();
                TempData["ErrorMessage"] = "Doğrulama kodunun süresi doldu veya deneme hakkınız bitti. Lütfen ödemeyi tekrar başlatın.";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrEmpty(girilenKod)
                || !CryptographicOperations.FixedTimeEquals(
                        System.Text.Encoding.UTF8.GetBytes(girilenKod.Trim()),
                        System.Text.Encoding.UTF8.GetBytes(dogruKod)))
            {
                HttpContext.Session.SetInt32(SessionOdemeDeneme, deneme + 1);
                ViewBag.Hata = "Doğrulama kodu yanlış, lütfen tekrar deneyin.";
                return View();
            }

            OdemeKoduOturumunuTemizle();

            var siparis = await MusterininSiparisiAsync(siparisID.Value);
            if (siparis == null || !DurumEsit(siparis.OdemeDurumu, DurumDogrulamaBekleniyor))
            {
                TempData["ErrorMessage"] = "Bu sipariş için doğrulama yapılamaz.";
                return RedirectToAction("Index");
            }

            siparis.OdemeDurumu = DurumMusteriOnayiBekleniyor;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Ödeme başarılı şekilde tamamlandı.";
            return RedirectToAction("Index");
        }

        private static string KartNoMaskele(string rakamlar) =>
            "**** **** **** " + rakamlar[^4..];

        private void OdemeKoduOturumunuTemizle()
        {
            HttpContext.Session.Remove(SessionOdemeKodu);
            HttpContext.Session.Remove(SessionOdemeSiparisID);
            HttpContext.Session.Remove(SessionOdemeSonGecerlilik);
            HttpContext.Session.Remove(SessionOdemeDeneme);
        }

        // Siparişle ilgili anlaşmazlık oluşturma formunu açar.
        [HttpGet]
        public async Task<IActionResult> AnlasmazlikOlustur(int siparisID)
        {
            if (await MusterininSiparisiAsync(siparisID) == null)
            {
                return NotFound();
            }

            ViewBag.SiparisID = siparisID;
            return View();
        }

        // Anlaşmazlık formundan gelen bilgileri veritabanına kaydeder.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnlasmazlikOlustur(int siparisID, string neden)
        {
            if (await MusterininSiparisiAsync(siparisID) == null)
            {
                return NotFound();
            }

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
        // Para burada satıcıya aktarıldığı için üç şart aranır:
        //   1) Sipariş oturumdaki müşteriye ait olmalı,
        //   2) Ödeme yapılmış ve doğrulanmış olmalı (durum: Müşteri Onayı bekleniyor),
        //   3) Daha önce onaylanmamış olmalı (aynı sipariş iki kez bakiye yazmaz).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MusteriOnayla(int siparisId)
        {
            var musteriId = AktifMusteriId;
            var siparis = await _context.Siparisler.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SiparisID == siparisId && s.MusteriID == musteriId);
            if (siparis == null)
            {
                return NotFound();
            }

            if (siparis.MusteriOnay
                || !DurumEsit(siparis.OdemeDurumu, DurumMusteriOnayiBekleniyor)
                || !siparis.SaticiID.HasValue
                || siparis.OdemeTutar is not > 0)
            {
                TempData["ErrorMessage"] = "Bu sipariş onaylanamaz: ödemesi tamamlanmamış veya zaten onaylanmış.";
                return RedirectToAction("Index");
            }

            var admin = await _context.Kullaniciler.AsNoTracking().FirstOrDefaultAsync(k => k.Rol == "Admin");
            if (admin == null)
            {
                TempData["ErrorMessage"] = "Sistem yapılandırma hatası: komisyon hesabı bulunamadı.";
                return RedirectToAction("Index");
            }

            // Sipariş tutarından %2 admin komisyonu kesilir.
            decimal siparisTutari = siparis.OdemeTutar!.Value;
            decimal adminKomisyonu = siparisTutari * 0.02m;
            decimal saticiyaKalan = siparisTutari - adminKomisyonu;
            int saticiId = siparis.SaticiID!.Value;
            int adminId = admin.KullaniciID!.Value;

            await using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                // Durum değişikliği koşullu (atomik) yapılır: aynı anda gelen iki istekten
                // yalnızca biri satırı güncelleyebilir, diğeri 0 satır etkiler ve para aktarılmaz.
                var etkilenen = await _context.Siparisler
                    .Where(s => s.SiparisID == siparisId
                                && s.MusteriID == musteriId
                                && !s.MusteriOnay
                                && s.OdemeDurumu == DurumMusteriOnayiBekleniyor)
                    .ExecuteUpdateAsync(u => u
                        .SetProperty(s => s.MusteriOnay, true)
                        .SetProperty(s => s.SiparisDurum, "Tamamlandı")
                        .SetProperty(s => s.OdemeDurumu, DurumOdemeTamamlandi));

                if (etkilenen != 1)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Bu sipariş zaten onaylanmış.";
                    return RedirectToAction("Index");
                }

                // Bakiyeler de veritabanında atomik artırılır (oku-değiştir-yaz yarışı olmaz).
                await _context.Kullaniciler
                    .Where(k => k.KullaniciID == saticiId)
                    .ExecuteUpdateAsync(u => u.SetProperty(k => k.Bakiye, k => (k.Bakiye ?? 0) + saticiyaKalan));
                await _context.Kullaniciler
                    .Where(k => k.KullaniciID == adminId)
                    .ExecuteUpdateAsync(u => u.SetProperty(k => k.Bakiye, k => (k.Bakiye ?? 0) + adminKomisyonu));

                await transaction.CommitAsync();
            }

            // Satıcıya siparişin onaylandığına dair bir e-posta gönderir (para aktarımı kesinleştikten sonra).
            var satici = await _context.Kullaniciler.AsNoTracking().FirstOrDefaultAsync(k => k.KullaniciID == saticiId);
            if (!string.IsNullOrEmpty(satici?.Email))
            {
                await _emailService.SiparisOnaylandiSaticiyaBildirAsync(satici.Email, siparisId);
            }

            TempData["SuccessMessage"] = "Siparişiniz başarıyla tamamlanmıştır. Teşekkür ederiz.";
            return RedirectToAction("Index");
        }
    }
}
