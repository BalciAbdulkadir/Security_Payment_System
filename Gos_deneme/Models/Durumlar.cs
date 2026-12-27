namespace Gos_deneme.Models
{
    // Durum değerleri veritabanında metin (nvarchar) olarak tutuluyor. Mevcut kayıtlarla uyumlu
    // kalmak için enum + şema değişikliği yerine, tüm değerler burada tek yerde sabit olarak toplandı.
    // Kodun hiçbir yerinde durum metni elle yazılmamalı; bu sabitler kullanılmalı.

    // Siparişin para durumu. Para akışı yalnızca bu değerlere göre ilerler:
    //
    //   Ödeme bekleniyor ─(kart + 2FA)─▶ Doğrulama bekleniyor ─(kod)─▶ Müşteri Onayı bekleniyor  [para sistemde]
    //        Müşteri Onayı bekleniyor ─(müşteri "Teslim Aldım")──────────▶ Ödeme Tamamlandı      [satıcıya geçti]
    //        Müşteri Onayı bekleniyor ─(müşteri şikayet)─────────────────▶ Anlaşmazlıkta         [para donduruldu]
    //        Anlaşmazlıkta ─(admin: satıcı haklı)─▶ Ödeme Tamamlandı
    //        Anlaşmazlıkta ─(admin: müşteri haklı)─▶ İade Edildi
    public static class OdemeDurumlari
    {
        public const string OdemeBekleniyor = "Ödeme bekleniyor";
        public const string DogrulamaBekleniyor = "Doğrulama bekleniyor";
        public const string MusteriOnayiBekleniyor = "Müşteri Onayı bekleniyor";
        public const string Anlasmazlikta = "Anlaşmazlıkta";
        public const string OdemeTamamlandi = "Ödeme Tamamlandı";
        public const string IadeEdildi = "İade Edildi";
    }

    // Siparişin kargo/teslimat durumu. Satıcı yalnızca SaticininSecebilecegi listesindekileri seçebilir;
    // Tamamlandı ve İptal Edildi'yi sadece sistem (escrow akışı) yazar.
    public static class SiparisDurumlari
    {
        public const string Hazirlaniyor = "Hazırlanıyor";
        public const string KargoyaVerildi = "Kargoya Verildi";
        public const string TeslimEdildi = "Teslim Edildi";
        public const string Tamamlandi = "Tamamlandı";
        public const string IptalEdildi = "İptal Edildi";

        public static readonly string[] SaticininSecebilecegi = { Hazirlaniyor, KargoyaVerildi, TeslimEdildi };
    }

    public static class AnlasmazlikDurumlari
    {
        public const string Beklemede = "Beklemede";
        public const string SaticiyaAktarildi = "Çözüldü - Satıcıya aktarıldı";
        public const string MusteriyeIadeEdildi = "Çözüldü - Müşteriye iade edildi";
    }
}
