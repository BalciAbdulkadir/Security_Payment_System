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
    * Müşteri, ödemesi yapılmış ama henüz onaylamadığı bir sipariş için şikayet açabilir. Şikayet açıldığı anda **para dondurulur**: müşteri onay veremez, satıcıya aktarım yapılamaz.
    * Admin iki karardan birini verir: **Satıcıya Aktar** (komisyon düşülerek) veya **Müşteriye İade Et**. Her iki taraf da e-postayla bilgilendirilir.

* **Ödeme durumları** (`Gos_deneme/Models/Durumlar.cs`):
    ```
    Ödeme bekleniyor ─(kart + 2FA)─▶ Doğrulama bekleniyor ─(kod)─▶ Müşteri Onayı bekleniyor   [para sistemde]
         Müşteri Onayı bekleniyor ─(müşteri "Teslim Aldım")─▶ Ödeme Tamamlandı             [satıcıya geçti]
         Müşteri Onayı bekleniyor ─(müşteri şikayet)───────▶ Anlaşmazlıkta                [para donduruldu]
         Anlaşmazlıkta ─(admin: satıcı haklı)─▶ Ödeme Tamamlandı
         Anlaşmazlıkta ─(admin: müşteri haklı)─▶ İade Edildi
    ```
    Para aktaran her adım, koşullu (atomik) `UPDATE` ve transaction ile yapılır: aynı sipariş iki kez ödenemez, iki kez onaylanamaz.

* **Güvenlik:**
    * **Kimlik doğrulama:** Cookie authentication; roller `[Authorize(Roles = ...)]` ile kontrol edilir. Yetkisiz rol 403 alır.
    * **Şifre Güvenliği:** Şifreler ASP.NET Core Identity'nin `PasswordHasher`'ı ile hash'lenir. Giriş hatasında e-postanın kayıtlı olup olmadığı belli olmaz.
    * **Şifre sıfırlama ve ödeme 2FA:** 6 haneli kodlar kriptografik üreteçle üretilir, 10 dakika geçerlidir, 5 deneme hakkı vardır. Ödeme kodu müşterinin kendi hesap e-postasına gider.
    * **Kart verisi:** CVV **saklanmaz** (PCI DSS). Kart numarasının sadece maskeli hali (son 4 hane) tutulur, son kullanma tarihi AES-128 ile şifrelenir. Kart numarası Luhn kontrolünden geçer.
    * **CSRF:** Durum değiştiren tüm işlemler POST + anti-forgery token ile çalışır.
    * **Hız sınırı:** Giriş, kayıt, şifre sıfırlama, kod doğrulama ve ödeme için IP başına dakikada 10 istek.
    * **Güvenlik başlıkları:** `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, CSP `frame-ancestors`.
    * **Sırlar:** Şifreleme anahtarı ve e-posta şifresi repoda değil; user-secrets / ortam değişkeni.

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
    * Cookie Authentication + rol bazlı yetkilendirme
    * ASP.NET Core Identity (sadece `PasswordHasher` için)
    * Session (sadece doğrulama kodu akışları için)
    * ASP.NET Core Rate Limiting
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
    * **Yeni veritabanı:** Paket Yöneticisi Konsolu'nda `Update-Database` (veya `dotnet ef database update`).
    * **Migration'lar eklenmeden önce oluşturulmuş mevcut veritabanı:** önce yedek alın, sonra [`docs/mevcut-veritabani-gecisi.sql`](docs/mevcut-veritabani-gecisi.sql) betiğini çalıştırın. Betik şemayı günceller ve `InitialCreate`'i uygulanmış olarak işaretler.
    * **İlk admin hesabı:** Kayıt formundan admin olunamaz (bilerek). Normal kayıt olup veritabanında rolü güncelleyin:
    ```sql
    UPDATE Kullaniciler SET Rol = 'Admin' WHERE Email = 'admin@ornek.com';
    ```

5.  **Uygulamayı Çalıştırın:**
    * Visual Studio üzerinden projeyi başlatın (F5 veya Ctrl+F5).
    * E-postalardaki site linki `AppSettings:SiteUrl` ayarından gelir.

## 🧪 Testler

```bash
dotnet test
```

`Gos_deneme.Tests` projesi uygulamayı bellek içi SQLite veritabanı ve sahte e-posta servisiyle uçtan uca çalıştırır (SQL Server veya SMTP gerekmez). Yetki kontrolleri, escrow akışı, anlaşmazlık, şifre sıfırlama, kart doğrulama ve tüm sayfaların render edilmesi test edilir. Testler her PR'da GitHub Actions ile otomatik çalışır.

## ⚠️ Bilinen Sınırlamalar

* Gerçek bir ödeme sağlayıcısı (iyzico, Stripe vb.) entegre değildir. "Ödeme", "aktarım" ve "iade" sistem içi bakiye ve durum değişiklikleridir.
* Şifre değiştirildiğinde diğer cihazlardaki açık oturumlar en fazla 30 dakika daha geçerli kalır.
