using Gos_deneme.Models;

namespace Gos_deneme.Tests;

// Sipariş → ödeme → 2FA → teslim onayı / anlaşmazlık akışının uçtan uca testleri.
public class EscrowAkisTestleri : IClassFixture<UygulamaFabrikasi>
{
    private readonly UygulamaFabrikasi _app;

    public EscrowAkisTestleri(UygulamaFabrikasi app)
    {
        _app = app;
        _app.VeritabaniniHazirla();
    }

    private static string Eposta(string onEk) => $"{onEk}-{Guid.NewGuid():N}@test.local";

    private record Senaryo(Tarayici Satici, string SaticiEmail, Tarayici Musteri, string MusteriEmail, int SiparisID);

    // Satıcı 100 TL'lik sipariş açar, müşteri siparişi hesabına ekler.
    private async Task<Senaryo> SiparisHazirla(decimal tutar = 100m)
    {
        var saticiEmail = Eposta("satici");
        var satici = _app.YeniTarayici();
        await satici.KayitOl(saticiEmail, "Satici");
        await satici.GirisYap(saticiEmail);

        var musteriEmail = Eposta("musteri");
        var musteri = _app.YeniTarayici();
        await musteri.KayitOl(musteriEmail, "Musteri");
        await musteri.GirisYap(musteriEmail);

        await satici.Post("/Satici/SiparisOlustur", new()
        {
            ["UrunAdi"] = "Kulaklık",
            ["OdemeTutar"] = tutar.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Email"] = musteriEmail,
            ["SiparisTarih"] = "2026-12-20",
        }, "/Satici/SiparisOlustur");

        var siparisId = _app.Db(db => db.Siparisler.Single(s => s.Email == musteriEmail).SiparisID!.Value);
        await musteri.Post("/Musteri/SiparisEkle", new() { ["siparisID"] = siparisId.ToString() }, "/Musteri/SiparisEkle");

        return new Senaryo(satici, saticiEmail, musteri, musteriEmail, siparisId);
    }

    private async Task OdemeYapVeDogrula(Senaryo s)
    {
        await s.Musteri.Post("/Musteri/OdemeYap", new()
        {
            ["siparisID"] = s.SiparisID.ToString(),
            ["kartNo"] = "4111 1111 1111 1111",
            ["sonKullanmaAy"] = "12",
            ["sonKullanmaTarih"] = (DateTime.Today.Year % 100 + 2).ToString("00"),
            ["cvv"] = "123",
        }, "/Musteri/Index");

        var kod = _app.Email.SonKod(s.MusteriEmail);
        await s.Musteri.Post("/Musteri/DogrulamaKoduGir", new() { ["girilenKod"] = kod }, "/Musteri/Index");
    }

    private Siparisler Siparis(int id) => _app.Db(db => db.Siparisler.Single(s => s.SiparisID == id));
    private decimal Bakiye(string email) => _app.Db(db => db.Kullaniciler.Single(k => k.Email == email).Bakiye ?? 0);

    [Fact]
    public async Task TamAkis_ParaKomisyonDusulerekSaticiyaGecer_IkinciOnayParaYazmaz()
    {
        var s = await SiparisHazirla(100m);
        await OdemeYapVeDogrula(s);
        Assert.Equal(OdemeDurumlari.MusteriOnayiBekleniyor, Siparis(s.SiparisID).OdemeDurumu);

        var adminOnce = Bakiye("admin@test.local");
        await s.Musteri.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Musteri/Index");
        await s.Musteri.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Musteri/Index");

        Assert.Equal(98m, Bakiye(s.SaticiEmail));
        Assert.Equal(adminOnce + 2m, Bakiye("admin@test.local"));
        var siparis = Siparis(s.SiparisID);
        Assert.True(siparis.MusteriOnay);
        Assert.Equal(OdemeDurumlari.OdemeTamamlandi, siparis.OdemeDurumu);
    }

    [Fact]
    public async Task OdemesiYapilmamisSiparisOnaylanamaz()
    {
        var s = await SiparisHazirla();
        await s.Musteri.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Musteri/Index");

        Assert.Equal(0m, Bakiye(s.SaticiEmail));
        Assert.False(Siparis(s.SiparisID).MusteriOnay);
    }

    [Fact]
    public async Task Satici_KendiSiparisiniOnaylayamaz()
    {
        var s = await SiparisHazirla();
        await OdemeYapVeDogrula(s);

        // Satıcı oturumuyla müşteri endpoint'i: rol filtresi 403 döner.
        var r = await s.Satici.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Satici/Index");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal(0m, Bakiye(s.SaticiEmail));
    }

    [Fact]
    public async Task BaskaMusteri_SiparisiOnaylayamazVeGoremez()
    {
        var s = await SiparisHazirla();
        await OdemeYapVeDogrula(s);

        var yabanci = _app.YeniTarayici();
        var email = Eposta("yabanci");
        await yabanci.KayitOl(email, "Musteri");
        await yabanci.GirisYap(email);

        var detay = await yabanci.Client.GetAsync($"/Musteri/Detay/{s.SiparisID}");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, detay.StatusCode);

