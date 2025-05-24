using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Gos_deneme.Helpers
{
     public static class SifrelemeHelper
        {
        private static readonly byte[] keyBytes = Encoding.UTF8.GetBytes("1234567890ABCDEF"); // 16 karakter = AES-128
        private static readonly byte[] ivBytes = new byte[16]; // boş IV (demo amaçlı)

        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;

            using var aes = Aes.Create();
            aes.Key = keyBytes;
            aes.IV = ivBytes;

            using var ms = new MemoryStream();
            using (var crypto = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
            using (var sw = new StreamWriter(crypto))
            {
                sw.Write(plainText);
            }

            return Convert.ToBase64String(ms.ToArray());
        }

        public static string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) return string.Empty;

            using var aes = Aes.Create();
            aes.Key = keyBytes;
            aes.IV = ivBytes;

            byte[] buffer = Convert.FromBase64String(cipherText);

            using var ms = new MemoryStream(buffer);
            using var crypto = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using var sr = new StreamReader(crypto);

            return sr.ReadToEnd();
        }
    }
} 



// Bu kod, AES algoritması kullanarak metinleri şifreleme ve şifre çözme işlemlerini gerçekleştiren bir yardımcı sınıfı temsil eder.