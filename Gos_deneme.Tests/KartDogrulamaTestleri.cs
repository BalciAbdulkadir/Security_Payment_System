using Gos_deneme.Helpers;

namespace Gos_deneme.Tests;

public class KartDogrulamaTestleri
{
    [Theory]
    [InlineData("4111111111111111", true)]    // Visa test numarası
    [InlineData("5555555555554444", true)]    // Mastercard test numarası
    [InlineData("4111111111111112", false)]   // Luhn bozuk
    [InlineData("1234", false)]               // çok kısa
    [InlineData("41111111111111111111", false)] // çok uzun
    public void KartNoGecerli_LuhnVeUzunluguKontrolEder(string no, bool beklenen) =>
        Assert.Equal(beklenen, KartDogrulama.KartNoGecerli(no));

    [Fact]
    public void SadeceRakamlar_BoslukVeTireleriAtar() =>
        Assert.Equal("4111111111111111", KartDogrulama.SadeceRakamlar("4111-1111 1111 1111"));

    [Fact]
    public void Maskele_SadeceSon4HaneyiGosterir() =>
        Assert.Equal("**** **** **** 1111", KartDogrulama.Maskele("4111111111111111"));

    [Theory]
    [InlineData("12", "26", "12/26")]   // ayın son gününe kadar geçerli
    [InlineData("01", "27", "01/27")]
    [InlineData("11", "26", null)]      // süresi geçmiş
    [InlineData("13", "27", null)]      // geçersiz ay
    [InlineData("00", "27", null)]
    [InlineData("ab", "27", null)]
    [InlineData("01", "99", null)]      // makul olmayan uzaklıkta yıl
    public void SonKullanmaTarihiDogrula(string ay, string yil, string? beklenen) =>
        Assert.Equal(beklenen, KartDogrulama.SonKullanmaTarihiDogrula(ay, yil, new DateTime(2026, 12, 20)));
}
