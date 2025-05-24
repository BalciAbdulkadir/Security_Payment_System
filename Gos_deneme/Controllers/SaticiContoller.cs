using Gos_deneme.Data;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;
using static System.Net.WebRequestMethods;


namespace Gos_deneme.Controllers
{
    public class SaticiController : Controller
    {
        private readonly MyDbContext _context;
        private readonly EmailService _emailService;

        public SaticiController(MyDbContext context, EmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        public IActionResult Index()
            {
            int saticiId = int.Parse(HttpContext.Session.GetString("KullaniciID"));

            var satici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID == saticiId && k.Rol == "Satici");

            if (satici == null)
                return NotFound();

            ViewBag.Bakiye = satici.Bakiye ?? 0;
            return View();
        }
        

        // Sipariş oluşturma formu
        [HttpGet]
        public IActionResult SiparisOlustur()
        {
            ViewBag.Musteriler = _context.Kullaniciler
                .Where(k => k.Rol == "Musteri")
                .ToList();

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> SiparisOlustur(Siparisler siparis)
        {
            var saticiId = int.Parse(HttpContext.Session.GetString("SaticiID"));
            siparis.SaticiID = saticiId;
            siparis.SiparisTarih = DateTime.Now;

            _context.Siparisler.Add(siparis);
            await _context.SaveChangesAsync(); // SiparisID burada oluşur

            // SiparisID oluştu, şimdi e-posta gönder
            if (!string.IsNullOrEmpty(siparis.Email))
            {
                await _emailService.SendEmailAsync(

                     siparis.Email,
                        "Sipariş Bilginiz",
                        $"Merhaba, adınıza sipariş isteği yapıldı. Siparişi kabul etmek için lütfen web sitemizi ziyaret ederek Sipariş Numarasını girerek siparişi kabul ediniz. Sipariş Numaranız: {siparis.SiparisID}.\n " +
                        $"Web sayfası için <a href='https://localhost:7144/Auth/GirisYap'>buraya tıklayın</a>."
                ); 
                    

                
            }

            return RedirectToAction("Siparislerim");
        }





        // Satıcının oluşturduğu siparişleri listeler
        public IActionResult Siparislerim()
        {
            var saticiId = int.Parse(HttpContext.Session.GetString("SaticiID"));

            var siparisler = _context.Siparisler
                .Where(s => s.SaticiID == saticiId)
                .ToList();

            return View(siparisler);
        }

        // Durum güncelleme (form ve işlemi ayrı yazacağım)
        [HttpGet]
        public IActionResult DurumGuncelle(int id)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            if (siparis == null)
                return NotFound();

            return View(siparis);
        }

        [HttpPost]
        public async Task<IActionResult> DurumGuncelle(int SiparisID, string SiparisDurum)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == SiparisID);
            if (siparis != null)
            {
                siparis.SiparisDurum = SiparisDurum;
                _context.SaveChanges();

                // Müşterinin mailini veritabanından alıyoruz
                string musteriEmail = siparis.Email; 

                if (!string.IsNullOrEmpty(musteriEmail))
                {
                    await _emailService.SiparisDurumuGuncelleMailGonder(musteriEmail, SiparisID, SiparisDurum);
                }
            }

            return RedirectToAction("Siparislerim");
        }

        //PARACEK 
        [HttpGet]
        public IActionResult ParaCek()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ParaCek(decimal miktar)
        {
            int saticiId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            var satici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID == saticiId && k.Rol == "Satici");

            if (satici == null || satici.Bakiye == null || satici.Bakiye < miktar)
            {
                ViewBag.Hata = "Yetersiz bakiye!";
                return View();
            }

            satici.Bakiye -= miktar;
            _context.SaveChanges();

            TempData["Mesaj"] = $"{miktar} ₺ başarıyla çekildi.";
            return RedirectToAction("Index");
        }

    }
}