        await yabanci.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Musteri/Index");
        Assert.Equal(0m, Bakiye(s.SaticiEmail));
    }

    [Fact]
    public async Task SiparisEkle_EpostasiEslesmeyenMusteriSiparisiSahiplenemez()
    {
        var saticiEmail = Eposta("satici");
        var satici = _app.YeniTarayici();
        await satici.KayitOl(saticiEmail, "Satici");
        await satici.GirisYap(saticiEmail);
        var hedefEmail = Eposta("hedef");
        await satici.Post("/Satici/SiparisOlustur", new()
        {
            ["UrunAdi"] = "Telefon", ["OdemeTutar"] = "500", ["Email"] = hedefEmail, ["SiparisTarih"] = "2026-12-20",
        }, "/Satici/SiparisOlustur");
        var siparisId = _app.Db(db => db.Siparisler.Single(s => s.Email == hedefEmail).SiparisID!.Value);

        var saldirgan = _app.YeniTarayici();
        var saldirganEmail = Eposta("saldirgan");
        await saldirgan.KayitOl(saldirganEmail, "Musteri");
        await saldirgan.GirisYap(saldirganEmail);
        await saldirgan.Post("/Musteri/SiparisEkle", new() { ["siparisID"] = siparisId.ToString() }, "/Musteri/SiparisEkle");

        Assert.Null(Siparis(siparisId).MusteriID);
    }

    [Fact]
    public async Task OdemeKodu_SaticininDegilMusterininEpostasinaGider_CvvSaklanmaz()
    {
        var s = await SiparisHazirla();
        await OdemeYapVeDogrula(s);

        Assert.Contains(_app.Email.Gonderilenler, m => m.Kime == s.MusteriEmail && m.Konu.Contains("Doğrulama Kodu"));
        Assert.DoesNotContain(_app.Email.Gonderilenler, m => m.Kime == s.SaticiEmail && m.Konu.Contains("Doğrulama Kodu"));

        var odeme = _app.Db(db => db.Odemeler.Single(o => o.SiparisID == s.SiparisID));
        Assert.Null(odeme.CVV);
        Assert.Equal("**** **** **** 1111", odeme.KartNo);
    }

    [Fact]
    public async Task SatıcıSiparisOlustururkenMusteriOnayiGonderemez()
    {
        var saticiEmail = Eposta("satici");
        var satici = _app.YeniTarayici();
        await satici.KayitOl(saticiEmail, "Satici");
        await satici.GirisYap(saticiEmail);
        var hedefEmail = Eposta("hedef");
        await satici.Post("/Satici/SiparisOlustur", new()
        {
            ["UrunAdi"] = "X", ["OdemeTutar"] = "50", ["Email"] = hedefEmail, ["SiparisTarih"] = "2026-12-20",
            ["MusteriOnay"] = "true", ["OdemeDurumu"] = OdemeDurumlari.MusteriOnayiBekleniyor,
        }, "/Satici/SiparisOlustur");

        var siparis = _app.Db(db => db.Siparisler.Single(x => x.Email == hedefEmail));
        Assert.False(siparis.MusteriOnay);
        Assert.Equal(OdemeDurumlari.OdemeBekleniyor, siparis.OdemeDurumu);
    }

    [Fact]
    public async Task Anlasmazlik_ParayiDondurur_AdminIadeEdince_SaticiyaHicbirSeyGecmez()
    {
        var s = await SiparisHazirla(100m);
        await OdemeYapVeDogrula(s);

        await s.Musteri.Post("/Musteri/AnlasmazlikOlustur",
            new() { ["siparisID"] = s.SiparisID.ToString(), ["neden"] = "Ürün kırık geldi" }, "/Musteri/Index");
        Assert.Equal(OdemeDurumlari.Anlasmazlikta, Siparis(s.SiparisID).OdemeDurumu);

        // Para donmuşken müşteri onayı bile parayı aktarmaz.
        await s.Musteri.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Musteri/Index");
        Assert.Equal(0m, Bakiye(s.SaticiEmail));

        var admin = _app.YeniTarayici();
        await admin.GirisYap("admin@test.local", "admin123");
        var anlasmazlikId = _app.Db(db => db.Anlasmazliklar.Single(a => a.SiparisID == s.SiparisID).AnlasmazlikID);
        await admin.Post("/Admin/AnlasmazlikSonuclandir",
            new() { ["id"] = anlasmazlikId.ToString(), ["karar"] = "Iade" }, "/Admin/Anlasmazliklar");

        Assert.Equal(OdemeDurumlari.IadeEdildi, Siparis(s.SiparisID).OdemeDurumu);
        Assert.Contains(_app.Email.Gonderilenler, m => m.Kime == s.SaticiEmail && m.Konu.Contains("şikayet açıldı"));
        Assert.Contains(_app.Email.Gonderilenler, m => m.Kime == s.MusteriEmail && m.Konu.Contains("şikayet sonuçlandı"));
        Assert.Contains(_app.Email.Gonderilenler, m => m.Kime == s.SaticiEmail && m.Konu.Contains("şikayet sonuçlandı"));
        Assert.Equal(0m, Bakiye(s.SaticiEmail));
        Assert.Equal(AnlasmazlikDurumlari.MusteriyeIadeEdildi,
            _app.Db(db => db.Anlasmazliklar.Single(a => a.AnlasmazlikID == anlasmazlikId).AnlasmazlikDurumu));

        // Sonuçlanmış anlaşmazlık ikinci kez (satıcı lehine) karara bağlanamaz.
        // (Sayfada artık karar formu olmadığı için token başka sayfadan alınır.)
        await admin.Post("/Admin/AnlasmazlikSonuclandir",
            new() { ["id"] = anlasmazlikId.ToString(), ["karar"] = "Saticiya" }, "/Admin/Index");
        Assert.Equal(0m, Bakiye(s.SaticiEmail));
    }

    [Fact]
    public async Task Anlasmazlik_AdminSaticiyaAktarirsa_ParaKomisyonDusulerekGecer()
    {
        var s = await SiparisHazirla(200m);
        await OdemeYapVeDogrula(s);
        await s.Musteri.Post("/Musteri/AnlasmazlikOlustur",
            new() { ["siparisID"] = s.SiparisID.ToString(), ["neden"] = "Geç geldi" }, "/Musteri/Index");

        var admin = _app.YeniTarayici();
        await admin.GirisYap("admin@test.local", "admin123");
        var anlasmazlikId = _app.Db(db => db.Anlasmazliklar.Single(a => a.SiparisID == s.SiparisID).AnlasmazlikID);
        await admin.Post("/Admin/AnlasmazlikSonuclandir",
            new() { ["id"] = anlasmazlikId.ToString(), ["karar"] = "Saticiya" }, "/Admin/Anlasmazliklar");

        Assert.Equal(196m, Bakiye(s.SaticiEmail));
        Assert.Equal(OdemeDurumlari.OdemeTamamlandi, Siparis(s.SiparisID).OdemeDurumu);
    }

    [Fact]
    public async Task ParaCek_BakiyeKadarCekilir_FazlasiReddedilir()
    {
        var s = await SiparisHazirla(100m);
        await OdemeYapVeDogrula(s);
        await s.Musteri.Post("/Musteri/MusteriOnayla", new() { ["siparisId"] = s.SiparisID.ToString() }, "/Musteri/Index");

        await s.Satici.Post("/Satici/ParaCek", new() { ["miktar"] = "99" }, "/Satici/ParaCek");
        Assert.Equal(98m, Bakiye(s.SaticiEmail));

        await s.Satici.Post("/Satici/ParaCek", new() { ["miktar"] = "50.5" }, "/Satici/ParaCek");
        Assert.Equal(47.5m, Bakiye(s.SaticiEmail));
    }

    [Fact]
    public async Task YanlisOdemeKodu_BesDenemedenSonraKilitlenir()
    {
        var s = await SiparisHazirla();
        await s.Musteri.Post("/Musteri/OdemeYap", new()
        {
            ["siparisID"] = s.SiparisID.ToString(),
            ["kartNo"] = "4111111111111111",
            ["sonKullanmaAy"] = "12",
            ["sonKullanmaTarih"] = (DateTime.Today.Year % 100 + 2).ToString("00"),
        }, "/Musteri/Index");
        var kod = _app.Email.SonKod(s.MusteriEmail);

        for (int i = 0; i < 5; i++)
            await s.Musteri.Post("/Musteri/DogrulamaKoduGir", new() { ["girilenKod"] = "000000" }, "/Musteri/Index");
        await s.Musteri.Post("/Musteri/DogrulamaKoduGir", new() { ["girilenKod"] = kod }, "/Musteri/Index");

        Assert.Equal(OdemeDurumlari.DogrulamaBekleniyor, Siparis(s.SiparisID).OdemeDurumu);
    }

    [Fact]
    public async Task LuhnHataliKartlaOdemeYapilamaz()
    {
        var s = await SiparisHazirla();
        await s.Musteri.Post("/Musteri/OdemeYap", new()
        {
            ["siparisID"] = s.SiparisID.ToString(),
            ["kartNo"] = "4111111111111112",
            ["sonKullanmaAy"] = "12",
            ["sonKullanmaTarih"] = (DateTime.Today.Year % 100 + 2).ToString("00"),
        }, "/Musteri/Index");

        Assert.Equal(OdemeDurumlari.OdemeBekleniyor, Siparis(s.SiparisID).OdemeDurumu);
        Assert.False(_app.Db(db => db.Odemeler.Any(o => o.SiparisID == s.SiparisID)));
    }

    [Fact]
    public async Task AdminPaneli_EmanettekiParayiGosterir()
    {
        var s = await SiparisHazirla(100m);
        await OdemeYapVeDogrula(s);

        var admin = _app.YeniTarayici();
        await admin.GirisYap("admin@test.local", "admin123");
        var r = await admin.Client.GetAsync("/Admin/Index");

        Assert.Equal(System.Net.HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Emanetteki Para", System.Net.WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
    }
}
