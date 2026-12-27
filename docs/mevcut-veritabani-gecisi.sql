-- Bu betik, migration'lar repoya eklenmeden ÖNCE oluşturulmuş mevcut bir "odeme_sistemi"
-- veritabanını, yeni InitialCreate migration'ı ile uyumlu hale getirir.
-- Yeni (boş) bir veritabanı için bu betiğe gerek yok: sadece Update-Database çalıştırın.
-- Çalıştırmadan önce veritabanının yedeğini alın.

BEGIN TRANSACTION;

-- 1) Eski CVV'leri sil (PCI DSS: CVV saklanamaz).
UPDATE Odemeler SET CVV = NULL;

-- 2) Aynı e-postayla birden fazla hesap varsa unique index oluşturulamaz. Önce kontrol:
--    SELECT Email, COUNT(*) FROM Kullaniciler GROUP BY Email HAVING COUNT(*) > 1;
ALTER TABLE Kullaniciler ALTER COLUMN Email nvarchar(256) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Kullaniciler_Email')
    CREATE UNIQUE INDEX IX_Kullaniciler_Email ON Kullaniciler(Email) WHERE [Email] IS NOT NULL;

-- 3) Ödeme ve anlaşmazlık kayıtları sipariş silinince cascade ile silinmesin.
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Odemeler_Siparisler_SiparisID')
    ALTER TABLE Odemeler DROP CONSTRAINT FK_Odemeler_Siparisler_SiparisID;
ALTER TABLE Odemeler ADD CONSTRAINT FK_Odemeler_Siparisler_SiparisID
    FOREIGN KEY (SiparisID) REFERENCES Siparisler(SiparisID);

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Anlasmazliklar_Siparisler_SiparisID')
    ALTER TABLE Anlasmazliklar DROP CONSTRAINT FK_Anlasmazliklar_Siparisler_SiparisID;
ALTER TABLE Anlasmazliklar ADD CONSTRAINT FK_Anlasmazliklar_Siparisler_SiparisID
    FOREIGN KEY (SiparisID) REFERENCES Siparisler(SiparisID);

-- 4) EF'e "InitialCreate zaten uygulandı" bilgisini ver.
IF OBJECT_ID('__EFMigrationsHistory') IS NULL
    CREATE TABLE __EFMigrationsHistory (MigrationId nvarchar(150) NOT NULL PRIMARY KEY, ProductVersion nvarchar(32) NOT NULL);
IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId = '20261220142737_InitialCreate')
    INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('20261220142737_InitialCreate', '8.0.0');

COMMIT;
