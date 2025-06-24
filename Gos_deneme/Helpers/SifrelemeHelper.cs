using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Gos_deneme.Helpers
{
    // Kredi kartı gibi hassas verileri AES-128 standardında şifrelemek ve çözmek için kullanılan yardımcı sınıf.
    // 'static' olmaması, Dependency Injection ile servis olarak kullanılabilmesini sağlar.
    public class SifrelemeHelper
    {
        // Şifreleme ve çözme işlemlerinde kullanılacak olan gizli anahtar (key).
        private readonly byte[] _key;

        // Constructor: Sınıf her oluşturulduğunda, yapılandırma dosyasından (appsettings.json) gelen
        // base64 formatındaki anahtarı alarak başlar.
        public SifrelemeHelper(string base64Key)
        {
            // Anahtarın yapılandırma dosyasında olup olmadığını kontrol eder.
            if (string.IsNullOrEmpty(base64Key))
            {
                throw new ArgumentException("Şifreleme anahtarı yapılandırma dosyasında bulunamadı.");
            }

            // Base64 formatındaki anahtarı, şifreleme algoritmasının kullanabileceği byte dizisine çevirir.
            _key = Convert.FromBase64String(base64Key);

            // AES-128 algoritması için anahtarın 16 byte (128 bit) olması zorunludur.
            if (_key.Length != 16)
            {
                throw new ArgumentException("Yapılandırılan anahtar 16 byte (AES-128) olmalıdır.");
            }
        }

        // Verilen düz metni (plain text) şifreler.
        public string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;

            // AES şifreleme algoritması için bir sağlayıcı (provider) oluşturulur.
            using var aes = Aes.Create();
            aes.Key = _key;

            // Güvenli bir şifreleme için her işlemde MUTLAKA rastgele bir IV (Initialization Vector) üretilir.
            // Aynı metin aynı IV ile şifrelenirse, ortaya çıkan şifreli metin de aynı olur, bu bir güvenlik açığıdır.
            aes.GenerateIV();
            var iv = aes.IV;

            using var memoryStream = new MemoryStream();

            // Şifreli metnin başına, onu çözmek için gerekli olan IV bilgisi yazılır.
            // Bu sayede şifreli metin kendi içinde tam ve çözülebilir hale gelir.
            memoryStream.Write(iv, 0, iv.Length);

            // Şifreleme akışı (crypto stream) oluşturulur ve düz metin bu akışa yazılarak şifrelenir.
            using (var cryptoStream = new CryptoStream(memoryStream, aes.CreateEncryptor(), CryptoStreamMode.Write))
            {
                using (var streamWriter = new StreamWriter(cryptoStream))
                {
                    streamWriter.Write(plainText);
                }
            }

            // Son olarak, [IV] + [Şifreli Metin] birleşiminden oluşan byte dizisi,
            // metin olarak saklanabilmesi için Base64 formatına çevrilir.
            return Convert.ToBase64String(memoryStream.ToArray());
        }

        // Verilen şifreli metni (cipher text) çözer.
        public string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) return string.Empty;

            // Base64 formatındaki şifreli metin, işlenebilmesi için tekrar byte dizisine çevrilir.
            var fullCipher = Convert.FromBase64String(cipherText);

            using var aes = Aes.Create();
            aes.Key = _key;

            using var memoryStream = new MemoryStream(fullCipher);

            // Şifreli metnin başından, şifreleme sırasında kaydettiğimiz IV'yi geri okuruz.
            // IV boyutu, algoritmanın blok boyutuna eşittir (AES için 16 byte).
            var iv = new byte[aes.BlockSize / 8];
            memoryStream.Read(iv, 0, iv.Length);
            aes.IV = iv;

            // IV'yi okuduktan sonra, akışın geri kalanını (asıl şifreli metin) çözmek için
            // bir şifre çözme akışı (crypto stream) oluşturulur.
            using var cryptoStream = new CryptoStream(memoryStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using var streamReader = new StreamReader(cryptoStream);

            // Akışın sonuna kadar okunarak orijinal metin elde edilir.
            return streamReader.ReadToEnd();
        }
    }
}