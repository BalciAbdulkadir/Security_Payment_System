# Güvenli Ödeme Sistemi (GÖS) - Escrow Projesi

Bu proje, alıcılar ve satıcılar arasındaki e-ticaret işlemlerini güvence altına almayı amaçlayan, .NET 8 tabanlı bir "Güvenli Ödeme" (Escrow) sistemi altyapısıdır. Sistem, müşteri ödemesini bir havuzda tutar ve satıcı, ürünü/hizmeti teslim edip müşteri onay verdiğinde ödemeyi satıcıya aktarır.

## 🚀 Projenin Amacı

Geleneksel e-ticarette yaşanan "ürün gelmedi", "yanlış ürün geldi" veya "paramı alamadım" gibi güven sorunlarını ortadan kaldırmaktır. Bu sistemde para, alıcı onay verene kadar sistemin güvencesindedir.

## ✨ Temel Özellikler

* **Rol Bazlı Kullanıcı Yönetimi:**
    * **Admin:** Sistemi yönetir, anlaşmazlıkları çözer, kullanıcıları listeler.
    * **Satıcı:** Ürün/hizmet siparişleri oluşturur, sipariş durumlarını günceller, bakiyesini yönetir ve para çekme talebi oluşturur.
    * **Müşteri:** Siparişleri görüntüler, yeni siparişler için ödeme yapar ve teslim aldığı ürünler için onay veya ret işlemi yapar.

* **Güvenli Ödeme Akışı (Escrow):**
    1.  Müşteri sipariş için ödeme yapar.
    2.  Ödeme, sistemin havuz hesabında "Beklemede" olarak tutulur.
    3.  Satıcı ürünü kargolar ve sipariş durumunu "Kargolandı" olarak günceller.
    4.  Müşteri ürünü teslim alır ve sistem üzerinden "Onay" verir.
    5.  Sistem, komisyonu düştükten sonra sipariş tutarını satıcının bakiyesine aktarır.

* **Anlaşmazlık Yönetimi:**
    * Müşteri, ürünle ilgili bir sorun yaşarsa "Anlaşmazlık Oluştur" seçeneğini kullanabilir.
    * Anlaşmazlıklar, Admin paneline düşer ve admin tarafından çözüme kavuşturulur.

* **Güvenlik:**
    * **Şifre Güvenliği:** Kullanıcı şifreleri, ASP.NET Core Identity'nin `PasswordHasher` altyapısı kullanılarak güçlü bir şekilde hash'lenir.
    * **Veri Şifreleme:** Kredi kartı gibi hassas veriler, veritabanına kaydedilmeden önce **AES-128** standardında şifrelenir.
    * **CSRF Koruması:** Tüm form işlemleri, siteler arası sahtecilik (CSRF) ataklarına karşı korunmaktadır.

* **Ek Modüller:**
    * **E-posta Bildirimleri:** Şifre sıfırlama, sipariş durum güncellemeleri ve 2FA kodları için otomatik e-posta gönderimi.
    * **PDF Raporlama:** Sipariş detayları ve genel raporlar için dinamik PDF oluşturma özelliği.

## 🛠️ Kullanılan Teknolojiler

* **Framework:** .NET 8
* **Mimari:** ASP.NET Core MVC
* **Veritabanı:**
    * Entity Framework Core 8 (Code-First)
    * Microsoft SQL Server
* **Kimlik Doğrulama & Güvenlik:**
    * ASP.NET Core Identity (sadece `PasswordHasher` için)
    * Session Bazlı Oturum Yönetimi
    * AES-128 simetrik şifreleme (`System.Security.Cryptography`)
* **Kütüphaneler & Servisler:**
    * **QuestPDF:** Dinamik PDF raporları oluşturmak için.
    * **System.Net.Mail:** SMTP (Gmail) üzerinden e-posta bildirimleri için.
* **Front-End:**
    * Bootstrap 5.3
    * HTML, CSS, JavaScript

## 🔧 Kurulum ve Çalıştırma

1.  **Depoyu Klonlayın:**
    ```bash
    git clone [repo-url]
    ```

2.  **Veritabanı Ayarları:**
    * `appsettings.json` dosyasını açın.
    * `ConnectionStrings` altındaki `"DefaultConnection"` değerini kendi SQL Server bilgilerinize göre güncelleyin.

3.  **Gizli Bilgileri (Secrets) Ayarlayın:**
    Şifreleme anahtarı ve e-posta şifresi **repoya yazılmaz**. `appsettings.json` içinde bu alanlar bilerek boş bırakılmıştır; uygulama bunlar olmadan açılmaz.
    * Geliştirme ortamında [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) kullanın (`Gos_deneme` klasöründe):
    ```bash
    dotnet user-secrets set "AppSettings:EncryptionKey" "$(openssl rand -base64 16)"
    dotnet user-secrets set "Email:FromAddress" "gonderici@gmail.com"
    dotnet user-secrets set "Email:AppPassword" "gmail-uygulama-sifresi"
    ```
    * Sunucuda aynı değerleri ortam değişkeni olarak verin: `AppSettings__EncryptionKey`, `Email__FromAddress`, `Email__AppPassword`.
    * `EncryptionKey` 16 byte (AES-128) olmalıdır. Anahtar değişirse daha önce şifrelenmiş kart verileri çözülemez.

4.  **Veritabanını Oluşturun (Migrations):**
    * Paket Yöneticisi Konsolu'nu (Package Manager Console) açın.
    * Veritabanı geçişlerini uygulamak için aşağıdaki komutu çalıştırın:
    ```bash
    Update-Database
    ```

5.  **Uygulamayı Çalıştırın:**
    * Visual Studio üzerinden projeyi başlatın (F5 veya Ctrl+F5).
