using Gos_deneme.Data;
using Gos_deneme.Models;
using Microsoft.AspNetCore.Mvc;
using Gos_deneme.Services;

public class AdminController : Controller
{
    private readonly MyDbContext _context;
    private readonly PdfService _pdfService;

    public AdminController(MyDbContext context, PdfService pdfService)
    {
        _context = context;
        _pdfService = pdfService;
    }

    public IActionResult Index()
    {
        var bekleyenOdemeSayisi = _context.Siparisler.Count(s => s.OdemeDurumu == " Admin Onayı bekleniyor");
        var toplamSiparis = _context.Siparisler.Count();
        var toplamKullanici = _context.Kullaniciler.Count();

        ViewBag.BekleyenOdeme = bekleyenOdemeSayisi;
        ViewBag.SiparisSayisi = toplamSiparis;
        ViewBag.KullaniciSayisi = toplamKullanici;

        return View();

    }
    // Tüm siparişleri listele
    public IActionResult Siparisler()
    {
        var siparisler = _context.Siparisler.ToList();
        return View(siparisler);
    }
    //Kullanıcıları listele
    public IActionResult KullaniciListesi()
    {
        var kullanicilar = _context.Kullaniciler.ToList(); // Kullanicilar senin kullanıcı tablon
        return View(kullanicilar);
    }


    // 🟡 Onay bekleyen ödemeleri listele
    public IActionResult BekleyenOdemeler()
    {
        var liste = _context.Odemeler
            .Join(_context.Siparisler,
                  o => o.SiparisID,
                  s => s.SiparisID,
                  (o, s) => new { odeme = o, siparis = s })
            .Where(x => x.siparis.OdemeDurumu == "Admin Onayı bekleniyor")

            .ToList();

        return View(liste);
    }

    // ✅ Ödemeyi onayla
    public IActionResult Onayla(int siparisID)
    {
        
            var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == siparisID);
            if (siparis == null)
            {
                TempData["Hata"] = "Sipariş bulunamadı.";
                return RedirectToAction("BekleyenOdemeler");
            }

            siparis.OdemeDurumu = "Ödendi Onaylandı";

            // 🔐 Satıcıya tutar aktarımı
            if (siparis.SaticiID != null)
            {
                var satici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID == siparis.SaticiID);
                var admin = _context.Kullaniciler.FirstOrDefault(k => k.Rol == "Admin");
            if (satici != null)
                {
                    satici.Bakiye = (satici.Bakiye ?? 0) + (siparis.OdemeTutar-siparis.OdemeTutar/100*2); 
                    admin.Bakiye = (admin.Bakiye ?? 0) + (siparis.OdemeTutar / 100 * 2); // Admin komisyonu %2
            }
            }

            // 🔁 TEK SaveChanges
            _context.SaveChanges();

            TempData["Mesaj"] = $"Sipariş #{siparisID} onaylandı ve tutar satıcıya aktarıldı.";
            return RedirectToAction("BekleyenOdemeler");
        
    }
    public IActionResult Anlasmazliklar()
    {
        var liste = _context.Anlasmazliklar
            .Join(_context.Siparisler,
                  a => a.SiparisID,
                  s => s.SiparisID,
                  (a, s) => new
                  {
                      a.AnlasmazlikID,
                      a.SiparisID,
                      s.SaticiID,
                      s.MusteriID,
                      a.AnlasmazlikTarih,
                      a.AnlasmazlikNedeni,
                      a.AnlasmazlikDurumu
                  })
            .OrderByDescending(x => x.AnlasmazlikTarih)
            .ToList();

        return View(liste);
    }
public IActionResult AnlasmazlikCoz(int id)
{
    var kayit = _context.Anlasmazliklar.FirstOrDefault(a => a.AnlasmazlikID == id);
    if (kayit != null)
    {
        kayit.AnlasmazlikDurumu = "Çözüldü";
        _context.SaveChanges();
        TempData["Mesaj"] = $"Anlaşmazlık #{id} çözüldü olarak işaretlendi.";
    }

    return RedirectToAction("Anlasmazliklar");
}
    //Raporlama PDF
    public IActionResult SiparisPdf(int id)
    {
        var siparis = _context.Siparisler.FirstOrDefault(s => s.SiparisID == id);
        if (siparis == null) return NotFound();

        // Sipariş satırlarını veritabanından çekiyoruz (örnek)
        var satirlar = _context.Siparisler
                      .Where(d => d.SiparisID == id)
                      .Select(d => new SiparisSatiri
                      {
                          SiparisID = d.SiparisID,
                          MusteriID = d.MusteriID,
                          SaticiID = d.SaticiID,
                          UrunAdi = d.UrunAdi,
                          SiparisDurum = d.SiparisDurum,
                          SiparisTarihi= d.SiparisTarih.ToString("dd/MM/yyyy"),
                          Fiyat = d.OdemeTutar
                      }).ToList();

        string baslik = $"Sipariş #{siparis.SiparisID} Raporu";

        byte[] pdfBytes = _pdfService.PdfOlustur(baslik, satirlar);

        return File(pdfBytes, "application/pdf", $"siparis_{siparis.SiparisID}.pdf");
    }
    public IActionResult TumSiparislerPdf()
    {
        var siparisler = _context.Siparisler.Select(s => new SiparisGenelSatiri
        {
            SiparisID = s.SiparisID,
            MusteriID = s.MusteriID,
            SaticiID = s.SaticiID,
            SiparisDurumu = s.SiparisDurum,
            OdemeDurumu = s.OdemeDurumu,
            OdemeTutar = s.OdemeTutar ?? 0m
        }).ToList();

        string baslik = "Tüm Siparişler Raporu";

        byte[] pdfBytes = _pdfService.TumSiparislerPdfOlustur(baslik, siparisler);

        return File(pdfBytes, "application/pdf", "tum_siparisler_raporu.pdf");
    }


}


