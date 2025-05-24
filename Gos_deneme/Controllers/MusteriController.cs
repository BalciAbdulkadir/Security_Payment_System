using Gos_deneme.Data;
using Gos_deneme.Helpers;
using Gos_deneme.Models;
using Gos_deneme.Models.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Linq;


namespace Gos_deneme.Controllers
{
    public class MusteriController : Controller
    {
        private readonly MyDbContext _context;

        public MusteriController(MyDbContext context)
        {
            _context = context;
        }

        // 🟢 Giriş sonrası ana panel
        public IActionResult Index()
        {
            var musteriId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            var siparisler = _context.Siparisler
                .Where(s => s.MusteriID == musteriId)
                .ToList();

            return View(siparisler);
        }

        // 🟢 Ödeme bekleyen siparişler
        public IActionResult OdemeBekleyenler()
        {
            var musteriId = int.Parse(HttpContext.Session.GetString("KullaniciID"));
            var bekleyenSiparisler = _context.Siparisler
                .Where(s => s.MusteriID == musteriId && s.OdemeDurumu == "Ödeme Bekleniyor")
                .ToList();

            return View(bekleyenSiparisler);
        }
        // 🟢 Sipariş detayları
        public IActionResult Detay(int id)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            var odeme = _context.Odemeler.FirstOrDefault(o => o.SiparisID == id);

            if (siparis == null)
                return NotFound();

            var model = new SiparisDetayViewModel
            {
                Siparis = siparis,
                OdemeTutar = odeme?.OdemeTutar ?? 0
            };

            return View(model);
        }

        //Üzerine sipariş alma
        [HttpGet]
        public IActionResult SiparisEkle()
        {
            return View();
        }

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

            if (siparis.MusteriID != null && siparis.MusteriID != 0)
            {
                ViewBag.Mesaj = "Bu sipariş zaten bir kullanıcıya ait.";
                return View();
            }

            siparis.MusteriID = musteriID;
            _context.SaveChanges();

            TempData["Mesaj"] = $"Sipariş (#{siparisID}) başarıyla hesabınıza eklendi.";
            return RedirectToAction("Index");
        }
        [HttpGet]
        public IActionResult OdemeYap(int id)
        {
            // Siparişe göre ödeme tutarını alıyoruz
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
            if (siparis == null)
            {
                return NotFound();
            }

            ViewBag.SiparisID = siparis.SiparisID;
            ViewBag.OdemeTutar = siparis.OdemeTutar;

            return View();
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult OdemeYap(int siparisID, string kartNo, string sonKullanmaTarih, string cvv)
        {
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == siparisID);
            if (siparis == null)
            {
                return NotFound();
            }

            var odeme = new Odemeler
            {
                SiparisID = siparisID,
                OdemeGun = DateTime.Now,
                OdemeTutar = siparis.OdemeTutar ?? 0,
                KartNo = SifrelemeHelper.Encrypt(kartNo),
                SonKullanmaTarihi = SifrelemeHelper.Encrypt(sonKullanmaTarih),
                CVV = SifrelemeHelper.Encrypt(cvv)
            };

            _context.Odemeler.Add(odeme);

            siparis.OdemeDurumu = "Admin Onayı bekleniyor";
            _context.SaveChanges();

            TempData["Mesaj"] = $"Sipariş #{siparisID} için ödeme başarıyla alındı. Admin onayı bekleniyor.";
            return RedirectToAction("Index");
        }

        //Anlaşmazlık
        [HttpGet]
        public IActionResult AnlasmazlikOlustur(int siparisID)
        {
            ViewBag.SiparisID = siparisID;
            return View();
        }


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

            TempData["Mesaj"] = $"Sipariş #{siparisID} için şikayetiniz alınmıştır.";
            return RedirectToAction("Index");
        }




    }

    
}