using System.Net;
using Gos_deneme.Models;
using Microsoft.AspNetCore.Identity;

namespace Gos_deneme.Tests;

// Kapatılan güvenlik açıklarının geri gelmediğini doğrulayan uçtan uca testler.
public class GuvenlikTestleri : IClassFixture<UygulamaFabrikasi>
{
    private readonly UygulamaFabrikasi _app;

    public GuvenlikTestleri(UygulamaFabrikasi app)
    {
        _app = app;
        _app.VeritabaniniHazirla();
    }

    private static string Eposta(string onEk) => $"{onEk}-{Guid.NewGuid():N}@test.local";

    [Theory]
    [InlineData("/Admin/KullaniciListesi")]
    [InlineData("/Admin/TumSiparislerPdf")]
    [InlineData("/Satici/Index")]
    [InlineData("/Musteri/Index")]
    public async Task GirisYapmamisKullanici_PanellereErisemez(string adres)
    {
        var r = await _app.YeniTarayici().Client.GetAsync(adres);
        Assert.StartsWith("https://localhost/Auth/GirisYap", r.Yonlendirme());
    }

    [Theory]
    [InlineData("/Admin/KullaniciListesi")]
    [InlineData("/Satici/ParaCek")]
    public async Task Musteri_BaskaRolunPaneline403Alir(string adres)
    {
        var t = _app.YeniTarayici();
        var email = Eposta("musteri");
        await t.KayitOl(email, "Musteri");
        await t.GirisYap(email);

        var r = await t.Client.GetAsync(adres);
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task KayittaAdminRoluSecilemez()
    {
        var t = _app.YeniTarayici();
        var email = Eposta("sahte-admin");
        await t.KayitOl(email, "Admin");

        Assert.False(_app.Db(db => db.Kullaniciler.Any(k => k.Email == email)));
    }

    [Fact]
    public async Task KayittaBakiyeVeIdGonderilemez()
    {
        var t = _app.YeniTarayici();
        var email = Eposta("zengin");
        await t.KayitOl(email, "Satici", ekstra: new() { ["Bakiye"] = "1000000", ["KullaniciID"] = "1" });

        var k = _app.Db(db => db.Kullaniciler.Single(x => x.Email == email));
        Assert.Equal(0m, k.Bakiye);
        Assert.NotEqual(1, k.KullaniciID);
        Assert.Equal(k.KullaniciID, k.SaticiID);
    }

    [Fact]
    public async Task AyniEpostaylaIkinciKayitYapilamaz()
    {
        var email = Eposta("cift");
        await _app.YeniTarayici().KayitOl(email, "Musteri");
        await _app.YeniTarayici().KayitOl(email, "Satici");

        Assert.Equal(1, _app.Db(db => db.Kullaniciler.Count(k => k.Email == email)));
    }

    [Fact]
    public async Task GirisHataMesaji_EpostaninKayitliOlupOlmadiginiSoylemez()
    {
        var email = Eposta("var");
        await _app.YeniTarayici().KayitOl(email, "Musteri");

        // Razor Türkçe karakterleri HTML entity olarak yazar; karşılaştırmadan önce çözülür.
        var yanlisSifre = WebUtility.HtmlDecode(await (await _app.YeniTarayici().GirisYap(email, "yanlis!!")).Content.ReadAsStringAsync());
        var olmayan = WebUtility.HtmlDecode(await (await _app.YeniTarayici().GirisYap(Eposta("yok"), "yanlis!!")).Content.ReadAsStringAsync());

        Assert.Contains("E-posta veya şifre hatalı.", yanlisSifre);
        Assert.Contains("E-posta veya şifre hatalı.", olmayan);
    }

    [Fact]
    public async Task GirisCsrfTokenOlmadanReddedilir()
    {
        var t = _app.YeniTarayici();
        var r = await t.Client.PostAsync("/Auth/GirisYap",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["email"] = "admin@test.local", ["sifre"] = "admin123" }));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task SifreSifirlama_KodGirilmedenYeniSifreBelirlenemez()
    {
        var kurban = Eposta("kurban");
        await _app.YeniTarayici().KayitOl(kurban, "Musteri");
        var eskiHash = _app.Db(db => db.Kullaniciler.Single(k => k.Email == kurban).Password);

        var saldirgan = _app.YeniTarayici();
        await saldirgan.Post("/Auth/SifremiUnuttum", new() { ["email"] = kurban }, "/Auth/SifremiUnuttum");
        // Kod adımını atlayıp doğrudan yeni şifre gönderiyor:
        var r = await saldirgan.Post("/Auth/YeniSifre", new() { ["yeniSifre"] = "ele-gecirdim" });

        Assert.Equal("/Auth/SifremiUnuttum", r.Yonlendirme());
        Assert.Equal(eskiHash, _app.Db(db => db.Kullaniciler.Single(k => k.Email == kurban).Password));
    }

