using Gos_deneme.Data;
using Gos_deneme.Models;
using Microsoft.EntityFrameworkCore;

namespace Gos_deneme.Services
{
    // Siparişin ödeme durumları. Para akışı yalnızca bu değerlere göre ilerler:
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

    // Sistemde bekleyen paranın satıcıya aktarılması veya müşteriye iade edilmesi.
    // Her iki işlem de koşullu (atomik) UPDATE ile yapılır: sipariş beklenen durumda değilse
    // hiçbir şey değişmez, aynı anda gelen iki istekten yalnızca biri başarılı olur.
    public class EscrowService
    {
        // Sipariş tutarından kesilen platform komisyonu.
        public const decimal KomisyonOrani = 0.02m;

        private readonly MyDbContext _context;

        public EscrowService(MyDbContext context)
        {
            _context = context;
        }

        // Siparişin parasını (komisyon düşülerek) satıcıya, komisyonu admin'e aktarır.
        // Sipariş 'beklenenDurum'da değilse false döner ve hiçbir bakiye değişmez.
        public async Task<bool> ParayiSaticiyaAktarAsync(int siparisId, string beklenenDurum, bool musteriOnayi)
        {
            var siparis = await _context.Siparisler.AsNoTracking().FirstOrDefaultAsync(s => s.SiparisID == siparisId);
            if (siparis == null || !siparis.SaticiID.HasValue || siparis.OdemeTutar is not > 0)
                return false;

            var admin = await _context.Kullaniciler.AsNoTracking().FirstOrDefaultAsync(k => k.Rol == "Admin");
            if (admin?.KullaniciID == null)
                return false;

            decimal tutar = siparis.OdemeTutar!.Value;
            decimal komisyon = tutar * KomisyonOrani;
            decimal saticiyaKalan = tutar - komisyon;
            int saticiId = siparis.SaticiID.Value;
            int adminId = admin.KullaniciID.Value;

            await using var transaction = await _context.Database.BeginTransactionAsync();

            var etkilenen = await _context.Siparisler
                .Where(s => s.SiparisID == siparisId && !s.MusteriOnay && s.OdemeDurumu == beklenenDurum)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(s => s.MusteriOnay, musteriOnayi)
                    .SetProperty(s => s.SiparisDurum, "Tamamlandı")
                    .SetProperty(s => s.OdemeDurumu, OdemeDurumlari.OdemeTamamlandi));

            if (etkilenen != 1)
            {
                await transaction.RollbackAsync();
                return false;
            }

            await _context.Kullaniciler
                .Where(k => k.KullaniciID == saticiId)
                .ExecuteUpdateAsync(u => u.SetProperty(k => k.Bakiye, k => (k.Bakiye ?? 0) + saticiyaKalan));
            await _context.Kullaniciler
                .Where(k => k.KullaniciID == adminId)
                .ExecuteUpdateAsync(u => u.SetProperty(k => k.Bakiye, k => (k.Bakiye ?? 0) + komisyon));

            await transaction.CommitAsync();
            return true;
        }

        // Anlaşmazlıktaki siparişin parasını müşteriye iade eder. Satıcıya hiçbir şey geçmez.
        // Not: Gerçek bir ödeme sağlayıcısı olmadığı için iade burada durum değişikliğidir;
        // gerçek sistemde bu noktada sağlayıcının iade (refund) API'si çağrılır.
        public async Task<bool> IadeEtAsync(int siparisId)
        {
            var etkilenen = await _context.Siparisler
                .Where(s => s.SiparisID == siparisId && !s.MusteriOnay && s.OdemeDurumu == OdemeDurumlari.Anlasmazlikta)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(s => s.SiparisDurum, "İptal Edildi")
                    .SetProperty(s => s.OdemeDurumu, OdemeDurumlari.IadeEdildi));
            return etkilenen == 1;
        }

        // Müşteri şikayet ettiğinde, sistemde bekleyen parayı dondurur.
        // Sadece ödemesi yapılmış ama henüz onaylanmamış siparişlerde mümkündür.
        public async Task<bool> ParayiDondurAsync(int siparisId, int musteriId)
        {
            var etkilenen = await _context.Siparisler
                .Where(s => s.SiparisID == siparisId && s.MusteriID == musteriId && !s.MusteriOnay
                            && s.OdemeDurumu == OdemeDurumlari.MusteriOnayiBekleniyor)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.OdemeDurumu, OdemeDurumlari.Anlasmazlikta));
            return etkilenen == 1;
        }
    }
}
