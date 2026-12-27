using Gos_deneme.Data;
using Gos_deneme.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gos_deneme.Services
{
    // Durum sabitleri ve geçiş diyagramı: Models/Durumlar.cs
    // Sistemde bekleyen paranın satıcıya aktarılması veya müşteriye iade edilmesi.
    // Her iki işlem de koşullu (atomik) UPDATE ile yapılır: sipariş beklenen durumda değilse
    // hiçbir şey değişmez, aynı anda gelen iki istekten yalnızca biri başarılı olur.
    public class EscrowService
    {
        // Sipariş tutarından kesilen platform komisyonu.
        public const decimal KomisyonOrani = 0.02m;

        private readonly MyDbContext _context;
        private readonly ILogger<EscrowService> _logger;

        public EscrowService(MyDbContext context, ILogger<EscrowService> logger)
        {
            _context = context;
            _logger = logger;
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
                    .SetProperty(s => s.SiparisDurum, SiparisDurumlari.Tamamlandi)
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

            // Her para hareketi kayda geçer (denetim izi).
            _logger.LogInformation(
                "ESCROW AKTARIM: Sipariş {SiparisID}, tutar {Tutar}, satıcı {SaticiID} +{SaticiyaKalan}, komisyon {Komisyon}, sebep {Sebep}",
                siparisId, tutar, saticiId, saticiyaKalan, komisyon, musteriOnayi ? "müşteri onayı" : "admin kararı");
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
                    .SetProperty(s => s.SiparisDurum, SiparisDurumlari.IptalEdildi)
                    .SetProperty(s => s.OdemeDurumu, OdemeDurumlari.IadeEdildi));
            if (etkilenen == 1)
                _logger.LogInformation("ESCROW İADE: Sipariş {SiparisID} müşteriye iade edildi", siparisId);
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
            if (etkilenen == 1)
                _logger.LogInformation("ESCROW DONDURMA: Sipariş {SiparisID}, müşteri {MusteriID} şikayet etti", siparisId, musteriId);
            return etkilenen == 1;
        }
    }
}
