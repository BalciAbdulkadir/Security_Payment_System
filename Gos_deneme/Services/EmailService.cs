using System.Net;
using System.Text.Encodings.Web;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace Gos_deneme.Services
{
    // Proje içindeki tüm e-posta gönderim işlemlerini merkezi olarak yöneten servis.
    public class EmailService
    {
        
        // Gönderici adres ve Gmail uygulama şifresi koda gömülmez; yapılandırmadan okunur.
        // Geliştirmede: dotnet user-secrets set "Email:FromAddress" "..." ve "Email:AppPassword" "..."
        // Sunucuda: Email__FromAddress / Email__AppPassword ortam değişkenleri.
        private readonly string _fromAddress;
        private readonly string _appPassword;

        public EmailService(IConfiguration configuration)
        {
            _fromAddress = configuration["Email:FromAddress"]
                ?? throw new InvalidOperationException("Email:FromAddress yapılandırılmamış.");
            _appPassword = configuration["Email:AppPassword"]
                ?? throw new InvalidOperationException("Email:AppPassword yapılandırılmamış.");
        }

        // E-posta gönderen ana ve genel metot. Diğer tüm metotlar bu metodu kullanır.
        // virtual: testlerde gerçek SMTP'ye gitmeden gönderilen e-postaları yakalamak için.
        public virtual async Task SendEmailAsync(string toEmail, string subject, string body)
        {
            // E-posta mesaj nesnesini oluşturur ve temel bilgilerini (kimden, kime, konu) ayarlar.
            var mail = new MailMessage();
            mail.From = new MailAddress(_fromAddress);
            mail.To.Add(toEmail);
            mail.Subject = subject;
            mail.Body = body;
            // E-postanın içeriğinde <a>, <h2>, <p> gibi HTML etiketlerinin kullanılabilmesini sağlar.
            mail.IsBodyHtml = true;

            // Gmail'in SMTP sunucusuna bağlanmak için bir client oluşturur.
            // Port 587, TLS/STARTTLS şifrelemesi için standart porttur.
            using (var smtp = new SmtpClient("smtp.gmail.com", 587))
            {
                // Gönderici e-posta ve uygulama şifresi ile kimlik doğrulaması yapar.
                smtp.Credentials = new NetworkCredential(_fromAddress, _appPassword);
                // Güvenli bir bağlantı için SSL (Secure Sockets Layer) şifrelemesini aktif eder.
                smtp.EnableSsl = true;
                // E-postayı asenkron olarak gönderir.
                await smtp.SendMailAsync(mail);
            }
        }

        // "Şifremi Unuttum" akışı için doğrulama kodu içeren e-postayı gönderir.
        public async Task SifreSifirlamaMailiGonder(string aliciEmail, string dogrulamaKodu)
        {
            string konu = "Şifre Sıfırlama Talebi";
            // HTML formatında, daha zengin içerikli bir e-posta gövdesi oluşturur.
            string icerik = $@"
                <p>Merhaba,</p>
                <p>Şifre sıfırlama talebinde bulundunuz. Aşağıdaki doğrulama kodunu kullanarak şifrenizi sıfırlayabilirsiniz:</p>
                <h2 style='color: #007bff;'>{dogrulamaKodu}</h2>
                <p>Bu kodu kimseyle paylaşmayınız. Eğer bu talebi siz yapmadıysanız, bu e-postayı dikkate almayınız.</p>
                <br />
                <p>Güvenli Ödeme Sistemi</p>";

            // Hazırlanan e-postayı göndermek için ana metodu çağırır.
            await SendEmailAsync(aliciEmail, konu, icerik);
        }

        // Bir siparişin durumu değiştiğinde müşteriyi bilgilendirmek için e-posta gönderir.
        public async Task SiparisDurumuGuncelleMailGonder(string toEmail, int siparisId, string yeniDurum)
        {
            string subject = $"Sipariş #{siparisId} Durum Güncellemesi";
            // Durum metni kullanıcı girdisinden gelebileceği için HTML'e kaçışlanarak eklenir.
            string body = $"Merhaba,<br><br>Siparişinizin durumu '<b>{HtmlEncoder.Default.Encode(yeniDurum)}</b>' olarak güncellenmiştir.<br><br>Teşekkür eder, iyi günler dileriz.";

            await SendEmailAsync(toEmail, subject, body);
        }

        // Ödeme sırasında 2 adımlı doğrulama (2FA) için e-posta gönderir.
        public async Task DogrulamaKoduGonder(string toEmail, int siparisId, string kod)
        {
            string subject = $"Sipariş #{siparisId} İçin Ödeme Doğrulama Kodu";
            string body = $"Merhaba,<br><br>Ödemenizi tamamlamak için lütfen aşağıdaki doğrulama kodunu giriniz:<br><br><b>Kod: {kod}</b><br><br>Bu kod 10 dakika geçerlidir. Bu ödemeyi siz başlatmadıysanız kodu kimseyle paylaşmayın.<br><br>Teşekkür eder, iyi günler dileriz.";

            await SendEmailAsync(toEmail, subject, body);
        }

        // Müşteri şikayet açtığında satıcıyı bilgilendirir: ödeme donduruldu, karar admin'de.
        public async Task AnlasmazlikAcildiBildirAsync(string saticiEmail, int siparisId)
        {
            var subject = $"#{siparisId} numaralı sipariş için şikayet açıldı";
            var body = $"Merhaba,<br><br>Müşteriniz <b>#{siparisId}</b> numaralı sipariş için şikayet açtı. " +
                       "Ödeme, inceleme tamamlanana kadar donduruldu. Sonuç size ayrıca bildirilecektir.<br><br>Güvenli Ödeme Sistemi";
            await SendEmailAsync(saticiEmail, subject, body);
        }

        // Admin anlaşmazlığı sonuçlandırdığında taraflara sonucu bildirir.
        public async Task AnlasmazlikSonuclandiBildirAsync(string aliciEmail, int siparisId, string sonuc)
        {
            var subject = $"#{siparisId} numaralı sipariş: şikayet sonuçlandı";
            var body = $"Merhaba,<br><br><b>#{siparisId}</b> numaralı siparişle ilgili şikayet sonuçlandı: " +
                       $"<b>{HtmlEncoder.Default.Encode(sonuc)}</b>.<br><br>Güvenli Ödeme Sistemi";
            await SendEmailAsync(aliciEmail, subject, body);
        }

        // Bir sipariş müşteri tarafından onaylandığında, satıcıya ödemenin yapılacağına dair bildirim gönderir.
        public async Task SiparisOnaylandiSaticiyaBildirAsync(string saticiEmail, int siparisId)
        {
            var subject = $"#{siparisId} numaralı siparişinizin ödemesi onaylandı";
            var body = $"Merhaba,<br><br>Müşteriniz, <b>#{siparisId}</b> numaralı siparişi teslim aldığını onaylamıştır. Sipariş tutarı, komisyon kesintisi yapıldıktan sonra bakiyenize yansıtılacaktır.<br><br>Teşekkür eder, hayırlı çalışmalar dileriz.";

            await SendEmailAsync(saticiEmail, subject, body);
        }
    }
}