using Gos_deneme.Helpers;

namespace Gos_deneme.Tests;

public class SifrelemeHelperTestleri
{
    private readonly SifrelemeHelper _helper = new(Convert.ToBase64String(Enumerable.Range(1, 16).Select(i => (byte)i).ToArray()));

    [Fact]
    public void SifrelenenMetinGeriCozulur() =>
        Assert.Equal("12/27", _helper.Decrypt(_helper.Encrypt("12/27")));

    [Fact]
    public void AyniMetinHerSeferindeFarkliSifrelenir() =>
        Assert.NotEqual(_helper.Encrypt("12/27"), _helper.Encrypt("12/27"));

    [Theory]
    [InlineData("")]
    [InlineData("AAAA")] // 3 byte, 16 değil
    public void GecersizAnahtarReddedilir(string anahtar) =>
        Assert.Throws<ArgumentException>(() => new SifrelemeHelper(anahtar));
}
