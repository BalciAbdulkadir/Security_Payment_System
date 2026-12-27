using System.Net;
using System.Text.RegularExpressions;
using Gos_deneme.Data;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gos_deneme.Tests;

// Gerçek SMTP'ye gitmeden gönderilen e-postaları toplayan sahte servis.
public class SahteEmailService : EmailService
{
    public List<(string Kime, string Konu, string Icerik)> Gonderilenler { get; } = new();

    public SahteEmailService(IConfiguration configuration) : base(configuration) { }

    public override Task SendEmailAsync(string toEmail, string subject, string body)
    {
        lock (Gonderilenler) Gonderilenler.Add((toEmail, subject, body));
        return Task.CompletedTask;
    }

    // Belirli bir adrese giden son e-postadaki 6 haneli kodu bulur.
    public string SonKod(string kime)
    {
        lock (Gonderilenler)
        {
            var mail = Gonderilenler.Last(m => m.Kime == kime);
            return Regex.Match(mail.Icerik, @"\b\d{6}\b").Value;
        }
    }
}

// Uygulamayı bellek içi SQLite veritabanı ve sahte e-posta servisiyle ayağa kaldırır.
public class UygulamaFabrikasi : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _baglanti = new("DataSource=:memory:");

    public SahteEmailService Email => (SahteEmailService)Services.GetRequiredService<EmailService>();

    public UygulamaFabrikasi()
    {
        _baglanti.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AppSettings:EncryptionKey"] = Convert.ToBase64String(new byte[16]),
                ["AppSettings:SiteUrl"] = "https://test.local",
                ["Email:FromAddress"] = "test@test.local",
                ["Email:AppPassword"] = "x",
                ["RateLimit:PermitLimit"] = "100000",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<MyDbContext>>();
            services.RemoveAll<MyDbContext>();
            services.AddDbContext<MyDbContext>(o => o.UseSqlite(_baglanti));

            services.RemoveAll<EmailService>();
            services.AddSingleton<EmailService, SahteEmailService>();
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        // Session çerezi "Secure" olduğu için istemci https üzerinden konuşmalı.
        client.BaseAddress = new Uri("https://localhost");
    }

    public void VeritabaniniHazirla()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        db.Database.EnsureCreated();
        if (!db.Kullaniciler.Any(k => k.Rol == "Admin"))
        {
            var admin = new Kullaniciler { Email = "admin@test.local", Rol = "Admin", Ad = "Ad", Soyad = "Min", Bakiye = 0 };
            admin.Password = new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), "admin123");
            db.Kullaniciler.Add(admin);
            db.SaveChanges();
        }
    }

    public T Db<T>(Func<MyDbContext, T> sorgu)
    {
        using var scope = Services.CreateScope();
        return sorgu(scope.ServiceProvider.GetRequiredService<MyDbContext>());
    }

    // Yönlendirmeleri takip etmeyen, kendi çerezlerini tutan yeni bir "tarayıcı".
    public Tarayici YeniTarayici() =>
        new(CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        }));

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _baglanti.Dispose();
    }
}

// Form gönderirken CSRF token'ını otomatik alan küçük yardımcı.
public class Tarayici
{
    public HttpClient Client { get; }

    public Tarayici(HttpClient client) => Client = client;

    private static readonly Regex TokenRegex =
        new(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""", RegexOptions.Compiled);

    public async Task<string> TokenAl(string sayfa = "/Auth/GirisYap")
    {
        var html = await Client.GetStringAsync(sayfa);
        var m = TokenRegex.Match(html);
        Assert.True(m.Success, $"{sayfa} sayfasında CSRF token bulunamadı.");
        return m.Groups[1].Value;
    }

    public async Task<HttpResponseMessage> Post(string adres, Dictionary<string, string> alanlar, string tokenSayfasi = "/Auth/GirisYap")
    {
        var form = new Dictionary<string, string>(alanlar)
        {
            ["__RequestVerificationToken"] = await TokenAl(tokenSayfasi)
        };
        return await Client.PostAsync(adres, new FormUrlEncodedContent(form));
    }

    public async Task<HttpResponseMessage> KayitOl(string email, string rol, string sifre = "sifre123", Dictionary<string, string>? ekstra = null)
    {
        var alanlar = new Dictionary<string, string>
        {
            ["KullaniciAdi"] = email.Split('@')[0],
            ["Email"] = email,
            ["Password"] = sifre,
            ["Ad"] = "Test",
            ["Soyad"] = "Kullanici",
            ["Rol"] = rol,
        };
        if (ekstra != null)
            foreach (var kv in ekstra) alanlar[kv.Key] = kv.Value;
        return await Post("/Auth/KayitOl", alanlar, "/Auth/KayitOl");
    }

    public async Task<HttpResponseMessage> GirisYap(string email, string sifre = "sifre123") =>
        await Post("/Auth/GirisYap", new() { ["email"] = email, ["sifre"] = sifre });
}

public static class HttpUzantilari
{
    public static string? Yonlendirme(this HttpResponseMessage r) =>
        r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found or HttpStatusCode.SeeOther
            ? r.Headers.Location?.OriginalString
            : null;
}
