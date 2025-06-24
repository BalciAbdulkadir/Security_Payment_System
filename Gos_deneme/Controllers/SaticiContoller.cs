using Gos_deneme.Data;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Gos_deneme.Controllers
{
    // Satıcının panelinde yapabileceği tüm işlemleri (bakiye, sipariş yönetimi vb.) yönetir.
    public class SaticiController : Controller
    {
        private readonly MyDbContext _context;
        private readonly EmailService _emailService;

        // Gerekli servisleri (veritabanı, e-posta) dependency injection ile alır.
        public SaticiController(MyDbContext context, EmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        // Satıcı panelinin ana sayfasını (dashboard) oluşturur.
        public IActionResult Index()
        {
            // Oturumdan giriş yapmış satıcının ID'sini alır.
            int saticiId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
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
            // Formdaki "Müşteri Seç" listesini doldurmak için tüm müşterileri çeker.
            ViewBag.Musteriler = _context.Kullaniciler
                .Where(k => k.Rol == "Musteri")
                .ToList();

            return View();
        }

        // Formdan gelen bilgilerle yeni bir sipariş oluşturur ve müşteriye e-posta gönderir.
        [HttpPost]
        public async Task<IActionResult> SiparisOlustur(Siparisler siparis)
        {
            // Siparişi oluşturan satıcının ID'sini oturumdan alır.
            var saticiId = int.Parse(HttpContext.Session.GetString("SaticiID"));

            // Yeni siparişin başlangıç bilgilerini ayarlar.
            siparis.SaticiID = saticiId;
            siparis.SiparisTarih = DateTime.Now;
            siparis.SiparisDurum = "Hazırlanıyor";
            siparis.OdemeDurumu = "Ödeme bekleniyor";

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
                        $"Web sitesine gitmek için <a href='https://localhost:7144/Auth/GirisYap'>buraya tıklayın</a>."
                );
            }

            TempData["SuccessMessage"] = "Sipariş başarıyla oluşturuldu!";
            return RedirectToAction("Siparislerim");
        }

        // Mevcut satıcıya ait tüm siparişleri listeler.
        public IActionResult Siparislerim()
        {
            // Oturumdan giriş yapan satıcının ID'si alınır.
            int listesaticiId = int.Parse(HttpContext.Session.GetString("KullaniciID"));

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
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            if (siparis == null)
            {
                return NotFound();
            }

            return View(siparis);
        }

        // Formdan gelen yeni durum bilgisini siparişe işler ve müşteriye e-posta gönderir.
        [HttpPost]
        public async Task<IActionResult> DurumGuncelle(int SiparisID, string SiparisDurum)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == SiparisID);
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
        public IActionResult ParaCek(decimal miktar)
        {
            int saticiId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            var satici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID == saticiId && k.Rol == "Satici");

            // Satıcının bakiyesinin çekilmek istenen miktardan az olup olmadığını kontrol eder.
            if (satici == null || satici.Bakiye == null || satici.Bakiye < miktar)
            {
                ViewBag.Hata = "Yetersiz bakiye!";
                return View();
            }

            // Miktarı satıcının bakiyesinden düşer ve veritabanını günceller.
            satici.Bakiye -= miktar;
            _context.SaveChanges();

            TempData["SuccessMessage"] = $"{miktar:C} başarıyla çekildi."; // Formatı para birimi olarak ayarlar.
            return RedirectToAction("Index");
        }
    }
}