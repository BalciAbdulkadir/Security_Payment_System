using Gos_deneme.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using Gos_deneme.Data;

namespace Gos_deneme.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly MyDbContext _context;

        public HomeController(ILogger<HomeController> logger, MyDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        //Güncelleme


        [HttpGet]
        public IActionResult BilgiGuncelleme()
        {
            var kullaniciID = HttpContext.Session.GetString("KullaniciID");
            if (string.IsNullOrEmpty(kullaniciID))
                return RedirectToAction("GirisYap", "Auth");

            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID.ToString() == kullaniciID);
            if (kullanici == null)
                return NotFound();

            var model = new BilgiGuncelleme
            {
                Ad = kullanici.Ad,
                Soyad = kullanici.Soyad,
                Email = kullanici.Email
            };

            return View(model);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult BilgiGuncelleme(BilgiGuncelleme model)
        {
            var kullaniciID = HttpContext.Session.GetString("KullaniciID");
            if (string.IsNullOrEmpty(kullaniciID))
                return RedirectToAction("GirisYap", "Auth");

            var kullanici = _context.Kullaniciler.FirstOrDefault(k => k.KullaniciID.ToString() == kullaniciID);
            if (kullanici == null)
                return NotFound();

            kullanici.Ad = model.Ad;
            kullanici.Soyad = model.Soyad;
            kullanici.Email = model.Email;

            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                var passwordHasher = new PasswordHasher<Kullaniciler>();
                kullanici.Password = passwordHasher.HashPassword(kullanici, model.NewPassword);
            }

            _context.SaveChanges();

            ViewBag.Mesaj = "Bilgileriniz baþarýyla güncellendi.";
            return View(model);
        }

    }
}
