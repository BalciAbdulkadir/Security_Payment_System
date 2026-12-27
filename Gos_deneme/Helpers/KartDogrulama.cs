namespace Gos_deneme.Helpers
{
    // Ödeme formundaki kart bilgilerinin sunucu tarafında doğrulanması.
    // (Gerçek bir ödeme sağlayıcısı olmadığı için bu, sadece biçim kontrolüdür; kartın gerçekten
    // geçerli/limitli olduğunu söylemez.)
    public static class KartDogrulama
    {
        // Boşluk ve tireleri atıp sadece rakamları döndürür.
        public static string SadeceRakamlar(string? kartNo) =>
            new string((kartNo ?? string.Empty).Where(char.IsDigit).ToArray());

        // Kart numarası 12-19 hane olmalı ve Luhn (mod 10) kontrolünden geçmeli.
        public static bool KartNoGecerli(string rakamlar)
        {
            if (rakamlar.Length < 12 || rakamlar.Length > 19 || !rakamlar.All(char.IsDigit))
                return false;

            int toplam = 0;
            bool ikiyleCarp = false;
            for (int i = rakamlar.Length - 1; i >= 0; i--)
            {
                int d = rakamlar[i] - '0';
                if (ikiyleCarp)
                {
                    d *= 2;
                    if (d > 9) d -= 9;
                }
                toplam += d;
                ikiyleCarp = !ikiyleCarp;
            }
            return toplam % 10 == 0;
        }

        // Son kullanma ayı (01-12) ve yılı (iki haneli) geçerliyse ve kart bu ayın sonuna kadar
        // süresi dolmamışsa "MM/YY" biçiminde döndürür; değilse null.
        public static string? SonKullanmaTarihiDogrula(string? ay, string? yil, DateTime bugun)
        {
            if (!int.TryParse(ay, out var a) || a < 1 || a > 12)
                return null;
            if (!int.TryParse(yil, out var y) || y < 0 || y > 99)
                return null;

            var tamYil = 2000 + y;
            // Kart, son kullanma ayının son gününe kadar geçerlidir.
            var sonGecerliGun = new DateTime(tamYil, a, DateTime.DaysInMonth(tamYil, a));
            if (sonGecerliGun < bugun.Date || tamYil > bugun.Year + 20)
                return null;

            return $"{a:00}/{y:00}";
        }

        // Ekranda/veritabanında gösterilecek maskeli kart numarası (sadece son 4 hane).
        public static string Maskele(string rakamlar) =>
            "**** **** **** " + rakamlar[^4..];
    }
}
