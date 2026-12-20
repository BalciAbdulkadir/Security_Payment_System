using Gos_deneme.Data;
using Gos_deneme.Helpers;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Gos_deneme.Controllers
{
    // Satıcının panelinde yapabileceği tüm işlemleri (bakiye, sipariş yönetimi vb.) yönetir.
    // Bu controller'daki her action yalnızca "Satici" rolüyle giriş yapmış kullanıcıya açıktır.
    [Authorize(Roles = "Satici")]
    public class SaticiController : Controller
    {
        private readonly MyDbContext _context;
        private readonly EmailService _emailService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SaticiController> _logger;

        // E-postalardaki site linki. Sabit "localhost" yerine yapılandırmadan (AppSettings:SiteUrl) okunur.
        // Request'in Host başlığı kullanılmaz: saldırgan Host başlığını değiştirip e-postaya
        // kendi sitesinin linkini koydurabilirdi (host header injection).
        private string GirisAdresi()
        {
            var siteUrl = (_configuration["AppSettings:SiteUrl"] ?? "").TrimEnd('/');
            return string.IsNullOrEmpty(siteUrl) ? "/Auth/GirisYap" : siteUrl + "/Auth/GirisYap";
        }

        // Gerekli servisleri (veritabanı, e-posta) dependency injection ile alır.
        public SaticiController(MyDbContext context, EmailService emailService, IConfiguration configuration, ILogger<SaticiController> logger)
        {
            _logger = logger;
            _context = context;
            _emailService = emailService;
            _configuration = configuration;
        }

        // Satıcı panelinin ana sayfasını (dashboard) oluşturur.
        public IActionResult Index()
        {
            // Oturumdan giriş yapmış satıcının ID'sini alır.
            int saticiId = User.KullaniciId();
            // İlgili satıcıyı veritabanından bulur.
            var satici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID == saticiId && k.Rol == "Satici");

            if (satici == null)
            {
                // Satıcı bulunamazsa hata döndürür.
                return NotFound();
            }

            // Satıcının mevcut bakiyesini View'de göstermek için ViewBag'e atar.
            ViewBag.Bakiye = satici.Bakiye ?? 0;
            return View();
        }

        // Yeni bir sipariş oluşturma formunu görüntüler.
        [HttpGet]
        public IActionResult SiparisOlustur()
        {
            return View();
        }

        // Formdan gelen bilgilerle yeni bir sipariş oluşturur ve müşteriye e-posta gönderir.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SiparisOlustur(
            // Sadece formdaki alanlar bağlanır. MusteriOnay, MusteriID, OdemeDurumu gibi
            // alanlar istekle gönderilse bile modele yazılmaz (mass assignment koruması).
            [Bind("UrunAdi,OdemeTutar,Email,SiparisTarih")] Siparisler siparis)
        {
            if (siparis.OdemeTutar is not > 0)
            {
                TempData["ErrorMessage"] = "Ödeme tutarı sıfırdan büyük olmalıdır.";
                return RedirectToAction("SiparisOlustur");
            }

            if (string.IsNullOrWhiteSpace(siparis.UrunAdi) || siparis.UrunAdi.Length > 200 || siparis.OdemeTutar > 10_000_000m)
            {
                TempData["ErrorMessage"] = "Ürün adı 1-200 karakter, tutar en fazla 10.000.000 olmalıdır.";
                return RedirectToAction("SiparisOlustur");
            }

            // Müşteri siparişi ancak bu e-postayla kayıtlı hesabından sahiplenebilir; boş bırakılamaz.
            if (string.IsNullOrWhiteSpace(siparis.Email))
            {
                TempData["ErrorMessage"] = "Müşterinin e-posta adresi zorunludur.";
                return RedirectToAction("SiparisOlustur");
            }

            // Siparişi oluşturan satıcının ID'sini oturumdan alır.
            var saticiId = User.KullaniciId();

            // Yeni siparişin başlangıç bilgilerini ayarlar.
            siparis.SaticiID = saticiId;
            siparis.SiparisTarih = DateTime.Now;
            siparis.SiparisDurum = SiparisDurumlari.Hazirlaniyor;
            siparis.OdemeDurumu = MusteriController.DurumOdemeBekleniyor;
            siparis.MusteriID = null;
            siparis.MusteriOnay = false;

            _context.Siparisler.Add(siparis);
            // Değişiklikleri kaydeder. Bu noktada veritabanı siparişe otomatik bir ID atar.
            await _context.SaveChangesAsync();

            // Müşteriye sipariş hakkında bilgi e-postası gönderir.
            if (!string.IsNullOrEmpty(siparis.Email))
            {
                await _emailService.SendEmailAsync(
                        siparis.Email,
                        "Sipariş Bilginiz",
                        $"Merhaba, adınıza bir sipariş oluşturuldu. Siparişi üzerinize almak için web sitemizi ziyaret ederek Sipariş Numaranızı giriniz. Sipariş Numaranız: {siparis.SiparisID}.\n " +
                        $"Web sitesine gitmek için <a href='{GirisAdresi()}'>buraya tıklayın</a>."
                );
            }

            TempData["SuccessMessage"] = "Sipariş başarıyla oluşturuldu!";
            return RedirectToAction("Siparislerim");
        }

        // Mevcut satıcıya ait tüm siparişleri listeler.
        public IActionResult Siparislerim()
        {
            // Oturumdan giriş yapan satıcının ID'si alınır.
            int listesaticiId = User.KullaniciId();

            // Satıcıya ait siparişler veritabanından çekilir.
            var siparisler = _context.Siparisler
                .Where(s => s.SaticiID == listesaticiId)
                .ToList();

            return View(siparisler);
        }

        // Belirli bir siparişin durumunu güncellemek için formu görüntüler.
        [HttpGet]
        public IActionResult DurumGuncelle(int id)
        {
            int saticiId = User.KullaniciId();
            // Satıcı yalnızca kendi siparişini görebilir/güncelleyebilir.
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id && s.SaticiID == saticiId);
            if (siparis == null)
            {
                return NotFound();
            }

            return View(siparis);
        }

        // Formdan gelen yeni durum bilgisini siparişe işler ve müşteriye e-posta gönderir.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DurumGuncelle(int SiparisID, string SiparisDurum)
        {
            int saticiId = User.KullaniciId();
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == SiparisID && s.SaticiID == saticiId);

            // Satıcı durumu serbest metinle değil, sadece izin verilen değerlerle değiştirebilir;
            // tamamlanmış veya iptal edilmiş siparişin durumu değiştirilemez.
            if (siparis != null
                && (!SiparisDurumlari.SaticininSecebilecegi.Contains(SiparisDurum)
                    || siparis.SiparisDurum == SiparisDurumlari.Tamamlandi
                    || siparis.SiparisDurum == SiparisDurumlari.IptalEdildi))
            {
                TempData["ErrorMessage"] = "Bu sipariş için bu durum seçilemez.";
                return RedirectToAction("Siparislerim");
            }

            if (siparis != null)
            {
                // Siparişin durumunu günceller ve veritabanına kaydeder.
                siparis.SiparisDurum = SiparisDurum;
                _context.SaveChanges();

                // Müşterinin e-posta adresini alır.
                string musteriEmail = siparis.Email;
                // Eğer e-posta varsa, durum güncellemesi hakkında bilgilendirme maili gönderir.
                if (!string.IsNullOrEmpty(musteriEmail))
                {
                    await _emailService.SiparisDurumuGuncelleMailGonder(musteriEmail, SiparisID, SiparisDurum);
                }
            }

            TempData["SuccessMessage"] = "Güncelleme yapıldı.";
            return RedirectToAction("Siparislerim");
        }

        // Satıcının bakiyesinden para çekmesi için formu görüntüler.
        [HttpGet]
        public IActionResult ParaCek()
        {
            return View();
        }

        // Formdan gelen para çekme talebini işler.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ParaCek(decimal miktar)
        {
            // Negatif veya sıfır tutar reddedilir; aksi halde "-5000 çek" bakiyeyi artırırdı.
            if (miktar <= 0)
            {
                ViewBag.Hata = "Çekilecek tutar sıfırdan büyük olmalıdır.";
                return View();
            }

            int saticiId = User.KullaniciId();

            // Bakiye kontrolü ve düşümü tek bir koşullu UPDATE ile yapılır. Böylece aynı anda
            // gönderilen iki çekim isteği bakiyeyi eksiye düşüremez.
            var etkilenen = await _context.Kullaniciler
                .Where(k => k.KullaniciID == saticiId && k.Rol == "Satici" && k.Bakiye != null && k.Bakiye >= miktar)
                .ExecuteUpdateAsync(u => u.SetProperty(k => k.Bakiye, k => k.Bakiye - miktar));

            if (etkilenen != 1)
            {
                ViewBag.Hata = "Yetersiz bakiye!";
                return View();
            }

            _logger.LogInformation("PARA ÇEKME: Satıcı {SaticiID}, tutar {Miktar}", saticiId, miktar);

            TempData["SuccessMessage"] = $"{miktar:C} başarıyla çekildi."; // Formatı para birimi olarak ayarlar.
            return RedirectToAction("Index");
        }
    }
}