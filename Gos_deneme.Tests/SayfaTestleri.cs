using System.Net;

namespace Gos_deneme.Tests;

// Her rolün sayfalarının hatasız render edildiğini doğrular (view'larda çalışma zamanı hatası yakalar).
public class SayfaTestleri : IClassFixture<UygulamaFabrikasi>
{
    private readonly UygulamaFabrikasi _app;

    public SayfaTestleri(UygulamaFabrikasi app)
    {
        _app = app;
        _app.VeritabaniniHazirla();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Privacy")]
    [InlineData("/Auth/GirisYap")]
    [InlineData("/Auth/KayitOl")]
    [InlineData("/Auth/SifremiUnuttum")]
    [InlineData("/Auth/KoduDogrula")]
    public async Task HerkeseAcikSayfalar(string adres)
    {
        var r = await _app.YeniTarayici().Client.GetAsync(adres);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Fact]
    public async Task AdminSayfalari()
    {
        // Bekleyen ödeme listesinde gerçekten bir kayıt olsun ki satır render'ı da test edilsin.
        var musteri = $"m-{Guid.NewGuid():N}@test.local";
        var satici = _app.YeniTarayici();
        var saticiEmail = $"s-{Guid.NewGuid():N}@test.local";
        await satici.KayitOl(saticiEmail, "Satici");
        await satici.GirisYap(saticiEmail);
        var m = _app.YeniTarayici();
        await m.KayitOl(musteri, "Musteri");
        await m.GirisYap(musteri);
        await satici.Post("/Satici/SiparisOlustur", new()
        {
            ["UrunAdi"] = "Kitap", ["OdemeTutar"] = "40", ["Email"] = musteri, ["SiparisTarih"] = "2026-12-20",
        }, "/Satici/SiparisOlustur");
        var id = _app.Db(db => db.Siparisler.Single(s => s.Email == musteri).SiparisID!.Value);
        await m.Post("/Musteri/SiparisEkle", new() { ["siparisID"] = id.ToString() }, "/Musteri/SiparisEkle");
        await m.Post("/Musteri/OdemeYap", new()
        {
            ["siparisID"] = id.ToString(), ["kartNo"] = "4111111111111111",
            ["sonKullanmaAy"] = "12", ["sonKullanmaTarih"] = (DateTime.Today.Year % 100 + 2).ToString("00"),
        }, "/Musteri/Index");
        await m.Post("/Musteri/DogrulamaKoduGir", new() { ["girilenKod"] = _app.Email.SonKod(musteri) }, "/Musteri/Index");

        var admin = _app.YeniTarayici();
        await admin.GirisYap("admin@test.local", "admin123");
        foreach (var adres in new[] { "/Admin/Index", "/Admin/Siparisler", "/Admin/KullaniciListesi",
                                      "/Admin/BekleyenOdemeler", "/Admin/Anlasmazliklar", "/Admin/TumSiparislerPdf",
                                      $"/Admin/SiparisPdf/{id}", "/Home/BilgiGuncelleme" })
        {
            var r = await admin.Client.GetAsync(adres);
            Assert.True(r.StatusCode == HttpStatusCode.OK, $"{adres} → {(int)r.StatusCode}");
        }

        var bekleyen = WebUtility.HtmlDecode(await (await admin.Client.GetAsync("/Admin/BekleyenOdemeler")).Content.ReadAsStringAsync());
        Assert.Contains("**** **** **** 1111", bekleyen);

        foreach (var adres in new[] { "/Musteri/Index", "/Musteri/OdemeBekleyenler", $"/Musteri/Detay/{id}",
                                      "/Musteri/SiparisEkle", "/Musteri/DogrulamaKoduGir", $"/Musteri/AnlasmazlikOlustur?siparisID={id}" })
        {
            var r = await m.Client.GetAsync(adres);
            Assert.True(r.StatusCode == HttpStatusCode.OK, $"{adres} → {(int)r.StatusCode}");
        }

        foreach (var adres in new[] { "/Satici/Index", "/Satici/SiparisOlustur", "/Satici/Siparislerim",
                                      $"/Satici/DurumGuncelle/{id}", "/Satici/ParaCek" })
        {
            var r = await satici.Client.GetAsync(adres);
            Assert.True(r.StatusCode == HttpStatusCode.OK, $"{adres} → {(int)r.StatusCode}");
        }
    }
}