    [Fact]
    public async Task SifreSifirlama_DogruKodlaCalisir_YanlisKodBesDenemedeKilitlenir()
    {
        var email = Eposta("unutkan");
        await _app.YeniTarayici().KayitOl(email, "Musteri");

        // 5 yanlış denemeden sonra doğru kod da kabul edilmez.
        var t = _app.YeniTarayici();
        await t.Post("/Auth/SifremiUnuttum", new() { ["email"] = email }, "/Auth/SifremiUnuttum");
        var kod = _app.Email.SonKod(email);
        for (int i = 0; i < 5; i++)
            await t.Post("/Auth/KoduDogrula", new() { ["kod"] = "000000" });
        var kilitli = await t.Post("/Auth/KoduDogrula", new() { ["kod"] = kod });
        Assert.Equal("/Auth/SifremiUnuttum", kilitli.Yonlendirme());

        // Yeni istekle doğru kod çalışır ve şifre değişir.
        await t.Post("/Auth/SifremiUnuttum", new() { ["email"] = email }, "/Auth/SifremiUnuttum");
        kod = _app.Email.SonKod(email);
        var dogru = await t.Post("/Auth/KoduDogrula", new() { ["kod"] = kod });
        Assert.Equal("/Auth/YeniSifre", dogru.Yonlendirme());
        await t.Post("/Auth/YeniSifre", new() { ["yeniSifre"] = "yepyeni123" });

        var giris = await _app.YeniTarayici().GirisYap(email, "yepyeni123");
        Assert.Equal("/Musteri", giris.Yonlendirme());
    }

    [Fact]
    public async Task ParaCek_NegatifTutarBakiyeyiArttirmaz()
    {
        var t = _app.YeniTarayici();
        var email = Eposta("satici");
        await t.KayitOl(email, "Satici");
        await t.GirisYap(email);

        await t.Post("/Satici/ParaCek", new() { ["miktar"] = "-5000" }, "/Satici/ParaCek");

        Assert.Equal(0m, _app.Db(db => db.Kullaniciler.Single(k => k.Email == email).Bakiye));
    }

    [Fact]
    public async Task GuvenlikBasliklariGonderilir()
    {
        var r = await _app.YeniTarayici().Client.GetAsync("/Auth/GirisYap");
        Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", r.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task Giris_DisAdreseYonlendirmez()
    {
        var t = _app.YeniTarayici();
        var email = Eposta("yonlendir");
        await t.KayitOl(email, "Musteri");
        var r = await t.Post("/Auth/GirisYap?returnUrl=https://kotu.site/", new() { ["email"] = email, ["sifre"] = "sifre123" });
        Assert.Equal("/Musteri", r.Yonlendirme());
    }

    [Fact]
    public async Task Cikistan_SonraPanelErisilemez()
    {
        var t = _app.YeniTarayici();
        var email = Eposta("cikan");
        await t.KayitOl(email, "Musteri");
        await t.GirisYap(email);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await t.Client.GetAsync("/Musteri/Index")).StatusCode);

        await t.Post("/Auth/CikisYap", new(), "/Musteri/Index");
        Assert.StartsWith("https://localhost/Auth/GirisYap", (await t.Client.GetAsync("/Musteri/Index")).Yonlendirme());
    }

    [Fact]
    public async Task CikisGetIleYapilamaz()
    {
        var r = await _app.YeniTarayici().Client.GetAsync("/Auth/CikisYap");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, r.StatusCode);
    }
}
